using Shadowrun.Core;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class WorldStopsTests
{
    private const int FirstTestScript = 936;
    private const int KingDialog = 92;

    // Wait 10 frames, then end.
    private static readonly byte[] Waits10Frames = [0x00, 10, 0x00, 1, 0x58, 0x9E, 0xBC, 0x56];
    private static readonly byte[] AsksYesOrNo = [0x00, 5, 0x00, 5, 0x58, 0x72, 0xBC, 0x56];

    [Fact]
    public void YesNo_OpenedByAScript_HoldsTheFrameAtThatScriptAndThenFinishesItOnce()
    {
        GameSession session = Load(Waits10Frames, AsksYesOrNo, Waits10Frames);
        ScriptTask older = session.StartScript(FirstTestScript, [], 0);
        session.StartScript(FirstTestScript + 1, [], 0);
        ScriptTask newer = session.StartScript(FirstTestScript + 2, [], 0);

        Idle(session, 50);
        Assert.Equal("yesno", session.ChoiceMenu?.Kind);
        Assert.Equal(10, newer.WaitFrames);
        Assert.False(older.Waiting);

        session.Tick(Input() with { Confirm = true });
        Assert.Null(session.ChoiceMenu);
        Assert.Equal(10, newer.WaitFrames);
        Assert.Equal(10, older.WaitFrames);

        Idle(session, 1);
        Assert.Equal(9, newer.WaitFrames);
        Assert.Equal(9, older.WaitFrames);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TalkOrStatus_Open_ObjectsAndScriptsStandStill(bool talk)
    {
        GameSession session = Load(Waits10Frames);
        ScriptTask waiting = session.StartScript(FirstTestScript, [], 0);
        session.Tick(Input() with { Walk = new WalkInput(false, true, false, false) });
        PlacedObject jake = session.World.Objects[0];
        int action = jake.Action;
        if (talk)
        {
            session.OpenConversation(partnerSlot: 1, KingDialog);
            session.WaitForPortraits();
        }
        else
        {
            session.Tick(Input() with { OpenStatus = true });
            session.WaitForPortraits();
        }

        int frames = waiting.WaitFrames;
        (int, int, int) place = (jake.FineX, jake.FineY, jake.FineZ);
        Idle(session, 100);

        Assert.Equal(frames, waiting.WaitFrames);
        Assert.Equal(place, (jake.FineX, jake.FineY, jake.FineZ));
        if (talk)
        {
            Assert.Equal(action, jake.Action);
        }
    }

    [Fact]
    public void EndTalk_DuringTheGreeting_IsReadAfterTheFirstChoice()
    {
        GameSession session = Load(Waits10Frames);
        ScriptTask task = session.StartScript(FirstTestScript, [], 0);
        session.OpenConversation(partnerSlot: 1, KingDialog);
        session.WaitForPortraits();
        string greeting = session.Conversation!.Line;
        session.CallNative(0x7F, [], task);

        Idle(session, 60);
        Assert.Equal(ConversationPhase.Greeting, session.Conversation?.Phase);
        Idle(session, 1);
        Assert.Equal(ConversationPhase.Menu, session.Conversation?.Phase);

        session.Tick(Input() with { MenuDelta = 1 });
        Assert.Equal(greeting, session.Conversation!.Line);
        session.Tick(Input() with { Confirm = true });
        session.WaitForPortraits();
        Assert.Null(session.Conversation);
    }

    [Fact]
    public void AskAbout_NoKeywords_ReturnsToTheMenuOnExit()
    {
        GameSession session = Load();
        foreach (ushort keyword in session.State.Keywords.Known.Select(id => (ushort)id).ToArray())
        {
            session.CallNative(0x8F, [keyword], session.StartScript(0, [], 0));
        }

        session.OpenConversation(partnerSlot: 1, KingDialog);
        session.WaitForPortraits();
        foreach (ushort keyword in session.State.Keywords.Known.Select(id => (ushort)id).ToArray())
        {
            session.CallNative(0x8F, [keyword], session.StartScript(0, [], 0));
        }

        Idle(session, 61);
        session.Tick(Input() with { MenuDelta = 2 });
        session.Tick(Input() with { Confirm = true });

        Assert.Equal(ConversationPhase.Menu, session.Conversation?.Phase);
        Assert.Equal(0, session.Conversation!.Selection);
    }

    private static GameSession Load(params byte[][] scripts) =>
        ScriptNativeTests.LoadLocation(
            185,
            extraScripts: [.. scripts.Select((code, i) => new ScriptProgram(FirstTestScript + i, 0, 8, 0, 0, code))]);

    private static void Idle(GameSession session, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            session.Tick(Input());
        }
    }

    private static SessionInput Input() => new(WalkInput.None, PointerInput.None, false, false, 0);
}
