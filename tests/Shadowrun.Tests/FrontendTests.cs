using System.Security.Cryptography;
using Shadowrun.Assets.Frontend;
using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Frontend;
using Shadowrun.Core.Save;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class FrontendTests
{
    [Fact]
    public void FinishedCheckout_LoadsCommittedAssetsWithoutRom()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal("shadowrun-assets-v1", assets.Manifest.Format);
        Assert.Equal(1606, assets.Lines.Count);
        Assert.Equal(28, assets.Frontend.IntroLines.Count);
        Assert.Equal("THE YEAR IS 2050", assets.Frontend.IntroLines[1]);
        Assert.Equal("START NEW GAME", assets.Frontend.MenuTexts.StartNewGame);
        Assert.NotEmpty(assets.NewGameObjectPool);
        Assert.Equal(3, SoundCatalogLoader.Load(assets.Sound).Title.Songs.Count);
    }

    [Fact]
    public void Frontend_Unattended_FollowsTheCartridgeTimeline()
    {
        FrontendSession frontend = CreateFrontend();
        var starts = new Dictionary<FrontendPicture, int>();
        var shadows = new List<(int Frame, int Offset)>();
        int? shadow = null;
        for (int frame = 1; frame <= 3963; frame++)
        {
            frontend.Tick(FrontendPad.None);
            starts.TryAdd(frontend.View.Picture, frame);
            if (frontend.View.ShadowOffset is int offset && offset != shadow)
            {
                shadows.Add((frame, offset));
            }

            shadow = frontend.View.ShadowOffset;
        }

        Assert.Equal(10, starts[FrontendPicture.Legal]);
        Assert.Equal(207, starts[FrontendPicture.Publishers]);
        Assert.Equal(500, starts[FrontendPicture.Prologue]);
        Assert.Equal(1606, starts[FrontendPicture.City]);
        Assert.Equal(2725, starts[FrontendPicture.Tower]);
        Assert.Equal(3603, starts[FrontendPicture.Menu]);
        Assert.Equal([(2936, 0x9C), (3057, 0xBE), (3178, 0xDF)], shadows);

        // The menu took input at 3662 and times out 300 frames later.
        Assert.Equal(FrontendView.FullBrightness, frontend.View.Brightness);
        frontend.Tick(FrontendPad.None);
        Assert.Equal(FrontendView.FullBrightness - 1, frontend.View.Brightness);
    }

    [Fact]
    public void Frontend_Pictures_MatchCartridgeCaptures()
    {
        // Each hash is a frame that was pixel-identical to a capture of the USA cartridge.
        var expected = new Dictionary<int, string>
        {
            [100] = "AC2F02B1514774EB",
            [300] = "72F1E4A4C10D7266",
            [1400] = "9B58EFBC6B22B3D9",
            [2198] = "8DD034D86BD71664",
            [2758] = "7B9223EEECF9D743",
            [2977] = "5BDFBB96A48712F8",
            [3700] = "E7FD73FE81EA26EB"
        };
        GameAssets assets = GameAssets.Load();
        var composer = new FrontendComposer(assets.Frontend, assets.FrontendStreams);
        FrontendSession frontend = CreateFrontend();
        var actual = new Dictionary<int, string>();
        for (int frame = 1; frame <= 3700; frame++)
        {
            frontend.Tick(FrontendPad.None);
            if (expected.ContainsKey(frame))
            {
                actual[frame] = Convert.ToHexString(SHA256.HashData(composer.Compose(frontend.View)))[..16];
            }
        }

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Prologue_Scroll_MovesOnePixelEveryThreeFramesAndStopsAfterTheLastLine()
    {
        FrontendSession frontend = CreateFrontend();
        Tick(frontend, 516 + 24);
        Assert.Equal(FrontendPhase.Prologue, frontend.Phase);
        Assert.Equal(8, frontend.View.PrologueScroll);
        Assert.Equal(1, frontend.View.PrologueLines);

        Tick(frontend, 900);
        Assert.Equal(232, frontend.View.PrologueScroll);
    }

    [Fact]
    public void Prologue_HeldButton_SkipsTitleAndOpensMenuWithLongTimeout()
    {
        FrontendSession frontend = CreateFrontend();
        Tick(frontend, 520);
        frontend.Tick(FrontendPad.Other);
        TickToMenu(frontend);

        Assert.Equal(["START NEW GAME", "START SAVED GAME", "OPTIONS"], frontend.Rows);
        Assert.Equal(FrontendPicture.Menu, frontend.View.Picture);
        Tick(frontend, FrontendSession.TitleTimeoutOtherwise - 1);
        Assert.Equal(FrontendView.FullBrightness, frontend.View.Brightness);
        Tick(frontend, 3);
        Assert.Equal(FrontendView.FullBrightness - 1, frontend.View.Brightness);
    }

    [Fact]
    public void Frontend_Songs_PlayThemeInPrologueAndMenuSongInMenu()
    {
        FrontendSession frontend = CreateFrontend();
        var songs = new List<(int Frame, int Id)>();
        for (int frame = 1; frame <= 3700; frame++)
        {
            frontend.Tick(FrontendPad.None);
            songs.AddRange(frontend.TakeCues()
                .Where(cue => cue.Kind == FrontendCueKind.Song)
                .Select(cue => (frame, cue.Id)));
        }

        Assert.Equal([(636, TitleSongs.Theme), (3541, TitleSongs.Menu)], songs);
    }

    [Fact]
    public void Frontend_StartNewGame_FlashesFadesThenReturnsNewGame()
    {
        FrontendSession frontend = OpenStartMenu();

        Assert.Equal(FrontendOutcomeKind.Continue, frontend.Tick(FrontendPad.Confirm).Kind);
        int frames = 0;
        FrontendOutcome outcome;
        do
        {
            outcome = frontend.Tick(FrontendPad.None);
            frames++;
        }
        while (outcome.Kind == FrontendOutcomeKind.Continue && frames < 100);

        Assert.Equal(FrontendOutcomeKind.NewGame, outcome.Kind);
        Assert.Equal(32 + 16, frames);
        Assert.Equal(0, frontend.View.Brightness);
    }

    [Fact]
    public void Frontend_ResumeRow_StaysDisabledWhenChecksumFails()
    {
        FrontendSession frontend = OpenStartMenu();
        Press(frontend, FrontendPad.Next);
        Press(frontend, FrontendPad.Confirm);

        Assert.Equal(FrontendPhase.SavedMenu, frontend.Phase);
        Assert.Equal(2, frontend.Selection);
        Press(frontend, FrontendPad.Confirm);
        Assert.Equal(FrontendPhase.StartMenu, frontend.Phase);
    }

    [Fact]
    public void Frontend_Options_ListControlThenStereoThenMusic()
    {
        FrontendSession frontend = OpenStartMenu();
        Press(frontend, FrontendPad.Previous);
        Press(frontend, FrontendPad.Confirm);

        Assert.Equal(FrontendPhase.Options, frontend.Phase);
        Assert.Equal(["CONTROL TYPE B", "STEREOPHONIC", "B.G. MUSIC FULL", "EXIT"], frontend.Rows);

        Press(frontend, FrontendPad.Confirm);
        Assert.Equal("CONTROL TYPE A", frontend.Rows[0]);
        Assert.Equal(SaveOptions.ControlBit, frontend.ControlType);

        Press(frontend, FrontendPad.Next);
        Press(frontend, FrontendPad.Confirm);
        Assert.Equal("MONOPHONIC", frontend.Rows[1]);
        Assert.Equal(0, frontend.Stereo);
    }

    [Fact]
    public void WalkTable_ControlTypeBit_SubtractsPadDirectionTwice()
    {
        WalkStep mapped = WalkTable.FromPad(new WalkInput(true, false, false, false), SaveOptions.ControlBit);

        Assert.Equal(new WalkStep(0, 0, 4), mapped);
    }

    [Fact]
    public void TitleTheme_EndedTracks_StaySilentAndTheSongPlaysOnce()
    {
        Song theme = SoundCatalogLoader.Load(GameAssets.Load().Sound).Title.Songs
            .Single(song => song.Id == TitleSongs.Theme);
        var player = new SongPlayer();
        player.Start(theme);
        var stepsAtMarker = new SortedDictionary<int, int>();
        int steps = 0;
        while (player.Playing && steps < 100_000)
        {
            player.Step();
            stepsAtMarker[player.Marker] = stepsAtMarker.GetValueOrDefault(player.Marker) + 1;
            steps++;
        }

        // Every pattern is 384 steps. The marker counts after the tracks move, so it shows 4 for
        // the last step of a pattern and the next pattern clears it.
        int patterns = steps / 384;
        Assert.Equal(1, steps % 384);
        Assert.Equal([0, 1, 2, 3, 4], stepsAtMarker.Keys);
        Assert.Equal(patterns, stepsAtMarker.Where(entry => entry.Key == 4).Sum(entry => entry.Value) - 1);
    }

    [Fact]
    public void Song_AllTracksEnded_LoopsInTheGameAndStopsOnTheTitle()
    {
        SoundCatalog catalog = SoundCatalogLoader.Load(GameAssets.Load().Sound);
        Song morgue = catalog.Game.Songs.Single(song => song.Id == 0xF8);
        var game = new SoundSequencer(catalog);
        game.PlayMusic(7);
        RenderPastEnd(game, morgue);
        Assert.True(game.SongPlaying);

        var title = new SoundSequencer(catalog);
        title.PlayTitleSong(TitleSongs.Theme);
        RenderPastEnd(title, catalog.Title.Songs.Single(song => song.Id == TitleSongs.Theme));
        Assert.False(title.SongPlaying);
    }

    [Fact]
    public void Frontend_MenuTimeouts_PlayTheAttractSceneAndTheTitleInTurn()
    {
        FrontendSession frontend = OpenStartMenu();

        Assert.Equal("Attract", NextScene(frontend));
        Assert.Equal("Prologue", NextScene(frontend));
        Assert.Equal("Attract", NextScene(frontend));
        Assert.Equal("Prologue", NextScene(frontend));
    }

    [Fact]
    public void Frontend_StartedAtTheMenu_PlaysTheTitleBeforeTheAttractScene()
    {
        FrontendSession frontend = CreateFrontend(startAtMenu: true);

        Assert.Equal("Prologue", NextScene(frontend));
        Assert.Equal("Attract", NextScene(frontend));
    }

    [Fact]
    public void Frontend_AfterAttract_PlaysTheMenuSong84FramesLater()
    {
        FrontendSession frontend = OpenStartMenu();
        NextScene(frontend);
        frontend.TakeCues();
        int frames = 0;
        var cues = new List<FrontendCue>();
        while (!cues.Exists(cue => cue.Kind == FrontendCueKind.Song))
        {
            Assert.Equal(FrontendOutcomeKind.Continue, frontend.Tick(FrontendPad.None).Kind);
            cues.AddRange(frontend.TakeCues());
            frames++;
            Assert.InRange(frames, 1, 100);
        }

        Assert.Equal(84, frames);
        Assert.Equal(FrontendCueKind.Silence, cues[0].Kind);
        Assert.Equal(TitleSongs.Menu, cues[^1].Id);
    }

    [Fact]
    public void TitleReplay_MenuSongDipsThenPlaysUntilTheTheme()
    {
        FrontendSession frontend = OpenStartMenu();
        NextScene(frontend);
        TickToMenu(frontend);
        frontend.TakeCues();
        var cues = new List<(int Frame, FrontendCueKind Kind, int Value)>();
        for (int frame = 1; cues.Count == 0 || cues[^1].Kind != FrontendCueKind.Song; frame++)
        {
            Assert.InRange(frame, 1, 4000);
            frontend.Tick(FrontendPad.None);
            cues.AddRange(frontend.TakeCues()
                .Where(cue => cue.Kind is not FrontendCueKind.Sound)
                .Select(cue => (frame, cue.Kind, cue.Value)));
        }

        // Recorded in the cartridge: fade at 6305, back up at 6321, title volume at 6325, theme at 6462.
        int fade = cues[0].Frame;
        Assert.Equal(
            [
                (0, FrontendCueKind.FadeMainVolume, 0),
                (16, FrontendCueKind.FadeMainVolume, 0x7F),
                (20, FrontendCueKind.FadeStep, 10),
                (20, FrontendCueKind.MainVolume, 0x7F),
                (157, FrontendCueKind.MainVolume, 0),
                (157, FrontendCueKind.FadeMainVolume, 0x7F),
                (157, FrontendCueKind.Song, 0)
            ],
            cues.Select(cue => (cue.Frame - fade, cue.Kind, cue.Value)));
    }

    [Fact]
    public void MenuSounds_AfterAGlintRestarts_UseOnlyTheFirstVoice()
    {
        FrontendSession frontend = OpenStartMenu();
        List<FrontendCue> sounds = [.. frontend.TakeCues().Where(cue => cue.Kind == FrontendCueKind.Sound)];
        Assert.Equal([(2, 0xA4, 3), (3, 0x4A, 3)], sounds.Select(cue => (cue.Id, cue.Value, cue.Voices)));

        frontend.Tick(FrontendPad.Next);
        Assert.Equal((9, 0x22, 3), SoundIn(frontend.TakeCues()));

        for (int frame = 0; sounds.Count == 2; frame++)
        {
            Assert.InRange(frame, 0, 2000);
            frontend.Tick(FrontendPad.None);
            sounds.AddRange(frontend.TakeCues().Where(cue => cue.Kind == FrontendCueKind.Sound));
        }

        Assert.Equal(0x0E, sounds[2].Voices);
        frontend.Tick(FrontendPad.Next);
        FrontendCue move = frontend.TakeCues().Single(cue => cue is { Kind: FrontendCueKind.Sound, Id: 9 });
        Assert.Equal((0x22, 1), (move.Value, move.Voices));
    }

    private static (int Id, int Value, int Voices) SoundIn(IReadOnlyList<FrontendCue> cues)
    {
        FrontendCue sound = cues.Single(cue => cue.Kind == FrontendCueKind.Sound);
        return (sound.Id, sound.Value, sound.Voices);
    }

    [Fact]
    public void TitleSong_KeepsTheSongVolumeOfTheLastRoomUntilPowerOn()
    {
        var sequencer = new SoundSequencer(SoundCatalogLoader.Load(GameAssets.Load().Sound));
        sequencer.PlayMusic(MusicModes.Morgue);
        sequencer.Apply(new AudioCue(AudioCueKind.SongVolume, 0));
        sequencer.Apply(new FrontendCue(FrontendCueKind.Silence));
        sequencer.PlayTitleSong(TitleSongs.Menu);
        Assert.Equal(0, Peak(sequencer));

        sequencer.Apply(new FrontendCue(FrontendCueKind.SongVolume, Value: 0x20));
        sequencer.PlayTitleSong(TitleSongs.Menu);
        Assert.True(Peak(sequencer) > 0);

        FrontendSession boot = CreateFrontend();
        Tick(boot, 100);
        Assert.Contains(new FrontendCue(FrontendCueKind.SongVolume, Value: 0x20), boot.TakeCues());
    }

    private static int Peak(SoundSequencer sequencer)
    {
        int peak = 0;
        for (int frame = 0; frame < 120; frame++)
        {
            peak = Math.Max(peak, sequencer.RenderFrame().Max(sample => Math.Abs((int)sample)));
        }

        return peak;
    }

    [Fact]
    public void LeavingTheTitle_FadesTheRoomSongInFromNothing()
    {
        var sequencer = new SoundSequencer(SoundCatalogLoader.Load(GameAssets.Load().Sound));
        sequencer.SetFadeStep(10);
        sequencer.LoadGameSet();

        // The volume falls while the game's sounds and the first room load: 127 takes 16 moves of 8.
        sequencer.Render(new short[2560 * 2 * 16]);
        Assert.Equal(0, sequencer.CurrentMainVolume);
        sequencer.PlayMusic(MusicModes.Morgue);

        // One move of 8 every 2560 stereo samples: 120 after 15 moves, full after 16.
        sequencer.Render(new short[2560 * 2 * 15]);
        Assert.Equal(120, sequencer.CurrentMainVolume);
        sequencer.Render(new short[2560 * 2]);
        Assert.Equal(0x7F, sequencer.CurrentMainVolume);
    }

    [Fact]
    public void Frontend_ButtonHeldFromTheRoom_DoesNotChooseARow()
    {
        FrontendSession frontend = CreateFrontend(startAtMenu: true);
        for (int i = 0; i < 400; i++)
        {
            Assert.Equal(FrontendOutcomeKind.Continue, frontend.Tick(FrontendPad.Confirm).Kind);
        }

        Assert.Equal(3, frontend.Rows.Count);
        frontend.Tick(FrontendPad.None);
        frontend.Tick(FrontendPad.Confirm);
        Tick(frontend, 47);
        Assert.Equal(FrontendOutcomeKind.NewGame, frontend.Tick(FrontendPad.None).Kind);
    }

    [Fact]
    public void Reset_ButtonsHeldOnAReadFrame_AsksForPowerOn()
    {
        const FrontendPad held = FrontendPad.Reset | FrontendPad.Confirm | FrontendPad.Next | FrontendPad.Other;
        FrontendSession boot = CreateFrontend();
        Tick(boot, 100);
        Assert.Equal(FrontendOutcomeKind.Continue, boot.Tick(held).Kind);

        FrontendSession prologue = CreateFrontend();
        Tick(prologue, 700);
        Assert.Equal(FrontendOutcomeKind.Reset, prologue.Tick(held).Kind);

        Assert.Equal(FrontendOutcomeKind.Reset, OpenStartMenu().Tick(held).Kind);
    }

    [Theory]
    [InlineData(0x3030, true)]
    [InlineData(0xB030, false)]
    [InlineData(0x3020, false)]
    public void Reset_InARoom_NeedsExactlyLRStartAndSelect(int pad, bool resets)
    {
        GameSession session = ContentCompletionTests.LoadLocation(GameState.NewGameLocationId);

        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, HeldPad: (ushort)pad));

        Assert.Equal(resets, session.ResetRequested);
    }

    [Fact]
    public void AttractScene_IsANewGameWithFullMusicWhateverTheOptionSays()
    {
        var sram = new byte[SaveChecksum.SramSize];
        SaveOptions.WriteDefaults(sram);
        sram[SaveOptions.Offset + 2] = BackgroundMusic.Off;
        SaveOptions.WriteChecksum(sram);
        byte[] before = [.. sram];

        GameState state = GameState.CreateAttractScene(sram);

        Assert.Equal(0xAB, GameState.AttractLocationId);
        Assert.Equal(0x03, state.BackgroundMusic);
        Assert.Equal(before, sram);
    }

    [Theory]
    [InlineData(0x8000, true)]
    [InlineData(0x0010, true)]
    [InlineData(0x0100, false)]
    public void AttractScene_HeldButton_EndsItButTheDPadDoesNot(int pad, bool ends)
    {
        GameSession session = LoadAttract();
        for (int i = 0; i < 10; i++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, HeldPad: (ushort)pad));
        }

        Assert.Equal(ends, session.LocationLoopEnded);
    }

    [Fact]
    public void AttractScene_Unattended_MatchesTheRecordedRoom()
    {
        GameSession session = LoadAttract();
        int frames = 0;
        while (!session.LocationLoopEnded && frames < 2000)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
            frames++;
            if (frames == 23)
            {
                Assert.Equal((438 * 4, 359 * 4 + 1), Place(662));
            }
        }

        // Script 393 waits 1, 1300, 100, and 50 frames. The places were recorded from the cartridge.
        Assert.Equal(1451, frames);
        Assert.Equal((367 * 4 + 1, 498 * 4), Place(1065));
        Assert.Equal((394 * 4 + 1, 479 * 4), Place(1053));

        (int X, int Y) Place(int actor)
        {
            PlacedObject found = session.World.Objects.Single(obj => obj.Actor == actor);
            return (found.FineX, found.FineY);
        }
    }

    private static GameSession LoadAttract() => ContentCompletionTests.LoadLocation(
        GameState.AttractLocationId,
        GameState.CreateAttractScene(new byte[SaveChecksum.SramSize]));

    /// <summary>Runs until the front end leaves the menu for the attract scene or the prologue.</summary>
    private static string NextScene(FrontendSession frontend)
    {
        bool prologue = frontend.Phase == FrontendPhase.Prologue;
        for (int i = 0; i < 8000; i++)
        {
            if (frontend.Tick(FrontendPad.None).Kind == FrontendOutcomeKind.Attract)
            {
                return "Attract";
            }

            if (frontend.Phase == FrontendPhase.Prologue && !prologue)
            {
                return "Prologue";
            }

            prologue = frontend.Phase == FrontendPhase.Prologue;
        }

        return "Nothing";
    }

    [Fact]
    public void TitleVolume_FadeStepTen_ReachesFullVolumeInThirteenSteps()
    {
        var sequencer = new SoundSequencer(SoundCatalogLoader.Load(GameAssets.Load().Sound));
        sequencer.SetFadeStep(10);
        sequencer.SetMainVolume(0);
        sequencer.FadeMainVolume(SoundSequencer.MainVolume);

        // One fade step is 640 clocks of 8 kHz, or 2560 stereo samples.
        sequencer.Render(new short[2560 * 2 * 12]);
        Assert.Equal(120, sequencer.CurrentMainVolume);
        sequencer.Render(new short[2560 * 2]);
        Assert.Equal(0x7F, sequencer.CurrentMainVolume);
    }

    [Fact]
    public void SaveOptions_FailedChecksum_RestoresDefaults()
    {
        var sram = new byte[SaveChecksum.SramSize];
        SaveOptions.EnsureValid(sram);

        Assert.True(SaveOptions.Matches(sram));
        Assert.Equal(SaveOptions.StereoDefault, sram[SaveOptions.Offset]);
        Assert.Equal(SaveOptions.ControlDefault, sram[SaveOptions.Offset + 1]);
        Assert.Equal(SaveOptions.MusicDefault, sram[SaveOptions.Offset + 2]);
    }

    [Theory]
    [InlineData(0x80, 0x00, 0x03, 0x34)]
    [InlineData(0x80, 0x00, 0x20, 0xD6)]
    public void SaveOptions_Checksum_CarriesIntoTheNextSum(byte stereo, byte control, byte music, byte checksum)
    {
        var sram = new byte[SaveChecksum.SramSize];
        sram[SaveOptions.Offset] = stereo;
        sram[SaveOptions.Offset + 1] = control;
        sram[SaveOptions.Offset + 2] = music;

        Assert.Equal(checksum, SaveOptions.ComputeChecksum(sram));
    }

    private static void RenderPastEnd(SoundSequencer sequencer, Song song)
    {
        var player = new SongPlayer();
        player.Start(song);
        int length = 0;
        while (player.Playing)
        {
            player.Step();
            length++;
        }

        var buffer = new short[1024];
        while (sequencer.SongSteps < length + 2)
        {
            sequencer.Render(buffer);
        }
    }

    private static FrontendSession CreateFrontend(bool startAtMenu = false)
    {
        GameAssets assets = GameAssets.Load();
        return new FrontendSession(
            FrontendContentLoader.Load(assets, SoundCatalogLoader.Load(assets.Sound)),
            new byte[SaveChecksum.SramSize],
            startAtMenu);
    }

    private static FrontendSession OpenStartMenu()
    {
        FrontendSession frontend = CreateFrontend();
        Tick(frontend, 520);
        frontend.Tick(FrontendPad.Other);
        TickToMenu(frontend);
        return frontend;
    }

    private static void TickToMenu(FrontendSession frontend)
    {
        for (int i = 0; i < 400 && frontend.Rows.Count == 0; i++)
        {
            frontend.Tick(FrontendPad.None);
        }
    }

    private static void Press(FrontendSession frontend, FrontendPad pad)
    {
        frontend.Tick(pad);
        frontend.Tick(FrontendPad.None);
    }

    private static void Tick(FrontendSession frontend, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            frontend.Tick(FrontendPad.None);
        }
    }
}
