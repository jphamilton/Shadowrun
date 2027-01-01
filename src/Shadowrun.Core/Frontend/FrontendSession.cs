using System.Collections;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Save;

namespace Shadowrun.Core.Frontend;

public enum FrontendPhase
{
    BootLogo,
    BootSecond,
    Prologue,
    Title,
    StartMenu,
    SavedMenu,
    Options
}

public enum FrontendOutcomeKind
{
    Continue,
    NewGame,
    Resume,

    /// <summary>The attract scene plays now. The front end goes on with the next tick after it.</summary>
    Attract,

    /// <summary>The reset buttons are held: the game starts over from power-on.</summary>
    Reset
}

public readonly record struct FrontendOutcome(FrontendOutcomeKind Kind, int Slot = -1);

/// <summary>The controls held down this frame.</summary>
[Flags]
public enum FrontendPad
{
    None = 0,
    Confirm = 1 << 0,
    Previous = 1 << 1,
    Next = 1 << 2,
    Other = 1 << 3,

    /// <summary>The host's Escape key; the cartridge has no such button.</summary>
    Cancel = 1 << 4,

    /// <summary>L, R, Start, and Select held with nothing else.</summary>
    Reset = 1 << 5
}

/// <summary>Plays the boot screens, prologue, title, and start menu one frame at a time.</summary>
public sealed class FrontendSession
{
    public const int BootLogoFrames = 150;
    public const int BootSecondFrames = 180;
    public const int PrologueFrames = 980;
    public const int PrologueMusicFrame = 121;
    public const int TitleTimeoutAfterTitle = 300;
    public const int TitleTimeoutOtherwise = 2400;
    public const int PanEnd = 0x401;
    public const int CopyrightRow = 26;

    // Black frames while the cartridge unpacks pictures and loads sound.
    private const int PowerOnLoadFrames = 8;
    private const int DriverLoadFrames = 4;
    private const int PublishersLoadFrames = 11;
    private const int PrologueLoadFrames = 81;
    private const int PrologueReplayLoadFrames = 4;
    private const int TitleLoadFrames = 42;
    private const int TowerLoadFrames = 11;
    private const int MenuLoadFrames = 54;
    private const int TitleSoundLoadFrames = 82;

    private const int PrologueScrollFrames = 3;
    private const int PrologueLineHeight = 8;
    private const int CityHoldFrames = 52;
    private const int PanAcceleration = 0x7D0;
    private const int PanMaxSpeed = 0xFFFF;
    private const int TowerMaxSpeed = 0xB0;
    private const int BandRowsAtStart = 56;
    private const int BandOpens = 0x226;
    private const int BackdropGone = 0x3E8;
    private const int BackdropRows = 0x78;
    private const int ShadowsBegin = 0xDAC;
    private const int TowerEnds = 0x7800;
    private const int ShadowFrames = 90;
    private static readonly int[] ShadowOffsets = [0x9C, 0xBE, 0xDF];

    private const int MenuMusicMarker = 2;
    private const int GlintMarker = 3;
    private const int GlintColour = 8;
    private const int GlintStep = 0x0863;
    private const int LogoColour = 16;
    private const ushort White = 0x7FFF;
    private const int FlashRounds = 8;
    private const int CursorColumn = 8;
    private const int LabelColumn = 10;
    private const int FirstMenuRow = 16;
    private const string Cursor = "#";
    private const int MoveSound = 9;
    private const int ChooseSound = 8;
    private const int MenuSoundVolumes = 0x22;

    // A restarted glint plays on voices 1-3 and leaves only voice 0 to the sounds after it.
    private const int GlintRestartVoices = 0x0E;
    private const int VoicesAfterGlintRestart = 0x01;

    private const int SongClockHz = 8000;

    private static readonly object? NextFrame = null;

