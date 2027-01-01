using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class WindowNativeTests
{
    private const int DataFileScript = 209;
    private const ushort DataFile = 0x157E;
    private const int KingDialog = 92;
    private const int PlainText = 0;
    private const int SpeechPalette = 0x400;

    [Fact]
    public void ButtonWait_NoticeWithACountOfOne_StaysUntilAButtonIsPressed()
    {
        GameSession session = ScriptNativeTests.LoadMorgue();
        session.StartScript(DataFileScript, [DataFile], 0);

        Idle(session, 100);

        Assert.Equal("DATA FILE OBTAINED.", session.Notice);
        Assert.True(session.WaitsForButton);

        session.Tick(Press());

        Assert.Null(session.Notice);
        Assert.False(session.WaitsForButton);
    }

    [Fact]
    public void Notice_OpenMenu_StopsTheCount()
    {
        GameSession session = ScriptNativeTests.LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);
        ShowNotice(session, task, frames: 2);
        session.CallNative(0x72, [18, 10], task);

        Idle(session, 50);

        Assert.Single(session.Notices);
    }

    [Fact]
    public void YesNo_Arguments_PlaceASixByFourWindow()
    {
        GameSession session = ScriptNativeTests.LoadMorgue();

        session.CallNative(0x72, [24, 9], session.StartScript(0, [], 0));

        Assert.Equal(new WindowCells(24, 9, 6, 4, WindowPalette.Menu), session.ChoiceMenu!.Window);
    }

    [Fact]
    public void SleepMenu_Window_IsTwelveByFiveAtTenTen()
    {
        GameSession session = ScriptNativeTests.LoadMorgue();

        session.CallNative(0x3C, [], session.StartScript(0, [], 0));

        Assert.Equal(new WindowCells(10, 10, 12, 5, WindowPalette.Menu), session.ChoiceMenu!.Window);
    }

    [Fact]
    public void ActionList_NoActions_ReturnsZeroWithoutAWindow()
    {
        GameSession session = ScriptNativeTests.LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);

        Assert.Equal(0, session.CallNative(0x13, [0], task));
        Assert.Null(session.ChoiceMenu);
        Assert.Null(task.PendingNative);
    }

    [Theory]
    [InlineData(5, 3, 3, 9, 2)]
    [InlineData(5, 5, 5, 5, 3)]
    public void Notice_FifthOne_ReplacesTheFewestFramesThenTheLowestSlot(
        int first, int second, int third, int fourth, int closed)
    {
        GameSession session = ScriptNativeTests.LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);
        foreach (int frames in new[] { first, second, third, fourth })
        {
            ShowNotice(session, task, frames);
        }

        NoticeWindow[] before = [.. session.Notices];
        ShowNotice(session, task, frames: 77);

        Assert.Equal(4, session.Notices.Count);
        Assert.DoesNotContain(before[closed], session.Notices);
        Assert.Equal(77, session.Notices[^1].Frames);
    }

    [Theory]
    [InlineData(SpeechPalette, true)]
    [InlineData(0, false)]
    public void Notice_SpeechWindow_PlaysVoiceSoundsForThirtyFrames(int palette, bool speaks)
    {
        int[] voices = [0x18, 0x1A, 0x1C];
        int heard = 0;
        for (int run = 0; run < 5; run++)
        {
            GameSession session = ScriptNativeTests.LoadLocation(31);
            session.TakeAudioCues();
            ScriptTask task = session.StartScript(0, [], 0);
            session.CallNative(0xC7, [2, 2, 12, 3, (ushort)palette, PlainText, 60], task);
            task.Ended = true;
            Idle(session, GameSession.SpeechFrames);
            heard += session.TakeAudioCues().Count(IsVoice);
            Idle(session, 60);
            Assert.DoesNotContain(session.TakeAudioCues(), IsVoice);
        }

        Assert.Equal(speaks, heard > 0);

        bool IsVoice(AudioCue cue) =>
            cue.Kind == AudioCueKind.Effect && voices.Contains(cue.Id) && cue.Voices == 3;
    }

    [Fact]
    public void Conversation_Open_ClosesEveryNotice()
    {
        GameSession session = ScriptNativeTests.LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);
        ShowNotice(session, task, frames: 60);

        session.CallNative(0x94, [0, KingDialog], task);
        session.WaitForPortraits();

        Assert.Empty(session.Notices);
    }

    [Fact]
    public void TextLayout_TextsPrintedInTurn_BreakBetweenThem()
    {
        Assert.Equal(["aa aa\baa"], TextLayout.Wrap(["aa aa", "aa"], 200));
        Assert.Equal(["aa aa", "aa"], TextLayout.Wrap(["aa aa", "aa"], 31));
        Assert.Equal(["aa", "aaaa"], TextLayout.Wrap("aa aaaa", 31));
    }

    [Theory]
    [InlineData("1", 8 + 6 + 6, 28)]
    [InlineData("100", 8 + 6 + 18, 32)]
    public void TextLayout_Join_LeavesACellAfterATextThatEndsInsideOne(string maximum, int end, int pen)
    {
        // The party sheet prints "/" and then the maximum. The pen was recorded 28 and 32 pixels on.
        string text = TextLayout.Join("/", maximum);

        Assert.Equal($"/\b{maximum}", text);
        Assert.Equal(end, TextLayout.Measure(text));
        Assert.Equal(pen, TextLayout.Measure(TextLayout.Join(text, "1")) - 6);
    }

    [Fact]
    public void TextLayout_TalkTexts_MeasureTheGapFromTheWindowsCells()
    {
        // Talk text starts at pixel 100, four pixels into a cell, so 12 pixels of text end on a cell.
        Assert.Equal(["aaaa"], TextLayout.Wrap(["aa", "aa"], 140, left: WindowLayout.TalkTextX));
        Assert.Equal(["aaa\baa"], TextLayout.Wrap(["aaa", "aa"], 140, left: WindowLayout.TalkTextX));
    }

    [Theory]
    [InlineData(2, 3, 30, 4, 1, 3)]
    [InlineData(4, 27, 23, 3, 4, 24)]
    [InlineData(14, 5, 19, 4, 12, 5)]
    [InlineData(0, 8, 7, 3, 1, 8)]
    [InlineData(0xFFFF, 0xFFFF, 12, 3, 1, 1)]
    public void Notice_PlaceOutsideTheLimits_MovesInside(
        int left, int top, int columns, int rows, int shownLeft, int shownTop)
    {
        GameSession session = ScriptNativeTests.LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);

        session.CallNative(0xC7, [(ushort)left, (ushort)top, (ushort)columns, (ushort)rows, 0, PlainText, 60], task);

        Assert.Equal(
            new WindowCells(shownLeft, shownTop, columns, rows, WindowPalette.Menu),
            Assert.Single(session.Notices).Window);
    }

    private static void ShowNotice(GameSession session, ScriptTask task, int frames) =>
        session.CallNative(0xC7, [2, 2, 12, 3, 0, PlainText, (ushort)frames], task);

    private static void Idle(GameSession session, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }
    }

    private static SessionInput Press() => new(WalkInput.None, PointerInput.None, true, false, 0);
}
