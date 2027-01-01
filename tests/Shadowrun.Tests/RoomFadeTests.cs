using Shadowrun.Assets.Loading;
using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class RoomFadeTests
{
    private const int KingDialog = 92;
    private static readonly SessionInput Idle = new(WalkInput.None, PointerInput.None, false, false, 0);

    [Fact]
    public void RoomChange_QuickRoom_CutsToBlackAfterOneDarkerStep()
    {
        // Location 31, recorded: dark after 10 frames, the old song stops 10 later, and song 7 is ready 20 later.
        var change = new RoomChange(31, TimeOf(31), new BrightnessFade(), new MusicChange(true, 7));
        Assert.Equal([new AudioCue(AudioCueKind.FadeMainVolume, 0)], change.TakeAudioCues());

        var light = new List<int>();
        int silent = 0;
        int left = 0;
        int frame = 0;
        while (!change.Finished)
        {
            change.Tick();
            frame++;
            light.Add(change.Brightness);
            left = change.LeavesRoom ? frame : left;
            silent = change.TakeAudioCues().Contains(new AudioCue(AudioCueKind.StopMusic, 0)) ? frame : silent;
        }

        Assert.Equal([.. Enumerable.Repeat(15, 9), 14, .. Enumerable.Repeat(0, 20)], light);
        Assert.Equal(11, left);
        Assert.Equal(20, silent);
    }

    [Fact]
    public void RoomChange_SlowRoom_GetsDarkOneStepEveryTwoFrames()
    {
        // Location 73, recorded: 14 on frame 10, 0 on frame 38, and still the old room until frame 104.
        var change = new RoomChange(73, TimeOf(73), new BrightnessFade(), new MusicChange(false, null));
        var light = new List<int> { change.Brightness };
        int left = 0;
        while (left == 0)
        {
            change.Tick();
            light.Add(change.Brightness);
            left = change.LeavesRoom ? light.Count - 1 : 0;
        }

        Assert.Equal((15, 14, 13, 1, 0), (light[9], light[10], light[12], light[37], light[38]));
        Assert.Equal(105, left);
        Assert.Empty(change.TakeAudioCues());
    }

    [Fact]
    public void RoomChange_FirstRoomOfAGame_WaitsForTheGameSounds()
    {
        var fade = new BrightnessFade();
        fade.Blacken();
        var change = new RoomChange(31, TimeOf(31), fade, new MusicChange(true, 7), RoomChange.GameSoundFrames);
        int frames = 0;
        while (!change.Finished)
        {
            change.Tick();
            Assert.Equal(0, change.Brightness);
            frames++;
        }

        Assert.Equal(108 + 10 + 20, frames);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData(0, 0)]
    [InlineData(2, 12)]
    [InlineData(12, 18)]
    public void RoomChange_ANewSong_TakesItsOwnTimeToLoad(int? song, int extra) =>
        Assert.Equal(extra, RoomLoadTimes.SongFrames(song));

    [Fact]
    public void RoomChange_EveryLocation_HasAMeasuredTime()
    {
        foreach (int header in GameAssets.Load().Locations.Entries.Select(entry => entry.HeaderIndex).OfType<int>())
        {
            Assert.InRange(RoomLoadTimes.Of(header).DarkAfter, 6, 104);
            Assert.InRange(RoomLoadTimes.Of(header).ReadyAfter, 8, 85);
        }
    }

    [Theory]
    [InlineData(7, 7, false, true, false, null)]
    [InlineData(7, MusicModes.Keep, false, true, false, null)]
    [InlineData(7, 12, false, true, true, 12)]
    [InlineData(6, MusicModes.Keep, true, true, true, 12)]
    [InlineData(MusicModes.Keep, 7, false, true, true, 7)]
    [InlineData(MusicModes.Keep, MusicModes.Keep, false, true, false, 12)]
    [InlineData(7, 7, false, false, true, MusicModes.Stop)]
    public void RoomMusic_FadesAndStartsLikeTheLoader(int playing, int header, bool fight, bool on, bool fades, int? song)
    {
        var music = new MusicState { Playing = playing, BeforeFight = 12, InFight = fight };
        Assert.Equal(new MusicChange(fades, song), music.ForRoom(header, on));
    }

    [Fact]
    public void RoomFadeIn_PlaysWhileItGetsLight()
    {
        GameSession session = ScriptNativeTests.LoadLocation(31);
        var light = new List<int> { session.Fade.Brightness };
        for (int frame = 1; frame <= 40; frame++)
        {
            session.Tick(Idle);
            light.Add(session.Fade.Brightness);
        }

        // Recorded: the first light on frame 10, then one step every two frames up to frame 38.
        Assert.Equal((0, 0, 1, 1, 2, 14, 15), (light[0], light[9], light[10], light[11], light[12], light[37], light[38]));
        Assert.Equal(0, session.Fade.Step);
    }

    [Fact]
    public void RoomFadeIn_GoesOnUnderAnOpenWindow()
    {
        GameSession session = ScriptNativeTests.LoadLocation(31);
        session.OpenConversation(partnerSlot: 1, KingDialog);
        Tick(session, 12);
        Assert.Equal(2, session.Fade.Brightness);
    }

    [Fact]
    public void TalkPortraits_OpenOverElevenFramesAndCloseOverTen()
    {
        GameSession session = ScriptNativeTests.LoadLocation(31);
        session.OpenConversation(partnerSlot: 1, KingDialog);
        ConversationUi talk = session.Conversation!;
        Tick(session, 13);
        Assert.Equal(0, talk.Portraits.HalfWidth);

        Assert.Equal([2, 5, 8, 11, 14, 17, 20, 23, 26, 29, 32], Widths(session, talk.Portraits, 11));
        Assert.Equal("I'm the King!", talk.Line);
        Assert.Equal(ConversationPhase.Greeting, talk.Phase);
        Tick(session, 60);
        Assert.Equal(ConversationPhase.Greeting, talk.Phase);
        Tick(session, 1);
        Assert.Equal(ConversationPhase.Menu, talk.Phase);

        session.Tick(Idle with { Cancel = true });
        Assert.Equal([31, 28, 25, 22, 19, 16, 13, 10, 7, 4, 0, 0], Widths(session, talk.Portraits, 12));
        Assert.False(talk.Portraits.WindowClosed);
        Tick(session, 1);
        Assert.True(talk.Portraits.WindowClosed);
        Tick(session, 1);
        Assert.NotNull(session.Conversation);
        Tick(session, 1);
        Assert.Null(session.Conversation);
    }

    [Fact]
    public void StatusPortrait_OpensAfterTheSheetAndStaysWholeWhileClosing()
    {
        GameSession session = ScriptNativeTests.LoadLocation(31);
        while (session.StatusView is null)
        {
            session.Tick(Idle with { OpenStatus = true });
        }

        PortraitWipe portrait = session.StatusView.Portrait;
        Tick(session, 62);
        Assert.Equal(0, portrait.HalfWidth);

        // A button pressed before the menu is there does nothing.
        session.Tick(Idle with { Cancel = true });
        Assert.Equal(2, portrait.HalfWidth);
        Assert.Equal(32, Widths(session, portrait, 10)[^1]);

        session.Tick(Idle with { Cancel = true });
        Assert.Equal([.. Enumerable.Repeat(32, 10), 0], Widths(session, portrait, 11));
        Tick(session, 3);
        Assert.NotNull(session.StatusView);
        Tick(session, 1);
        Assert.Null(session.StatusView);
    }

    private static List<int> Widths(GameSession session, PortraitWipe portrait, int frames)
    {
        var widths = new List<int>();
        for (int frame = 0; frame < frames; frame++)
        {
            session.Tick(Idle);
            widths.Add(portrait.HalfWidth);
        }

        return widths;
    }

    private static void Tick(GameSession session, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            session.Tick(Idle);
        }
    }

    private static RoomLoadTime TimeOf(int location) =>
        RoomLoadTimes.Of(GameAssets.Load().Locations.Entries[location].HeaderIndex!.Value);
}
