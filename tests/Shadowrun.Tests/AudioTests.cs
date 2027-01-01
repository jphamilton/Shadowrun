using Shadowrun.Assets;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Combat;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Matrix;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class AudioTests
{
    [Fact]
    public void VoicePitch_ChangesOnlyTheTailOfASoundThatStartsAgain()
    {
        // The boat's motor, sound 39, falls from full level in about 200 samples before it starts again.
        short[] plain = RestartMotor(pitch: null);
        short[] swell = RestartMotor(pitch: 0x2C4);
        Assert.NotEqual(plain[..400], swell[..400]);
        Assert.Equal(plain[600..], swell[600..]);
        Assert.Contains(plain[600..], sample => sample != 0);
    }

    private static short[] RestartMotor(int? pitch)
    {
        var motor = new AudioCue(AudioCueKind.Effect, 68, 0x2222, 1);
        var sequencer = new SoundSequencer(SoundCatalogLoader.Load(GameAssets.Load().Sound));
        sequencer.Apply(motor);
        sequencer.RenderFrame();
        sequencer.Apply(motor);
        if (pitch is int value)
        {
            sequencer.Apply(new AudioCue(AudioCueKind.VoicePitch, value, Voices: 1));
        }

        return sequencer.RenderFrame();
    }

    [Fact]
    public void SoundAssets_HaveGameSongsEffectsAndDialogModes()
    {
        GameAssets assets = GameAssets.Load();
        SoundCatalog catalog = SoundCatalogLoader.Load(assets.Sound);

        Assert.Equal(43, catalog.Samples.Count);
        Assert.Equal(2, catalog.Sets.Count);
        Assert.Equal(54, catalog.Effects.Count);
        Assert.Equal([9, 10], catalog.DialogMusicModes);
        Assert.Equal(12, catalog.Game.Songs.Count);
        Assert.Equal(3, catalog.Title.Songs.Count);
        Assert.Contains(catalog.Game.Songs, song => song.Id == 0xF8);
        Assert.Equal(29, catalog.Effects[0x32 / 2].Sound);
        Assert.All(catalog.Samples, sample => Assert.NotEmpty(sample.Pcm));
        Assert.Equal(AssetPaths.SoundRelativePath, assets.Manifest.Files.Sound);
        Assert.Equal(AssetPaths.SamplesRelativePath, assets.Manifest.Files.Samples);
    }

    [Fact]
    public void RoomHeaderMusic_MorgueStartsModeSeven()
    {
        GameSession session = LoadMorgue(locationMusic: 7);

        Assert.Equal(MusicModes.Morgue, session.MusicMode);
        Assert.Contains(session.TakeAudioCues(), cue => cue == new AudioCue(AudioCueKind.Music, MusicModes.Morgue));
    }

    [Fact]
    public void RoomHeaderMusic_NothingToKeep_StartsModeZero()
    {
        GameSession session = LoadMorgue(locationMusic: MusicModes.Keep);

        Assert.Equal(MusicModes.Stop, session.MusicMode);
        Assert.Equal(
            [new AudioCue(AudioCueKind.StopMusic, 0), new AudioCue(AudioCueKind.FadeMainVolume, 0x7F)],
            session.TakeAudioCues());
    }

    [Fact]
    public void FightStart_PlaysMusicSixWithoutKarmaEffect()
    {
        GameSession session = LoadMorgue(locationMusic: 7);
        session.TakeAudioCues();
        PlaceFightingDude(session);

        for (int frame = 0; frame < 220; frame++)
        {
            session.Tick(Idle());
        }

        IReadOnlyList<AudioCue> cues = session.TakeAudioCues();
        Assert.Contains(cues, cue => cue == new AudioCue(AudioCueKind.Music, MusicModes.Fight));
        Assert.DoesNotContain(cues, cue => cue.Kind == AudioCueKind.Effect && cue.Id == SoundEffectOffsets.KarmaGain);
        Assert.Equal(MusicModes.Fight, session.MusicMode);
    }

    [Fact]
    public void MatrixPlay_StartsMusicEight()
    {
        GameSession session = LoadMorgue(locationMusic: 7, matrix: true);
        session.TakeAudioCues();
        session.CallNative(0x7D, [0, 3, 0, 1, Shadowrun.Core.Runners.HiredParty.JakeObjectNumber], session.StartScript(594, [], 0));
        session.Tick(Idle());

        Assert.Equal(MusicModes.Matrix, session.MusicMode);
        Assert.Contains(session.TakeAudioCues(), cue => cue == new AudioCue(AudioCueKind.Music, MusicModes.Matrix));
    }

    [Fact]
    public void DialogMusic_OneAndTwoPlayModesNineAndTen()
    {
        GameSession first = LoadMorgue(locationMusic: 7);
        first.TakeAudioCues();
        first.OpenConversation(partnerSlot: 1, dialogIndex: 78);
        first.WaitForPortraits();
        Assert.Equal(9, first.MusicMode);

        GameSession second = LoadMorgue(locationMusic: 7);
        second.TakeAudioCues();
        second.OpenConversation(partnerSlot: 1, dialogIndex: 2);
        second.WaitForPortraits();
        Assert.Equal(10, second.MusicMode);
    }

    [Fact]
    public void Sequencer_MorgueMusicProducesSamples()
    {
        GameAssets assets = GameAssets.Load();
        var sequencer = new SoundSequencer(SoundCatalogLoader.Load(assets.Sound));
        sequencer.PlayMusic(MusicModes.Morgue);

        bool heard = false;
        for (int frame = 0; frame < 30; frame++)
        {
            short[] stereo = sequencer.RenderFrame();
            Assert.InRange(stereo.Length, 1066, 1068);
            Assert.Equal(0, stereo.Length % 2);
            heard |= stereo.Any(sample => sample != 0);
        }

        Assert.Equal(MusicModes.Morgue, sequencer.MusicMode);
        Assert.True(heard);
    }

    [Fact]
    public void Sequencer_MorgueTempoFifty_AdvancesOneHundredSixtyStepsPerSecond()
    {
        GameAssets assets = GameAssets.Load();
        var sequencer = new SoundSequencer(SoundCatalogLoader.Load(assets.Sound));
        sequencer.PlayMusic(MusicModes.Morgue);

        for (int frame = 0; frame < Simulation.FrameRateHz; frame++)
        {
            sequencer.RenderFrame();
        }

        Assert.Equal(160, sequencer.SongSteps);
    }

    [Fact]
    public void Sequencer_RenderFiftyMillisecondBuffers_AdvancesOneHundredSixtyStepsPerSecond()
    {
        GameAssets assets = GameAssets.Load();
        var sequencer = new SoundSequencer(SoundCatalogLoader.Load(assets.Sound));
        sequencer.PlayMusic(MusicModes.Morgue);

        var stereo = new short[SoundSequencer.SampleRate / 20 * 2];
        for (int buffer = 0; buffer < 20; buffer++)
        {
            sequencer.Render(stereo);
        }

        Assert.Equal(160, sequencer.SongSteps);
        Assert.Contains(stereo, sample => sample != 0);
    }

    [Fact]
    public void SoundPan_CenterLevelFf_YieldsLeft3ERight3F()
    {
        (int left, int right) = SoundPan.Volumes(0xFF, SoundPan.CenterPan);

        Assert.Equal(0x3E, left);
        Assert.Equal(0x3F, right);
        Assert.Equal(0, SoundPan.PanFromObject(0, 0, 0x0600));
        Assert.Equal(0, SoundPan.PanFromObject(0x0100, 0, 0x0800));
        Assert.Equal(0x40, SoundPan.PanFromObject(0, 0, 0x0500));
    }

    [Fact]
    public void Sequencer_SongVolumeTwenty_KeepsMorguePeakBelowFullScale()
    {
        GameAssets assets = GameAssets.Load();
        var sequencer = new SoundSequencer(SoundCatalogLoader.Load(assets.Sound));
        sequencer.PlayMusic(MusicModes.Morgue);

        int peak = 0;
        int clips = 0;
        for (int frame = 0; frame < 90; frame++)
        {
            foreach (short sample in sequencer.RenderFrame())
            {
                int abs = Math.Abs(sample);
                peak = Math.Max(peak, abs);
                if (abs >= short.MaxValue)
                {
                    clips++;
                }
            }
        }

        Assert.Equal(0x20, SoundSequencer.SongVolume);
        Assert.Equal(0x7F, SoundSequencer.MainVolume);
        Assert.Equal(0, clips);
        Assert.InRange(peak, 1, 20000);
    }

    [Fact]
    public void Sequencer_SongVolumePan_RaisesMorguePeak()
    {
        GameAssets assets = GameAssets.Load();
        SoundCatalog catalog = SoundCatalogLoader.Load(assets.Sound);
        var quiet = new SoundSequencer(catalog);
        var loud = new SoundSequencer(catalog);
        quiet.PlayMusic(MusicModes.Morgue);
        loud.PlayMusic(MusicModes.Morgue);
        loud.Apply(new AudioCue(AudioCueKind.SongVolume, SoundPan.Pack(0x3E, 0x3F)));

        int quietPeak = 0;
        int loudPeak = 0;
        for (int frame = 0; frame < 90; frame++)
        {
            foreach (short sample in quiet.RenderFrame())
            {
                quietPeak = Math.Max(quietPeak, Math.Abs(sample));
            }

            foreach (short sample in loud.RenderFrame())
            {
                loudPeak = Math.Max(loudPeak, Math.Abs(sample));
            }
        }

        Assert.True(loudPeak > quietPeak);
    }

    [Fact]
    public void Sequencer_MorguePatchVolumes_ScaleQuieterSounds()
    {
        GameAssets assets = GameAssets.Load();
        SoundCatalog catalog = SoundCatalogLoader.Load(assets.Sound);
        Song song = catalog.Game.Songs.Single(candidate => candidate.Id == 0xF8);

        Assert.Equal(143, catalog.Game.Sounds[74].Volume);
        Assert.Equal(199, catalog.Game.Sounds[60].Volume);
        Assert.Equal(247, catalog.Game.Sounds[59].Volume);
        Assert.Equal(222, catalog.Game.Sounds[67].Volume);
        Assert.Equal(255, catalog.Game.Sounds[79].Volume);
        Assert.Contains((byte)74, song.Instruments);
        Assert.Contains((byte)79, song.Instruments);
        Assert.Equal(97, song.Left[6]);
        Assert.Equal(190, song.Right[6]);
        Assert.Equal(40, catalog.Game.Instruments[catalog.Game.Sounds[79].Instrument].Sample);
    }

    [Fact]
    public void Sequencer_MorgueSampleVolumes_SampleFortyHasTheHighestRms()
    {
        GameAssets assets = GameAssets.Load();
        SoundCatalog catalog = SoundCatalogLoader.Load(assets.Sound);
        int[] morgueSamples = [9, 17, 26, 27, 28, 29, 30, 33, 34, 35, 38, 39, 40];
        double loudest = 0;
        int loudestIndex = -1;
        foreach (int index in morgueSamples)
        {
            short[] pcm = catalog.Samples[index].Pcm;
            double rms = Math.Sqrt(pcm.Average(value => (double)value * value));
            if (rms > loudest)
            {
                loudest = rms;
                loudestIndex = index;
            }
        }

        Assert.Equal(40, loudestIndex);
        Assert.InRange(loudest, 11000, 12500);
        Assert.True(catalog.Samples[40].Pcm.Min() < 0);
        Assert.True(catalog.Samples[40].Pcm.Max() > 0);
    }

    [Fact]
    public void Effect_KarmaGain_PlaysBelowFullScale()
    {
        GameAssets assets = GameAssets.Load();
        var sequencer = new SoundSequencer(SoundCatalogLoader.Load(assets.Sound));
        sequencer.PlayEffect(SoundEffectOffsets.KarmaGain, SoundPan.Pack(0x3E, 0x3F), voices: 7);

        int peak = 0;
        for (int frame = 0; frame < 30; frame++)
        {
            foreach (short sample in sequencer.RenderFrame())
            {
                peak = Math.Max(peak, Math.Abs(sample));
            }
        }

        Assert.InRange(peak, 1, 20000);
    }

    [Fact]
    public void DialogEnd_RoomThatKeepsMusic_ReturnsToTheSongFromTheRoomBefore()
    {
        GameSession street = LoadMorgue(locationMusic: 12);
        GameSession building = LoadMorgue(locationMusic: MusicModes.Keep, state: street.State);
        Assert.Equal(12, building.MusicMode);
        Assert.Empty(building.TakeAudioCues());

        building.OpenConversation(partnerSlot: 1, dialogIndex: 16);
        building.WaitForPortraits();
        Assert.Equal(10, building.MusicMode);
        EndTalk(building);

        Assert.Equal(12, building.MusicMode);
        Assert.Equal(
            [new AudioCue(AudioCueKind.Music, 10), new AudioCue(AudioCueKind.Music, 12)],
            building.TakeAudioCues().Where(cue => cue.Kind == AudioCueKind.Music));
    }

    [Fact]
    public void FightLeftBehind_RoomThatKeepsMusic_PlaysTheSongFromBeforeTheFight()
    {
        GameSession street = LoadMorgue(locationMusic: 12);
        street.CallNative(0xAB, [1], street.StartScript(0, [], 0));
        Assert.Equal(MusicModes.Fight, street.MusicMode);

        GameSession building = LoadMorgue(locationMusic: MusicModes.Keep, state: street.State);

        Assert.Equal(12, building.MusicMode);
        Assert.Contains(new AudioCue(AudioCueKind.Music, 12), building.TakeAudioCues());
    }

    [Theory]
    [InlineData(false, 12)]
    [InlineData(true, 3)]
    public void MatrixExit_RoomThatKeepsMusic_PlaysTheSongFromBeforeTheLastFightOrElseTheRun(bool fought, int expected)
    {
        GameSession street = LoadMorgue(locationMusic: 3);
        if (fought)
        {
            ScriptTask task = street.StartScript(0, [], 0);
            street.CallNative(0xAB, [1], task);
            street.CallNative(0xBF, [1], task);
        }

        LoadMorgue(locationMusic: 12, state: street.State);
        GameSession office = LoadMorgue(locationMusic: MusicModes.Keep, matrix: true, state: street.State);
        office.CallNative(0x7D, [0, 3, 0, 0, Shadowrun.Core.Runners.HiredParty.JakeObjectNumber], office.StartScript(594, [], 0));
        office.Tick(Idle());
        while (office.Matrix is { Finished: false })
        {
            office.Tick(Idle());
        }

        GameSession back = LoadMorgue(locationMusic: MusicModes.Keep, state: street.State);

        Assert.Equal(expected, back.MusicMode);
        Assert.Contains(new AudioCue(AudioCueKind.Music, expected), back.TakeAudioCues());
    }

    [Fact]
    public void DialogDuringFight_RestoresPreFightSongAtFightEnd()
    {
        GameSession session = LoadMorgue(locationMusic: 7);
        ScriptTask task = session.StartScript(0, [], 0);
        session.CallNative(0xAB, [1], task);
        Assert.Equal(MusicModes.Fight, session.MusicMode);

        session.OpenConversation(partnerSlot: 1, dialogIndex: 78);
        session.WaitForPortraits();
        Assert.Equal(9, session.MusicMode);
        task.Ended = true;
        EndTalk(session);
        Assert.Equal(MusicModes.Fight, session.MusicMode);

        session.CallNative(0xBF, [1], task);
        Assert.Equal(MusicModes.Morgue, session.MusicMode);
    }

    [Fact]
    public void FightEnd_RoomMusicOff_StopsAndDialogEndKeepsStop()
    {
        GameSession session = LoadMorgue(locationMusic: 7);
        ScriptTask task = session.StartScript(0, [], 0);
        session.CallNative(0xAB, [1], task);
        session.State.BackgroundMusic = BackgroundMusic.Event;
        session.CallNative(0xBF, [1], task);
        Assert.Equal(MusicModes.Stop, session.MusicMode);

        session.OpenConversation(partnerSlot: 1, dialogIndex: 0);
        session.WaitForPortraits();
        task.Ended = true;
        EndTalk(session);
        Assert.Equal(MusicModes.Stop, session.MusicMode);
    }

    private static void EndTalk(GameSession session)
    {
        var idle = new SessionInput(WalkInput.None, PointerInput.None, false, false, 0);
        for (int frame = 0; frame < GameSession.GreetingFrames; frame++)
        {
            session.Tick(idle);
        }

        session.Tick(idle with { Cancel = true });
        session.WaitForPortraits();
        Assert.Null(session.Conversation);
    }

    [Fact]
    public void Sequencer_GameModeTwoAfterTitle_StartsGameSong()
    {
        GameAssets assets = GameAssets.Load();
        var sequencer = new SoundSequencer(SoundCatalogLoader.Load(assets.Sound));
        sequencer.PlayTitleSong(TitleSongs.Theme);
        for (int frame = 0; frame < 30; frame++)
        {
            sequencer.RenderFrame();
        }

        Assert.True(sequencer.SongSteps > 0);
        sequencer.PlayMusic(2);

        Assert.Equal(2, sequencer.MusicMode);
        Assert.Equal(0, sequencer.SongSteps);
    }

    [Fact]
    public void Sequencer_TrackWithoutWait_DoesNotHang()
    {
        GameAssets assets = GameAssets.Load();
        SoundCatalog catalog = SoundCatalogLoader.Load(assets.Sound);
        Song morgue = catalog.Game.Songs.Single(song => song.Id == 0xF8);
        Song noWaits = morgue with
        {
            Patterns = [.. morgue.Patterns.Select(_ => (IReadOnlyList<SongEvent>)[])],
            Id = 0xF8
        };
        SoundSet game = catalog.Game with { Songs = [noWaits] };
        var sequencer = new SoundSequencer(catalog with { Sets = [game, catalog.Title] });
        sequencer.PlayMusic(MusicModes.Morgue);

        for (int frame = 0; frame < 30; frame++)
        {
            sequencer.RenderFrame();
        }

        Assert.True(sequencer.SongSteps > 0);
    }

    [Fact]
    public void Effect_DurationTwentyNineTicksAtFiftyHertz_HoldsForThirtyFiveFrames()
    {
        SoundSequencer sequencer = NewSequencer();
        Assert.Equal(29, sequencer.Catalog.Game.Sounds[13].Duration);
        sequencer.PlayEffect(MorticianScream, FullCenter, voices: 3);

        Assert.InRange(FramesUntilSilent(sequencer, limit: 120), 34, 38);
    }

    [Fact]
    public void Effect_KeepsPlayingWhenMusicStops()
    {
        SoundSequencer sequencer = NewSequencer();
        sequencer.PlayEffect(MorticianScream, FullCenter, voices: 3);
        sequencer.RenderFrame();
        sequencer.StopMusic();

        Assert.InRange(FramesUntilSilent(sequencer, limit: 120), 33, 37);
    }

    [Fact]
    public void Effect_LevelZeroOnTheSameVoice_SilencesTheSoundPlaying()
    {
        const int longSound = 0x2A;
        SoundSequencer sequencer = NewSequencer();
        Assert.Equal(105, sequencer.Catalog.Game.Sounds[38].Duration);
        sequencer.PlayEffect(longSound, FullCenter, voices: 1);
        short[] playing = [.. Enumerable.Range(0, 30).SelectMany(_ => sequencer.RenderFrame())];
        Assert.Contains(playing, sample => Math.Abs((int)sample) > 100);
        sequencer.PlayEffect(longSound, volume: 0, voices: 1);

        Assert.InRange(FramesUntilSilent(sequencer, limit: 120), 1, 2);
    }

    [Fact]
    public void Effects_AllFallSilentExceptTheOneWithoutEnvelopeOrDuration()
    {
        const int endless = 0x68;
        SoundCatalog catalog = SoundCatalogLoader.Load(GameAssets.Load().Sound);
        for (int offset = 0; offset < catalog.Effects.Count * 2; offset += 2)
        {
            var sequencer = new SoundSequencer(catalog);
            sequencer.PlayEffect(offset, FullCenter, voices: 3);
            int frames = FramesUntilSilent(sequencer, limit: 600);

            Assert.True(offset == endless ? frames == 600 : frames < 600, $"Effect ${offset:X2} lasted {frames} frames.");
        }
    }

    [Fact]
    public void TempoList_StaysAtItsEnd()
    {
        SoundCatalog catalog = SoundCatalogLoader.Load(GameAssets.Load().Sound);
        Song morgue = catalog.Game.Songs.Single(song => song.Id == 0xF8);
        SongEvent[] pattern = [.. Enumerable.Range(0, 1200).SelectMany(_ => new[]
        {
            new SongEvent(SongEventKind.Note, 0x50, 0, 0x0F, 0),
            new SongEvent(SongEventKind.Wait, 0, 0, 0, 0)
        })];
        Song song = morgue with
        {
            Tracks = [[0], [], [], [], [], [], [], []],
            Patterns = [pattern],
            TempoList =
            [
                new SongEvent(SongEventKind.Volume, 0, 0xFF, 0xFF, 0),
                new SongEvent(SongEventKind.Wait, 0, 0, 0, 0),
                new SongEvent(SongEventKind.Volume, 0, 0, 0, 0)
            ],
            Instruments = [59]
        };
        var sequencer = new SoundSequencer(catalog with { Sets = [catalog.Game with { Songs = [song] }, catalog.Title] });
        sequencer.PlayMusic(MusicModes.Morgue);
        while (sequencer.SongSteps < 40)
        {
            sequencer.RenderFrame();
        }

        // A restart would play the first group again 255 groups, or 1020 steps, later.
        while (sequencer.SongSteps < 1150)
        {
            Assert.All(sequencer.RenderFrame(), sample => Assert.InRange(sample, -1, 1));
        }
    }

    [Fact]
    public void Monophonic_GivesBothSidesTheAverageVolume()
    {
        SoundSequencer sequencer = NewSequencer();
        sequencer.Stereo = false;
        sequencer.PlayEffect(MorticianScream, SoundPan.Pack(0x7F, 0), voices: 3);
        short[] stereo = [.. Enumerable.Range(0, 10).SelectMany(_ => sequencer.RenderFrame())];

        Assert.Contains(stereo, sample => sample != 0);
        Assert.All(stereo.Chunk(2), pair => Assert.Equal(pair[0], pair[1]));
    }

    [Fact]
    public void EffectNative_SendsItsLevelAndVoices()
    {
        GameSession session = LoadMorgue(locationMusic: 7);
        session.TakeAudioCues();
        ScriptTask task = session.StartScript(0, [], 0);
        session.CallNative(0x4C, [0xFFFF, 0x2A, 0xFF, 1], task);
        session.CallNative(0x4C, [0xFFFF, 0x2A, 0, 2], task);

        Assert.Equal(
            [
                new AudioCue(AudioCueKind.Effect, 0x2A, SoundPan.Pack(0x3E, 0x3F), Voices: 1),
                new AudioCue(AudioCueKind.Effect, 0x2A, 0, Voices: 2)
            ],
            session.TakeAudioCues());
    }

    private const int MorticianScream = 0x16;
    private static readonly int FullCenter = SoundPan.Pack(0x3E, 0x3F);

    private static SoundSequencer NewSequencer() => new(SoundCatalogLoader.Load(GameAssets.Load().Sound));

    private static int FramesUntilSilent(SoundSequencer sequencer, int limit)
    {
        int last = 0;
        for (int frame = 1; frame <= limit; frame++)
        {
            if (sequencer.RenderFrame().Any(sample => Math.Abs((int)sample) > 1))
            {
                last = frame;
            }
        }

        return last;
    }

    private static GameSession LoadMorgue(int locationMusic, bool matrix = false, GameState? state = null)
    {
        GameAssets assets = GameAssets.Load();
        LocationEntry spawn = assets.Locations.Entries[GameState.NewGameLocationId];
        LocationHeader header = assets.GetLocation(GameState.NewGameLocationId);
        CameraBox? box = header.Camera is LocationCamera camera
            ? new CameraBox(camera.Min0, camera.Max0, camera.Min1, camera.Max1)
            : null;
        var world = new Overworld(
            GameState.NewGameLocationId,
            spawn.Facing,
            spawn.X,
            spawn.Y,
            spawn.Z,
            WalkCollisionTests.Build(assets, GameState.NewGameLocationId, assets.Morgue),
            box,
            objects: ObjectPlacement.Place(
                header.Actors.Select(actor => new HeaderActor(actor.X, actor.Y, actor.Flags, actor.Actor)).ToArray(),
                assets.Actors.Select(actor => new ActorDefinition(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script)).ToArray(),
                assets.Kinds.Select(kind => new KindDefinition(
                    kind.Index,
                    kind.Name,
                    kind.Flags,
                    new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight))).ToArray(),
                assets.NewGameObjectPool,
                WorldFlags.NewGameProgress,
                spawn.X,
                spawn.Y,
                spawn.Z));
        return new GameSession(
            state ?? GameState.CreateNewGame(),
            world,
            new ScriptCatalog(assets.Scripts.Select(script => new ScriptProgram(
                script.Index,
                script.ScratchBytes,
                script.StackBytes,
                script.ArgumentBytes,
                script.ReturnBytes,
                script.Bytecode)).ToArray()),
            new ConversationBook(assets.Dialogs.Select(dialog => new ConversationDialog(
                dialog.Index,
                dialog.Entries.Select(entry => new ConversationEntry(
                    entry.Key,
                    entry.LearnedKeywords,
                    entry.ScriptId,
                    entry.Text)).ToArray(),
                dialog.Music)).ToArray()),
            assets.Lines,
            assets.Keywords,
            assets.TextNumbers,
            header.Points.Select(point => (point.X, point.Y, point.Z)).ToArray(),
            assets.Actors.Select(actor => new ActorDefinition(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script)).ToArray(),
            assets.Kinds.Select(kind => new KindDefinition(
                kind.Index,
                kind.Name,
                kind.Flags,
                new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight))).ToArray(),
            assets.Locations.Entries.Select(entry => entry.HeaderIndex ?? 0xFFFF).ToArray(),
            assets.NewGameObjectPool,
            random: new GameRandom(() => 0),
            matrixCatalog: matrix
                ? assets.Matrix.ToCatalog()
                : null,
            locationMusic: (byte)locationMusic,
            dialogMusicModes: assets.Sound.DialogMusicModes,
            waveTable: assets.WaveTable,
            actionTimings: assets.ActionTimings, pictures: assets.PictureOf);
    }

    private static void PlaceFightingDude(GameSession session)
    {
        GameAssets assets = GameAssets.Load();
        KindRecord kind = assets.Kinds[0];
        int record = FirstFreeRecord(session.ObjectPoolBytes);
        ObjectPool.SetHealth(session.ObjectPoolBytes, record, 12);
        var dude = new PlacedObject(
            session.World.Objects.Count,
            actor: -1,
            kind.Index,
            kind.Name,
            400 << 2,
            476 << 2,
            64 << 2,
            new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight),
            record,
            script: 360,
            kind.Flags);
        session.World.Objects.Add(dude);
        session.StartObjectScript(dude);
    }

    private static int FirstFreeRecord(byte[] pool)
    {
        for (int record = 0; record < ObjectPool.RecordCount; record++)
        {
            if (record != ObjectPlacement.JakeRecord && ObjectPool.GetHealth(pool, record) == 0)
            {
                return record;
            }
        }

        throw new InvalidOperationException("No free state record.");
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);
}