    private readonly FrontendContent _content;
    private readonly FrontendCopy _copy;
    private readonly byte[] _sram;
    private readonly List<FrontendCue> _cues = [];
    private readonly SongPlayer _clock = new();
    private readonly TitleFires _fires;
    private readonly LogoGlow _glow;
    private readonly Stack<IEnumerator> _script = new();
    private Action? _onFrame;
    private int _soundVoices = SoundSequencer.DefaultEffectVoices;
    private int _clockTempo = 1;
    private int _clockRemainder;
    private FrontendPad _pad;
    private FrontendPad _seen;
    private FrontendPad _pressed;
    private FrontendOutcome _outcome;
    private bool[] _disabled = [];
    private bool _skipped;
    private bool _timedOut;
    private int _timeout;
    private int _choice;
    private int _prologueLines;
    private int _scroll;
    private int _speed;
    private int _fraction;
    private IReadOnlyList<TitleFire> _nextFires = [];
    private readonly ushort[] _menuPalette = new ushort[FrontendView.MenuPaletteColours];
    private IReadOnlyList<FrontendText> _nextText = [];
    private int _nextChosenRow = -1;

    public FrontendSession(FrontendContent content, byte[] sram, bool startAtMenu = false)
    {
        _content = content;
        _copy = content.Copy;
        _sram = sram;
        _fires = new TitleFires(content.Fires, PlaySound);
        _glow = new LogoGlow(PlaySound, PlayGlintRestart);
        SaveOptions.EnsureValid(_sram);
        Phase = startAtMenu ? FrontendPhase.StartMenu : FrontendPhase.BootLogo;
        _script.Push(Run(startAtMenu).GetEnumerator());
    }

    public FrontendPhase Phase { get; private set; }
    public FrontendView View { get; } = new();
    public int Selection { get; private set; }

    /// <summary>The menu rows, empty until the menu takes input.</summary>
    public IReadOnlyList<string> Rows { get; private set; } = [];
    public byte[] Sram => _sram;
    public byte Stereo => _sram[SaveOptions.Offset];
    public byte ControlType => _sram[SaveOptions.Offset + 1];
    public byte BackgroundMusic => _sram[SaveOptions.Offset + 2];

    /// <summary>The song position the pictures wait on.</summary>
    public int MusicMarker => _clock.Marker;

    public IReadOnlyList<FrontendCue> TakeCues()
    {
        FrontendCue[] cues = [.. _cues];
        _cues.Clear();
        return cues;
    }

    public FrontendOutcome Tick(FrontendPad pad)
    {
        _pad = pad;
        AdvanceClock();
        _onFrame?.Invoke();
        RunScript();
        return _outcome;
    }

    /// <summary>
    /// Runs the current scene up to its next frame. A scene yields <see cref="NextFrame"/> to wait
    /// one frame, or another scene to play it through first.
    /// </summary>
    private void RunScript()
    {
        while (_script.TryPeek(out IEnumerator? scene))
        {
            if (!scene.MoveNext())
            {
                _script.Pop();
            }
            else if (scene.Current is IEnumerable inner)
            {
                _script.Push(inner.GetEnumerator());
            }
            else
            {
                return;
            }
        }
    }

    private IEnumerable Run(bool startAtMenu)
    {
        if (startAtMenu)
        {
            yield return LoadTitleSound();
            yield return ShowMenu(afterTitle: false);
        }
        else
        {
            yield return ShowLegal();
            yield return ShowPublishers();
            yield return PlayTitle(PrologueLoadFrames);
            yield return ShowMenu(afterTitle: !_skipped);
        }

        // Each timeout plays the attract scene or the title, in turn.
        bool attractNext = !startAtMenu;
        while (_timedOut)
        {
            yield return attractNext ? PlayAttract() : PlayTitle(PrologueReplayLoadFrames);
            attractNext = !attractNext;
            yield return ShowMenu(afterTitle: false);
        }

        _outcome = _choice < 0
            ? new FrontendOutcome(FrontendOutcomeKind.NewGame)
            : new FrontendOutcome(FrontendOutcomeKind.Resume, _choice);
    }

    private IEnumerable PlayAttract()
    {
        _outcome = new FrontendOutcome(FrontendOutcomeKind.Attract);
        yield return NextFrame;
        _outcome = default;
        yield return LoadTitleSound();
    }

    /// <summary>Comes back from a room. Buttons still held from there do not count as new.</summary>
    private IEnumerable LoadTitleSound()
    {
        _seen = _pad;
        _cues.Add(new FrontendCue(FrontendCueKind.Silence));
        yield return Wait(TitleSoundLoadFrames);
        StartTitleVolume();
    }

