using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class MenuLoopTests
{
    private const ushort HeldDown = 0x0400;
    private const ushort HeldUp = 0x0800;
    private const int L = -1;
    private const int R = 1;

    [Theory]
    [InlineData(2, 1, 2)]
    [InlineData(0, -1, 0)]
    public void Cursor_AtEitherEnd_DoesNotWrap(int start, int move, int expected)
    {
        var loop = new MenuLoop();

        Assert.Equal(MenuStep.None, loop.Step(Idle() with { MenuDelta = move }, start, rows: 3, pageRows: 3));

        Assert.Equal(expected, loop.Selection);
    }

    [Theory]
    [InlineData(HeldDown, 50, 1)]
    [InlineData(HeldUp, 50, -1)]
    public void HeldDirection_MovesOnThePressThenFromFrame20EveryFrame(ushort held, int start, int step)
    {
        var loop = new MenuLoop();
        int selection = start;
        for (int frame = 1; frame <= 22; frame++)
        {
            loop.Step(Idle() with { MenuDelta = frame == 1 ? step : 0, HeldPad = held }, selection, rows: 100, pageRows: 6);
            selection = loop.Selection;
            int moves = frame < 20 ? 1 : frame - 18;
            Assert.Equal(start + step * moves, selection);
        }
    }

    [Fact]
    public void HeldDirection_LetGo_CountsFromTheStart()
    {
        var loop = new MenuLoop();
        for (int frame = 0; frame < 19; frame++)
        {
            loop.Step(Idle() with { HeldPad = HeldDown }, 0, rows: 9, pageRows: 6);
        }

        loop.Step(Idle(), 0, rows: 9, pageRows: 6);
        loop.Step(Idle() with { HeldPad = HeldDown }, 0, rows: 9, pageRows: 6);

        Assert.Equal(0, loop.Selection);
    }

    [Theory]
    [InlineData(2, R, 6)]
    [InlineData(8, R, 12)]
    [InlineData(12, R, 12)]
    [InlineData(8, L, 0)]
    [InlineData(3, L, 3)]
    public void PageButtons_ItemList_GoToTheFirstRowOfAPageOf6(int start, int button, int expected)
    {
        var loop = new MenuLoop();

        Assert.Equal(MenuStep.None, loop.Step(Idle() with { PageDelta = button }, start, rows: 13, pageRows: 6));

        Assert.Equal(expected, loop.Selection);
    }

    [Theory]
    [InlineData(L, ActionId.Examine)]
    [InlineData(R, ActionId.Pickup)]
    public void ActionList_LAndR_ChooseExamineAndTheFirstHandling(int button, ActionId expected)
    {
        IReadOnlyList<ActionChoice> choices = ActionMenu.Build(
            (ushort)(ActionId.Examine | ActionId.Pickup | ActionId.Use | ActionId.Open),
            []);
        var loop = new MenuLoop();

        MenuStep step = loop.Step(
            Idle() with { PageDelta = button }, 0, choices.Count, MenuLoop.ActionPageRows, choices.Select(ActionMenu.Shortcut).ToArray());

        Assert.Equal(MenuStep.Confirm, step);
        Assert.Equal(expected, choices[loop.Selection].Action);
    }

    [Fact]
    public void ActionList_ShortcutWithNoSuchRow_DoesNothing()
    {
        IReadOnlyList<ActionChoice> choices = ActionMenu.Build((ushort)ActionId.Talk, []);
        var loop = new MenuLoop();

        MenuStep step = loop.Step(
            Idle() with { PageDelta = R }, 1, choices.Count, MenuLoop.ActionPageRows, choices.Select(ActionMenu.Shortcut).ToArray());

        Assert.Equal(MenuStep.None, step);
        Assert.Equal(1, loop.Selection);
    }

    [Fact]
    public void Confirm_PlaysEffect4CAtLevel40OnVoices3_MovingAndCancelAreSilent()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        session.Tick(Idle() with { OpenStatus = true });
        session.WaitForPortraits();
        session.TakeAudioCues();

        session.Tick(Idle() with { MenuDelta = 5 });
        Assert.DoesNotContain(session.TakeAudioCues(), cue => cue.Kind == AudioCueKind.Effect);

        session.Tick(Idle() with { Confirm = true });
        AudioCue cue = Assert.Single(session.TakeAudioCues(), cue => cue.Kind == AudioCueKind.Effect);
        (int left, int right) = SoundPan.Volumes(0x40, SoundPan.CenterPan);
        Assert.Equal(new AudioCue(AudioCueKind.Effect, 0x4C, SoundPan.Pack(left, right), 3), cue);

        session.Tick(Idle() with { Cancel = true });
        session.WaitForPortraits();
        Assert.Null(session.StatusView);
        Assert.DoesNotContain(session.TakeAudioCues(), cue => cue.Kind == AudioCueKind.Effect);
    }

    [Fact]
    public void HeldDirection_StatusMenu_RepeatsOnTheSession()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        session.Tick(Idle() with { OpenStatus = true, HeldPad = HeldDown });
        session.WaitForPortraits();
        for (int frame = 1; frame < 20; frame++)
        {
            session.Tick(Idle() with { HeldPad = HeldDown });
        }

        Assert.Equal(0, session.StatusView!.Selection);

        session.Tick(Idle() with { HeldPad = HeldDown });
        session.Tick(Idle() with { HeldPad = HeldDown });

        Assert.Equal(2, session.StatusView.Selection);
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);
}
