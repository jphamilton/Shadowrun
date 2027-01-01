using System.Collections;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Frontend;

namespace Shadowrun.Core.Cutscene;

/// <summary>
/// The ending over the title city: fireballs burst, then the helicopter flies away to the upper left.
/// The credits follow it.
/// </summary>
public sealed class EndingScene
{
    public const int CityFrames = 300;

    /// <summary>Black frames while the cartridge loads the title's sounds and pictures, then the credits.</summary>
    public const int LoadFrames = 117;
    public const int CreditsLoadFrames = 32;

    /// <summary>Black frames after the credits, while the game's sounds load, before the next room's own.</summary>
    public const int GameSoundFrames = 105;

    private const int None = -1;
    private const int LoopFrame = -2;
    private const int FireFrame = 27;
    private const int HelicopterFrame = 20;
    private const int FlashFrame = 13;

    private const int SlotCount = 9;
    private const int FlashSlot = 2;
    private const int LastFireSlot = 7;
    private const int HelicopterSlot = 8;

    private const int BurstPeriod = 8;
    private const int FlightBegins = 100;
    private const int PushOffset = 70;
    private const int HelicopterSound = 10;
    private const int HelicopterVolumes = 0x44;
    private const int HelicopterVoices = 0x01;
    private const int BurstVoices = 0xC0;

    private const int BandTop = 56;
    private const int BandRows = 112;

    // Fire cells: a fireball, the flash of the helicopter, the helicopter, and a fire that burns on.
    private static readonly int[] Cells =
    [
        0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x29, 0x2A, 0x2B, None,
        0x2C, 0x2C, 0x2D, 0x2D, 0x2E, 0x2E, None,
        0x2F, 0x30, 0x2F, 0x30, 0x2F, 0x30, None,
        0x1C, 0x1D, 0x1C, 0x1D, 0x1C, 0x1D, 0x1C, 0x1D, 0x1C, 0x1C, 0x1E, 0x1F, 0x1C, 0x1D, 0x1C, 0x1D, 0x1C,
        0x1D, 0x1C, 0x1D, 0x1C, 0x1D, 0x1D, 0x1C, 0x1C, 0x1D, 0x1C, 0x1D, LoopFrame
    ];

    private static readonly (int X, int Y)[] Bursts =
        [(90, 95), (94, 97), (88, 94), (92, 95), (86, 96), (88, 96), (91, 96), (90, 97)];

    private readonly Slot[] _slots = new Slot[SlotCount];
    private readonly List<AudioCue> _sounds = [];
    private readonly IEnumerator _script;
    private IReadOnlyList<TitleFire> _nextSprites = [];
    private bool _anyButton;
    private int _clock;

    // 65536ths of a pixel.
    private int _helicopterX = (109 << 16) - 1;
    private int _helicopterY = (77 << 16) - 1;

    public EndingScene()
    {
        Array.Fill(_slots, new Slot(None, 0, 0));
        _slots[0] = new Slot(FireFrame, 75, 142);
        _slots[1] = new Slot(FireFrame, 123, 103);
        _slots[HelicopterSlot] = new Slot(HelicopterFrame, 0, 0);
        PlaceHelicopter();
        _script = Play();
    }

    public FrontendView View { get; } = new();

    /// <summary>The sounds this frame starts, in order.</summary>
    public IReadOnlyList<AudioCue> Sounds => _sounds;

    /// <summary>Moves to the next frame. Returns false when the credits are ready.</summary>
    public bool Tick(bool anyButton)
    {
        _anyButton = anyButton;
        _sounds.Clear();
        return _script.MoveNext();
    }

    private IEnumerator Play()
    {
        for (int i = 1; i < LoadFrames; i++)
        {
            yield return null;
        }

        _sounds.Add(new AudioCue(AudioCueKind.TitleSong, TitleSongs.Ending));
        PlaySound(HelicopterSound, HelicopterVolumes, HelicopterVoices);
        yield return null;

        View.Picture = FrontendPicture.Ending;
        View.SecondSection = 1;
        View.BandTop = BandTop;
        View.BandRows = BandRows;
        for (int i = 0; i <= FrontendView.FullBrightness; i++)
        {
            StepSprites();
            View.Brightness = i;
            yield return null;
        }

        _clock = 0;
        bool leaving = false;
        for (int i = 0; i < CityFrames && !leaving; i++)
        {
            StepSprites();
            StepFlight();
            leaving = _anyButton;
            yield return null;
        }

        for (int i = FrontendView.FullBrightness; i >= 0; i--)
        {
            StepSprites();
            View.Brightness = i;
            yield return null;
        }

        View.Picture = FrontendPicture.None;
        for (int i = 0; i < CreditsLoadFrames; i++)
        {
            yield return null;
        }
    }

    /// <summary>Shows the sprites of the last frame and prepares the next ones.</summary>
    private void StepSprites()
    {
        View.Fires = _nextSprites;
        var next = new List<TitleFire>();
        for (int i = HelicopterSlot; i >= 0; i--)
        {
            Slot slot = _slots[i];
            if (slot.Frame < 0)
            {
                continue;
            }

            next.Add(new TitleFire(Cells[slot.Frame], slot.X, slot.Y, Ember: false, SecondPalette: i == FlashSlot));
            if ((_clock & 3) == 0)
            {
                int cell = Cells[slot.Frame + 1];
                _slots[i] = slot with { Frame = cell >= 0 ? slot.Frame + 1 : cell == LoopFrame ? FireFrame : None };
            }
        }

        _nextSprites = next;
        _clock++;
    }

    private void StepFlight()
    {
        if (_slots[HelicopterSlot].Frame < 0)
        {
            _slots[HelicopterSlot] = _slots[HelicopterSlot] with { Frame = HelicopterFrame };
        }

        if (_clock < FlightBegins)
        {
            if (_clock % BurstPeriod == 0)
            {
                StartBurst(Bursts[_clock / BurstPeriod % Bursts.Length]);
            }

            return;
        }

        if (_slots[FlashSlot].Frame < 0)
        {
            _slots[FlashSlot] = new Slot(FlashFrame, 100, 99);
        }

        int push = (_clock - PushOffset) << 8;
        _helicopterX -= push;
        _helicopterY -= push / 2;
        PlaceHelicopter();
    }

    private void PlaceHelicopter() =>
        _slots[HelicopterSlot] = _slots[HelicopterSlot] with { X = _helicopterX >> 16, Y = _helicopterY >> 16 };

    private void StartBurst((int X, int Y) place)
    {
        for (int i = LastFireSlot; i > FlashSlot; i--)
        {
            if (_slots[i].Frame < 0)
            {
                _slots[i] = new Slot(0, place.X, place.Y);
                PlaySound(TitleFires.BurstSound(i), TitleFires.BurstVolumes(place.X), BurstVoices);
                return;
            }
        }
    }

    private void PlaySound(int sound, int volumes, int voices) =>
        _sounds.Add(new AudioCue(AudioCueKind.TitleSound, sound, volumes, voices));

    private readonly record struct Slot(int Frame, int X, int Y);
}