    private IEnumerable ShowLegal()
    {
        Phase = FrontendPhase.BootLogo;
        _cues.Add(new FrontendCue(FrontendCueKind.Silence));
        yield return Wait(PowerOnLoadFrames);
        yield return FadeIn(FrontendPicture.Legal);

        _cues.Add(new FrontendCue(FrontendCueKind.MainVolume));
        _cues.Add(new FrontendCue(FrontendCueKind.SongVolume, Value: SoundSequencer.SongVolume));
        yield return Wait(DriverLoadFrames + BootLogoFrames);
        yield return FadeOut();

        SaveOptions.EnsureValid(_sram);
    }

    private IEnumerable ShowPublishers()
    {
        Phase = FrontendPhase.BootSecond;
        yield return Wait(PublishersLoadFrames);
        yield return FadeIn(FrontendPicture.Publishers);
        yield return Wait(BootSecondFrames);
        yield return FadeOut();
    }

    private IEnumerable PlayTitle(int loadFrames)
    {
        _skipped = false;

        // After a menu timeout the menu song comes back until the theme replaces it.
        _cues.Add(new FrontendCue(FrontendCueKind.FadeMainVolume, Value: SoundSequencer.MainVolume));
        yield return PlayPrologue(loadFrames);

        if (!_skipped)
        {
            yield return PlayCity();
        }

        if (!_skipped)
        {
            yield return PlayTower();
        }

        if (_skipped)
        {
            _cues.Add(new FrontendCue(FrontendCueKind.FadeMainVolume));
        }

        yield return FadeOut();

        _onFrame = null;
        while (!_skipped && _clock.Marker != 0)
        {
            yield return NextFrame;
        }
    }

    private IEnumerable PlayPrologue(int loadFrames)
    {
        Phase = FrontendPhase.Prologue;
        yield return Wait(loadFrames);

        StartTitleVolume();
        _scroll = 0;
        _prologueLines = 0;
        _onFrame = () =>
        {
            View.PrologueScroll = _scroll;
            View.PrologueLines = _prologueLines;
        };
        yield return FadeIn(FrontendPicture.Prologue);

        for (int i = 1; i <= PrologueFrames; i++)
        {
            yield return NextFrame;
            if ((i - 1) % PrologueScrollFrames == 0 && _prologueLines <= _copy.IntroLines.Count)
            {
                _scroll++;
                if (_scroll % PrologueLineHeight == 0)
                {
                    _prologueLines++;
                }
            }

            if (Skip())
            {
                yield break;
            }

            if (i == PrologueMusicFrame)
            {
                _cues.Add(new FrontendCue(FrontendCueKind.MainVolume));
                _cues.Add(new FrontendCue(FrontendCueKind.FadeMainVolume, Value: SoundSequencer.MainVolume));
                PlaySong(_content.Theme);
            }
        }

        yield return FadeOut();
    }

    private IEnumerable PlayCity()
    {
        Phase = FrontendPhase.Title;
        _onFrame = null;
        yield return Wait(TitleLoadFrames);

        yield return WaitForMarker(0);
        _scroll = 0;
        _speed = 0;
        _fraction = 0;
        View.Pan = 0;
        View.FirstSection = 0;
        View.SecondSection = 1;
        View.BandTop = BandRowsAtStart;
        View.BandRows = BandRowsAtStart * 2;
        View.Fires = [];
        _nextFires = [];
        _fires.Reset();
        _onFrame = TickFires;
        yield return FadeIn(FrontendPicture.City);

        for (int i = 0; i < CityHoldFrames; i++)
        {
            yield return NextFrame;
            if (Skip())
            {
                yield break;
            }
        }

        _onFrame = TickPan;
        while (_scroll != PanEnd)
        {
            yield return NextFrame;
            if (Skip())
            {
                yield break;
            }
        }

        yield return Wait(TowerLoadFrames);
    }

    private void TickPan()
    {
        View.Fires = _nextFires;
        if (_scroll != PanEnd)
        {
            View.Pan = _scroll;
            _speed = Math.Min(_speed + PanAcceleration, PanMaxSpeed);
            _fraction += _speed;
            _scroll += _fraction >> 16;
            _fraction &= 0xFFFF;
            if (_scroll % 0x100 == 0 && _scroll > 0)
            {
                int section = _scroll / 0x100 + 1;
                if (section % 2 == 0)
                {
                    View.FirstSection = section;
                }
                else
                {
                    View.SecondSection = section;
                }
            }
        }

        _nextFires = _fires.Tick(_scroll);
    }

