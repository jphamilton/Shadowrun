using System.Security.Cryptography;
using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Cutscene;
using Shadowrun.Core.Frontend;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class EndingCreditsTests
{
    private const int FadeFrames = 16;
    private const int FirstCityFrame = EndingScene.LoadFrames + FadeFrames;
    private const int CreditsFrames = 7068;

    [Fact]
    public void EndingScene_LeftAlone_HoldsTheCityFor300Frames()
    {
        var ending = new EndingScene();
        Run(ending, EndingScene.LoadFrames + 1);
        Assert.Equal((FrontendPicture.Ending, 0), (ending.View.Picture, ending.View.Brightness));
        Run(ending, FadeFrames - 1 + EndingScene.CityFrames + 1);
        Assert.Equal(15, ending.View.Brightness);
        Run(ending, 1);
        Assert.Equal(14, ending.View.Brightness);
        Run(ending, 14 + EndingScene.CreditsLoadFrames);
        Assert.Equal(0, ending.View.Brightness);
        Assert.False(ending.Tick(false));
    }

    [Fact]
    public void EndingScene_AnyHeldButton_FadesOutButOnlyOnceTheCityIsLit()
    {
        var ending = new EndingScene();
        for (int i = 0; i < FirstCityFrame + 1; i++)
        {
            Assert.True(ending.Tick(true));
            Assert.Equal(Math.Clamp(i - EndingScene.LoadFrames, 0, 15), ending.View.Brightness);
        }

        Run(ending, 2);
        Assert.Equal(14, ending.View.Brightness);
    }

    [Fact]
    public void EndingScene_Helicopter_StandsFor100FramesThenFliesUpAndLeft()
    {
        var ending = new EndingScene();
        Run(ending, FirstCityFrame + 100);
        Assert.Equal((108, 76), Helicopter(ending));
        Run(ending, 202);
        Assert.Equal((6, 25), Helicopter(ending));
    }

    [Fact]
    public void EndingScene_Sounds_PlayItsSongTheHelicopterAndTenBursts()
    {
        var ending = new EndingScene();
        var sounds = new List<(int Frame, AudioCue Cue)>();
        for (int frame = 1; ending.Tick(false); frame++)
        {
            sounds.AddRange(ending.Sounds.Select(cue => (frame - FirstCityFrame, cue)));
        }

        Assert.Equal(new AudioCue(AudioCueKind.TitleSong, 2), sounds[0].Cue);
        Assert.Equal(new AudioCue(AudioCueKind.TitleSound, 10, 0x44, 0x01), sounds[1].Cue);

        // Two of the twelve bursts find no free place.
        Assert.Equal([8, 16, 24, 32, 40, 56, 64, 72, 80, 88], sounds.Skip(2).Select(sound => sound.Frame));
        Assert.Equal([7, 6, 5, 4, 7, 7, 6, 5, 4, 7], sounds.Skip(2).Select(sound => sound.Cue.Id));
        Assert.All(sounds.Skip(2), sound => Assert.Equal((0xFA, 0xC0), (sound.Cue.Volume, sound.Cue.Voices)));
    }

    [Fact]
    public void Credits_Pages_TurnEvery501FramesAndCannotBeSkipped()
    {
        CreditsRide credits = Credits();
        int pages = GameAssets.Load().Frontend.CreditsPages.Count;
        var turns = new List<int>();
        int page = 0;
        int frame = 1;
        for (; credits.Tick(skip: true); frame++)
        {
            if (credits.Page != page)
            {
                page = credits.Page;
                turns.Add(frame);
            }
        }

        Assert.Equal(14, pages);
        Assert.Equal(Enumerable.Range(1, 14).Select(turn => turn * 501), turns);
        Assert.Equal(CreditsFrames, frame);
    }

    [Fact]
    public void Credits_Text_ComesAndGoesRowByRowIn64Frames()
    {
        CreditsRide credits = Credits();
        Run(credits, 1);
        Assert.Equal([76, 135], ShownRows(credits));
        Run(credits, 63);
        Assert.Equal(64, ShownRows(credits).Length);
        Run(credits, 500 - 64 - 64);
        Assert.Equal(64, ShownRows(credits).Length);
        Run(credits, 1);
        Assert.Equal(62, ShownRows(credits).Length);
        Run(credits, 63);
        Assert.Empty(ShownRows(credits));
    }

    [Fact]
    public void Credits_City_MovesTwiceAsFastInTheBandBelowTheSky()
    {
        CreditsRide credits = Credits();

        // The recorded distance on this frame is 30048.
        Run(credits, 501);
        Assert.Equal((0x40, -56), (credits.Speed, credits.FarRow));
        int city = 30048 >> 7 ^ 0x1FF;
        Assert.Equal([0, city * 2, city * 2, city], new[] { 57, 58, 97, 98 }.Select(credits.FarColumn));
    }

    [Fact]
    public void EndingAndCredits_Pictures_MatchCartridgeCaptures()
    {
        // Each hash is a frame that was pixel-identical to a capture of the USA cartridge.
        GameAssets assets = GameAssets.Load();
        var cityComposer = new FrontendComposer(assets.Frontend, assets.FrontendStreams);
        var ending = new EndingScene();
        Run(ending, 233);
        Assert.Equal("3DF3AE7F532EC818", Hash(cityComposer.Compose(ending.View)));
        Run(ending, 60);
        Assert.Equal("29808D626C6A9A39", Hash(cityComposer.Compose(ending.View)));

        var composer = new SceneComposer(
            assets.CutsceneLists.Scenes[CutsceneCatalog.Credits],
            assets.CutsceneStreams,
            new CreditsText(assets.Frontend.CreditsPages, assets.Frontend.CreditsMap));
        CreditsRide credits = Credits();
        Run(credits, 89);
        Assert.Equal("1277FA54201B7584", Hash(composer.Compose(credits)));
        Run(credits, 1359);
        Assert.Equal("9B3CC61D2A371019", Hash(composer.Compose(credits)));
    }

    [Fact]
    public void Ending_SecondStep_PlaysTheCityThenTheCreditsThenLocation242()
    {
        GameSession session = CutscenePlaybackTests.LoadLocation(395, GameAssets.Load(), includeTriggers: false);
        session.State.Flags.SetScriptWord(GameSession.EndingStepWord, 2);
        for (int frame = 0; frame < 3000 && session.Cutscene is null; frame++)
        {
            Assert.Null(session.Tick(Idle()));
        }

        Assert.NotNull(session.Cutscene?.Ending);
        Assert.Contains(session.TakeAudioCues(), cue => cue.Kind == AudioCueKind.TitleSounds);
        for (int frame = 0; frame < 1000 && session.Cutscene.Ending is not null; frame++)
        {
            Assert.Null(session.Tick(Idle()));
        }

        Assert.Equal((CutsceneCatalog.Credits, true), (session.Cutscene.Scene, session.Cutscene.Mirrored));
        Assert.DoesNotContain(session.TakeAudioCues(), cue => cue.Kind == AudioCueKind.StopMusic);
        int? destination = null;
        int frames = 1;
        for (; destination is null && frames < 8000; frames++)
        {
            destination = session.Tick(Idle());
        }

        Assert.Equal((242, CreditsFrames), (destination, frames));
        Assert.Equal(105, session.RoomWaitFrames);
        Assert.Equal(
            [AudioCueKind.StopMusic, AudioCueKind.GameSounds],
            session.TakeAudioCues().Select(cue => cue.Kind));
    }

    [Fact]
    public void EndingSong_PlaysFromTheTitleSetUntilTheGameSoundsReturn()
    {
        var sequencer = new SoundSequencer(SoundCatalogLoader.Load(GameAssets.Load().Sound));
        sequencer.Apply(new AudioCue(AudioCueKind.TitleSounds, 0));
        Assert.All(sequencer.RenderFrame(), sample => Assert.Equal(0, sample));
        sequencer.Apply(new AudioCue(AudioCueKind.TitleSong, TitleSongs.Ending));
        sequencer.Apply(new AudioCue(AudioCueKind.TitleSound, 10, 0x44, 0x01));
        Assert.Equal(SoundSequencer.MainVolume, sequencer.CurrentMainVolume);
        Assert.Contains(Enumerable.Range(0, 60).SelectMany(_ => sequencer.RenderFrame()), sample => sample != 0);
        sequencer.Apply(new AudioCue(AudioCueKind.GameSounds, 0));
        Assert.False(sequencer.SongPlaying);
        sequencer.Apply(new AudioCue(AudioCueKind.Music, MusicModes.Morgue));
        Assert.True(sequencer.SongPlaying);
    }

    private static CreditsRide Credits() =>
        new(GameAssets.Load().Cutscenes[CutsceneCatalog.Credits], mirrored: true);

    private static (int X, int Y) Helicopter(EndingScene ending)
    {
        TitleFire helicopter = ending.View.Fires.Single(fire => fire.Cell is 0x2F or 0x30);
        return (helicopter.X, helicopter.Y);
    }

    private static int[] ShownRows(CreditsRide credits) =>
        [.. Enumerable.Range(0, SceneComposer.ViewHeight).Where(credits.TextShown)];

    private static string Hash(byte[] picture) => Convert.ToHexString(SHA256.HashData(picture))[..16];

    private static void Run(EndingScene ending, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            Assert.True(ending.Tick(false));
        }
    }

    private static void Run(CreditsRide credits, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            Assert.True(credits.Tick(skip: false));
        }
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);
}