    private void TickFires()
    {
        View.Fires = _nextFires;
        _nextFires = _fires.Tick(_scroll);
    }

    private IEnumerable PlayTower()
    {
        View.Picture = FrontendPicture.Tower;
        View.TowerScroll = 0;
        View.BackdropScroll = 0;
        View.BackdropVisible = true;
        View.BackdropBlack = false;
        View.ShadowOffset = null;
        View.Fires = _nextFires;
        _scroll = 0;
        _speed = 0;
        _onFrame = TickTower;
        while (_scroll < ShadowsBegin)
        {
            yield return NextFrame;
            if (_scroll >= BandOpens && View.BandTop > 1)
            {
                View.BandTop--;
                View.BandRows += 2;
            }

            if (Skip())
            {
                yield break;
            }

            if (_scroll >= BackdropGone)
            {
                View.BackdropVisible = false;
            }
        }

        foreach (int offset in ShadowOffsets)
        {
            yield return WaitForMarker(0);
            View.ShadowOffset = offset;
            for (int i = 0; i < ShadowFrames; i++)
            {
                yield return NextFrame;
                if (Skip())
                {
                    yield break;
                }
            }

            View.ShadowOffset = null;
        }

        while (_scroll < TowerEnds)
        {
            yield return NextFrame;
            if (Skip())
            {
                yield break;
            }
        }
    }

    private void TickTower()
    {
        _speed = Math.Min(_speed + 1, TowerMaxSpeed);
        _scroll += _speed / 4;
        View.TowerScroll = _scroll / 4;
        if (_scroll / 8 < BackdropRows)
        {
            View.BackdropScroll = _scroll / 8;
        }
        else
        {
            View.BackdropBlack = true;
        }

        if (_scroll > BackdropGone)
        {
            View.FirstSection = View.SecondSection;
        }
    }

    private IEnumerable ShowMenu(bool afterTitle)
    {
        Phase = FrontendPhase.StartMenu;
        Selection = 0;
        Rows = [];
        _timedOut = false;
        _onFrame = null;
        View.LogoVisible = false;
        View.GlowVisible = false;
        _cues.Add(new FrontendCue(FrontendCueKind.FadeMainVolume, Value: SoundSequencer.MainVolume));
        yield return NextFrame;
        PlaySong(_content.MenuSong);
        _nextText = [Copyright()];
        _nextChosenRow = -1;
        for (int i = 0; i < _menuPalette.Length; i++)
        {
            _menuPalette[i] = i < LogoColour ? _content.MenuPalette[i] : White;
        }

        yield return Wait(MenuLoadFrames);

        _onFrame = TickMenu;
        while (_clock.Marker != MenuMusicMarker)
        {
            yield return NextFrame;
        }

        yield return FadeIn(FrontendPicture.Menu);
        yield return RevealLogo();

        _timeout = afterTitle ? TitleTimeoutAfterTitle : TitleTimeoutOtherwise;
        yield return RunMenus();

        if (!_timedOut)
        {
            yield return FlashChoice();
        }

        _cues.Add(new FrontendCue(FrontendCueKind.FadeMainVolume));
        yield return FadeOut();

        Rows = [];
        _onFrame = null;
    }

    private void TickMenu()
    {
        _menuPalette.CopyTo(View.MenuPalette, 0);
        View.Text = _nextText;
        View.ChosenRow = _nextChosenRow;
        if (View.GlowVisible)
        {
            for (int i = 0; i < View.GlowFrames.Length; i++)
            {
                View.GlowFrames[i] = _glow.Drawn[i];
            }

            _glow.Tick();
        }
    }

    /// <summary>Runs a glint through eight colours, then fades the logo in from white.</summary>
    private IEnumerable RevealLogo()
    {
        yield return WaitForMarker(GlintMarker);
        ushort dark = _menuPalette[GlintColour];
        int bright = dark;
        for (int i = 7; i >= 0; i--)
        {
            yield return NextFrame;
            yield return NextFrame;
            if (i < 5)
            {
                _menuPalette[GlintColour + 3 + i] = dark;
            }

            bright += GlintStep;
            _menuPalette[GlintColour + i] = (ushort)bright;
        }

        for (int i = 0; i < 12; i++)
        {
            yield return NextFrame;
            FadeLogo(i / 2);
            if (i >= 6)
            {
                _menuPalette[GlintColour + 2 - (i - 6) / 2] = dark;
            }

            View.LogoVisible = true;
        }

        yield return NextFrame;
        View.GlowVisible = true;
        _glow.Start();
    }

    private void FadeLogo(int step)
    {
        int shift = 5 - step;
        int channel = (0x1F << shift) & 0x1F;
        int mask = channel | (channel << 5) | (channel << 10);
        for (int i = LogoColour; i < _menuPalette.Length; i++)
        {
            int fromWhite = ((_content.MenuPalette[i] ^ White) & mask) >> shift;
            _menuPalette[i] = (ushort)(fromWhite ^ White);
        }
    }

    private IEnumerable RunMenus()
    {
        while (true)
        {
            OpenMenu(FrontendPhase.StartMenu);
            yield return ChooseRow();

            if (_timedOut)
            {
                yield break;
            }

            if (Selection == 0)
            {
                _choice = -1;
                yield break;
            }

            if (Selection == 1)
            {
                OpenMenu(FrontendPhase.SavedMenu);
                yield return ChooseRow();

                if (_timedOut || Selection < 2)
                {
                    _choice = Selection;
                    yield break;
                }

                continue;
            }

            OpenMenu(FrontendPhase.Options);
            do
            {
                yield return ChooseRow();

                if (_timedOut)
                {
                    yield break;
                }
            }
            while (ToggleOption());
        }
    }

    private void OpenMenu(FrontendPhase phase)
    {
        Phase = phase;
        Selection = 0;
        RefreshRows();
    }

    private IEnumerable ChooseRow()
    {
        SkipDisabled(1);
        DrawMenu(cursor: true);
        while (true)
        {
            yield return NextFrame;
            if (--_timeout == 0)
            {
                _timedOut = true;
                yield break;
            }

            ReadPad();
            if ((_pressed & FrontendPad.Cancel) != 0 && Phase != FrontendPhase.StartMenu)
            {
                Selection = Rows.Count - 1;
                yield break;
            }

            if ((_pressed & FrontendPad.Confirm) != 0)
            {
                DrawMenu(cursor: false);
                PlaySound(ChooseSound, MenuSoundVolumes);
                yield break;
            }

            if ((_pressed & FrontendPad.Previous) != 0)
            {
                Move(-1);
            }

            if ((_pressed & FrontendPad.Next) != 0)
            {
                Move(1);
            }
        }
    }

    private void Move(int delta)
    {
        PlaySound(MoveSound, MenuSoundVolumes);
        _timeout = TitleTimeoutOtherwise;
        Selection = (Selection + delta + Rows.Count) % Rows.Count;
        SkipDisabled(delta);
        DrawMenu(cursor: true);
    }

    private void SkipDisabled(int delta)
    {
        while (_disabled[Selection])
        {
            Selection = (Selection + delta + Rows.Count) % Rows.Count;
        }
    }

    /// <summary>Changes the chosen option, or returns false on the Exit row.</summary>
    private bool ToggleOption()
    {
        switch (Selection)
        {
            case 0:
                _sram[SaveOptions.Offset + 1] = (byte)((ControlType ^ SaveOptions.ControlBit) & SaveOptions.ControlBit);
                break;
            case 1:
                _sram[SaveOptions.Offset] = (byte)((Stereo ^ SaveOptions.StereoBit) & SaveOptions.StereoBit);
                break;
            case 2:
                _sram[SaveOptions.Offset + 2] = (byte)((BackgroundMusic == 0 ? 0x07 : BackgroundMusic) >> 1);
                break;
            default:
                return false;
        }

        SaveOptions.WriteChecksum(_sram);
        RefreshRows();
        return true;
    }

    private void RefreshRows()
    {
        _disabled = new bool[4];
        switch (Phase)
        {
            case FrontendPhase.SavedMenu:
                Rows = [_copy.ResumeGame1, _copy.ResumeGame2, _copy.Exit];
                _disabled[0] = !SaveOptions.SlotOccupied(_sram, 0);
                _disabled[1] = !SaveOptions.SlotOccupied(_sram, 1);
                break;
            case FrontendPhase.Options:
                Rows =
                [
                    (ControlType & SaveOptions.ControlBit) != 0 ? _copy.ControlTypeA : _copy.ControlTypeB,
                    (Stereo & SaveOptions.StereoBit) != 0 ? _copy.Stereophonic : _copy.Monophonic,
                    MusicLabel(),
                    _copy.OptionsExit
                ];
                break;
            default:
                Rows = [_copy.StartNewGame, _copy.StartSavedGame, _copy.Options];
                break;
        }
    }

    private void DrawMenu(bool cursor)
    {
        var text = new List<FrontendText> { Copyright() };
        for (int i = 0; i < Rows.Count; i++)
        {
            text.Add(new FrontendText(
                LabelColumn,
                MenuRow(i),
                Rows[i],
                _disabled[i] ? FrontendTextColour.Disabled : FrontendTextColour.Normal));
        }

        if (cursor)
        {
            text.Add(new FrontendText(CursorColumn, MenuRow(Selection), Cursor, FrontendTextColour.Normal));
        }

        _nextText = text;
    }

    private static int MenuRow(int index) => FirstMenuRow + index * 2;

    private FrontendText Copyright() => new(2, CopyrightRow, _copy.Copyright, FrontendTextColour.Normal);

    private IEnumerable FlashChoice()
    {
        for (int i = 0; i < FlashRounds; i++)
        {
            yield return NextFrame;
            yield return NextFrame;
            _nextChosenRow = _nextChosenRow < 0 ? MenuRow(Selection) : -1;
            yield return NextFrame;
            yield return NextFrame;
        }
    }

    private string MusicLabel() => (BackgroundMusic & 0x03) switch
    {
        0 => _copy.MusicOff,
        1 => _copy.MusicEvent,
        _ => _copy.MusicFull
    };

    private void ReadPad()
    {
        _pressed = _pad & ~_seen;
        _seen = _pad;
        if ((_pad & FrontendPad.Reset) != 0)
        {
            _outcome = new FrontendOutcome(FrontendOutcomeKind.Reset);
        }
    }

    private bool Skip()
    {
        ReadPad();
        _skipped = _seen != FrontendPad.None;
        return _skipped;
    }

    private void StartTitleVolume()
    {
        _soundVoices = SoundSequencer.DefaultEffectVoices;
        _cues.Add(new FrontendCue(FrontendCueKind.FadeStep, Value: SoundSequencer.TitleFadeStep));
        _cues.Add(new FrontendCue(FrontendCueKind.MainVolume, Value: SoundSequencer.MainVolume));
    }

    private void PlaySong(Song song)
    {
        _cues.Add(new FrontendCue(FrontendCueKind.Song, song.Id));
        _clock.Start(song);
        _clockTempo = song.Tempo;
        _clockRemainder = 0;
    }

    private void PlaySound(int sound, int volumes) =>
        _cues.Add(new FrontendCue(FrontendCueKind.Sound, sound, volumes, _soundVoices));

    private void PlayGlintRestart(int sound, int volumes)
    {
        _cues.Add(new FrontendCue(FrontendCueKind.Sound, sound, volumes, GlintRestartVoices));
        _soundVoices = VoicesAfterGlintRestart;
    }

    private void AdvanceClock()
    {
        _clockRemainder += SongClockHz;
        int step = _clockTempo * Simulation.FrameRateHz;
        while (_clockRemainder >= step)
        {
            _clockRemainder -= step;
            _clock.Step();
        }
    }

    /// <summary>Waits for a song position, then for the next frame. Position 0 is a new pattern.</summary>
    private IEnumerable WaitForMarker(int marker)
    {
        while (_clock.Marker != marker)
        {
            yield return NextFrame;
        }

        yield return NextFrame;
    }

    private IEnumerable FadeIn(FrontendPicture picture)
    {
        for (int i = 0; i <= FrontendView.FullBrightness; i++)
        {
            yield return NextFrame;
            View.Picture = picture;
            View.Brightness = i;
        }
    }

    private IEnumerable FadeOut()
    {
        for (int i = FrontendView.FullBrightness; i >= 0; i--)
        {
            yield return NextFrame;
            View.Brightness = i;
        }
    }

    private static IEnumerable Wait(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            yield return NextFrame;
        }
    }
}
