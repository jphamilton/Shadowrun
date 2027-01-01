using Shadowrun.Assets;
using Shadowrun.Assets.Catalog;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Keywords;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class DialogueTests
{
    [Fact]
    public void Scripts_Assets_HaveNineHundredThirtySixPrograms()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(936, assets.Scripts.Count);
        Assert.Equal(1, assets.GetScript(822).ScratchBytes);
        Assert.Equal(2, assets.GetScript(822).ArgumentBytes);
        Assert.Equal(AssetPaths.ScriptsRelativePath, assets.Manifest.Files.Scripts);
    }

    [Fact]
    public void Conversation_Dialog78_PlaysGreetingTalkAndDefault()
    {
        GameSession session = LoadMorgue();
        session.OpenConversation(partnerSlot: 1, dialogIndex: 78);
        session.WaitForPortraits();

        Assert.Equal(
            "Well that's one more file out of the way. You wouldn't believe the number of guys fragged today!",
            session.Conversation?.Line);

        TickGreeting(session);
        session.Tick(Menu(delta: 1));
        Confirm(session);

        Assert.Equal("Hey Larry, where's the little urn to ship number 8 in?", session.Conversation?.Line);

        session.State.Keywords.Learn(KeywordId.Dog);
        session.Tick(Menu(delta: 1));
        session.Tick(Menu(delta: 1));
        Confirm(session);
        Confirm(session);

        Assert.Equal(
            "I can't talk to you and move my pen at the same time. Ask the other guy.",
            session.Conversation?.Line);
    }

    [Fact]
    public void Keywords_Talk_LearnsSortedIdsFromTheEntry()
    {
        GameSession session = LoadMorgue();
        session.OpenConversation(partnerSlot: 1, dialogIndex: 2);
        session.WaitForPortraits();
        TickGreeting(session);
        session.Tick(Menu(delta: 1));
        Confirm(session);

        Assert.Equal([KeywordId.Dog], session.State.Keywords.Known);
        Assert.True(session.State.Keywords.Knows(KeywordId.Dog));
    }

    [Fact]
    public void Keywords_EntryWithTwo_LearnsBothAndTheAskListStaysSorted()
    {
        GameSession session = LoadMorgue();
        session.State.Keywords.Learn(KeywordId.Tickets);
        session.OpenConversation(partnerSlot: 1, dialogIndex: 9);
        session.WaitForPortraits();
        TickGreeting(session);
        AskFirstKeyword(session);

        Assert.StartsWith("Tickets to the |Maria Mercurial concert.", session.Conversation?.Line);
        Assert.Equal([19, 31, 61], session.State.Keywords.Known.Select(id => (int)id));

        session.Tick(Menu(delta: 1));
        session.Tick(Menu(delta: 1));
        Confirm(session);
        Assert.Equal(["Grinder", "Maria", "Tickets"], session.Conversation?.Choices);
    }

    [Fact]
    public void Conversation_MissingKeyword_PlaysDefaultAndLearnsItsKeyword()
    {
        GameSession session = LoadMorgue();
        session.State.Keywords.Learn(KeywordId.Akimi);
        session.OpenConversation(partnerSlot: 1, dialogIndex: 91);
        session.WaitForPortraits();
        TickGreeting(session);
        Assert.DoesNotContain(KeywordId.King, session.State.Keywords.Known);
        AskFirstKeyword(session);

        Assert.Equal(
            "I don't think the |King would like it if he saw me talking to you.",
            session.Conversation?.Line);
        Assert.Equal([0, 6, 26], session.State.Keywords.Known.Select(id => (int)id));
    }

    [Theory]
    [InlineData(75)]
    [InlineData(76)]
    public void Conversation_NoEntries_LeavesTheTextEmptyAndGoesOn(int dialog)
    {
        GameSession session = LoadMorgue();
        session.OpenConversation(partnerSlot: 1, dialog);
        session.WaitForPortraits();
        Assert.Equal(string.Empty, session.Conversation?.Line);

        TickGreeting(session);
        session.Tick(Menu(delta: 1));
        Confirm(session);

        Assert.Equal(string.Empty, session.Conversation?.Line);
        Assert.Equal(ConversationPhase.Menu, session.Conversation?.Phase);
    }

    private static void AskFirstKeyword(GameSession session)
    {
        session.Tick(Menu(delta: 1));
        session.Tick(Menu(delta: 1));
        Confirm(session);
        Assert.Equal(ConversationPhase.Ask, session.Conversation?.Phase);
        Confirm(session);
    }

    [Fact]
    public void MysteryWord_Dialog0Talk_IsScript720()
    {
        GameAssets assets = GameAssets.Load();
        ConversationDialogEntryAsset talk = assets.GetDialog(0).Entries.Single(entry => entry.Key == (byte)ConversationKey.Talk);

        Assert.Equal((ushort)720, talk.ScriptId);
    }

    [Fact]
    public void ActionMenu_TalkWait_ListsExitThenTalk()
    {
        GameAssets assets = GameAssets.Load();
        IReadOnlyList<ActionChoice> choices = ActionMenu.Build(0x0002, assets.Lines);

        Assert.Equal(["Exit", "Talk"], choices.Select(choice => choice.Label));
    }

    [Fact]
    public void Conversation_AskAbout_EmptyListStaysOnTheMenu()
    {
        GameSession session = LoadMorgue();
        session.OpenConversation(partnerSlot: 1, dialogIndex: 78);
        session.WaitForPortraits();
        TickGreeting(session);
        session.Tick(Menu(delta: 1));
        session.Tick(Menu(delta: 1));
        Confirm(session);

        Assert.Equal(ConversationPhase.Menu, session.Conversation?.Phase);
        Assert.Equal(["Exit", "Talk", "Ask about.."], session.Conversation?.Choices);
    }

    [Fact]
    public void Notice_MorgueOpening_UsesTextNumberNotKeywordLine()
    {
        GameSession session = LoadMorgue();
        string? seen = null;
        for (int frame = 0; frame < 120; frame++)
        {
            session.Tick(Idle());
            if (session.Notice is string notice)
            {
                seen = notice;
                break;
            }
        }

        Assert.NotNull(seen);
        Assert.NotEqual("Calls", seen);
        Assert.Contains(seen, GameAssets.Load().TextNumbers);
    }

    [Fact]
    public void Wait_MaskZero_LetsTheMorgueOpeningFinish()
    {
        GameSession session = LoadMorgue();
        string? seen = null;
        for (int frame = 0; frame < 2200; frame++)
        {
            session.Tick(Idle());
            seen ??= session.Notice;
        }

        Assert.NotNull(seen);
        Assert.Null(session.Notice);
        Assert.Equal((ushort)ActionId.Open, session.ActorWaitMask(688));
    }

    [Fact]
    public void ActionMenu_PointerActivate_OpensOnAWaitingMorgueObject()
    {
        GameSession session = LoadMorgue();
        PlacedObject target = session.World.Objects.Single(obj => obj.Actor == 688);
        WalkIntoReach(session, target);

        (int pixelX, int pixelY) = FindHitPixel(session.World, target.Actor);
        session.Tick(new SessionInput(
            WalkInput.None,
            new PointerInput(true, pixelX, pixelY, true),
            false,
            false,
            0));
        session.Tick(new SessionInput(
            WalkInput.None,
            new PointerInput(false, pixelX, pixelY, false, true),
            false,
            false,
            0));

        Assert.NotNull(session.Menu);
        Assert.Equal("Exit", session.Menu.Choices[0].Label);
    }

    [Fact]
    public void MorgueTalk_Actor290_WaitsForTalkWhenRecordBit0IsSet()
    {
        GameSession session = LoadMorgue();
        PlacedObject mortician = session.World.Objects.Single(obj => obj.Actor == 290);
        Assert.NotNull(mortician.Record);
        session.State.Jake.AlternatePortrait = true;
        session.OrRecordFlags(mortician.Record.Value, 1);

        for (int frame = 0; frame < 240; frame++)
        {
            session.Tick(Idle());
            if (session.ActorWaitsForTalk(290))
            {
                break;
            }
        }

        Assert.True(session.ActorWaitsForTalk(290));
        session.OpenConversation(mortician.Slot, 78);
        session.WaitForPortraits();
        Assert.Contains("one more file", session.Conversation?.Line);
    }

    [Fact]
    public void Wait_TalkPushOrder_KeepsMask0002()
    {
        GameSession session = LoadMorgue();
        PlacedObject mortician = session.World.Objects.Single(obj => obj.Actor == 290);
        Assert.NotNull(mortician.Record);
        session.State.Jake.AlternatePortrait = true;
        session.OrRecordFlags(mortician.Record.Value, 1);

        for (int frame = 0; frame < 240; frame++)
        {
            session.Tick(Idle());
            if (session.ActorWaitMask(290) == GameSession.TalkEvent)
            {
                break;
            }
        }

        Assert.Equal(GameSession.TalkEvent, session.ActorWaitMask(290));
        for (int frame = 0; frame < 30; frame++)
        {
            session.Tick(Idle());
        }

        Assert.Equal(GameSession.TalkEvent, session.ActorWaitMask(290));
    }

    [Fact]
    public void ActionMenu_FridgeDoor_ListsExitThenOpenWithoutTalk()
    {
        GameSession session = LoadMorgue();
        PlacedObject fridge = session.World.Objects.Single(obj => obj.Actor == 688);
        WalkIntoReach(session, fridge);
        OpenActionMenu(session, fridge);

        Assert.Equal(["Exit", "Open"], session.Menu?.Choices.Select(choice => choice.Label));
        Assert.DoesNotContain(session.Menu?.Choices ?? [], choice => choice.Action == ActionId.Talk);
        Assert.Equal((ushort)ActionId.Open, session.ActorWaitMask(688));
    }

    [Fact]
    public void Examine_MorgueScalpel_PrintsItemNotice()
    {
        GameSession session = LoadMorgue();
        PlacedObject scalpel = session.World.Objects.Single(obj => obj.Actor == 188);
        WalkIntoReach(session, scalpel);
        OpenActionMenu(session, scalpel);

        Assert.Contains(session.Menu?.Choices ?? [], choice => choice.Action == ActionId.Examine);
        ChooseAction(session, ActionId.Examine);

        string? seen = null;
        for (int frame = 0; frame < 30; frame++)
        {
            session.Tick(Idle());
            if (session.Notice is string notice)
            {
                seen = notice;
                break;
            }
        }

        Assert.Equal("It's a very sharp instrument.", seen);
    }

    private static void TickGreeting(GameSession session)
    {
        for (int frame = 0; frame < GameSession.GreetingFrames; frame++)
        {
            session.Tick(Idle());
        }
    }

    private static readonly WalkInput[] WalkPads =
    [
        new(true, false, false, false),
        new(false, true, false, false),
        new(false, false, true, false),
        new(false, false, false, true),
        new(true, false, true, false),
        new(true, false, false, true),
        new(false, true, true, false),
        new(false, true, false, true)
    ];

    private static void WalkIntoReach(GameSession session, PlacedObject target)
    {
        foreach (WalkInput pad in FindWalkPath(session.World, target))
        {
            session.Tick(new SessionInput(pad, PointerInput.None, false, false, 0));
        }

        session.Tick(Idle());
        if (!ActionMenu.InReach(
            session.World.FineX,
            session.World.FineY,
            session.World.FineZ,
            target.FineX,
            target.FineY,
            target.FineZ))
        {
            throw new InvalidOperationException($"Jake did not reach actor {target.Actor}.");
        }
    }

    private static List<WalkInput> FindWalkPath(Overworld start, PlacedObject target)
    {
        if (ActionMenu.InReach(start.FineX, start.FineY, start.FineZ, target.FineX, target.FineY, target.FineZ))
        {
            return [];
        }

        IReadOnlyList<SolidObject> solids = SolidObject.Snapshot(start.Objects);
        var queue = new Queue<(int FineX, int FineY, int FineZ)>();
        var previous = new Dictionary<(int FineX, int FineY), (int FineX, int FineY, WalkInput Pad)>();
        var origin = (start.FineX, start.FineY);
        queue.Enqueue((start.FineX, start.FineY, start.FineZ));
        previous[origin] = (start.FineX, start.FineY, WalkInput.None);

        while (queue.Count > 0)
        {
            (int fineX, int fineY, int fineZ) = queue.Dequeue();
            foreach (WalkInput pad in WalkPads)
            {
                WalkStep step = WalkTable.FromPad(pad);
                (int nextX, int nextY, int nextZ) = WalkPreview.Step(start, solids, fineX, fineY, fineZ, step);
                var key = (nextX, nextY);
                if (!previous.TryAdd(key, (fineX, fineY, pad)))
                {
                    continue;
                }

                if (ActionMenu.InReach(nextX, nextY, nextZ, target.FineX, target.FineY, target.FineZ))
                {
                    return Reconstruct(previous, origin, key);
                }

                queue.Enqueue((nextX, nextY, nextZ));
            }
        }

        throw new InvalidOperationException($"No walk path reaches actor {target.Actor}.");
    }

    private static List<WalkInput> Reconstruct(
        Dictionary<(int FineX, int FineY), (int FineX, int FineY, WalkInput Pad)> previous,
        (int FineX, int FineY) origin,
        (int FineX, int FineY) goal)
    {
        var path = new List<WalkInput>();
        (int FineX, int FineY) cursor = goal;
        while (cursor != origin)
        {
            (int prevX, int prevY, WalkInput pad) = previous[cursor];
            path.Add(pad);
            cursor = (prevX, prevY);
        }

        path.Reverse();
        return path;
    }

    private static void OpenActionMenu(GameSession session, PlacedObject target)
    {
        (int pixelX, int pixelY) = FindHitPixel(session.World, target.Actor);
        session.Tick(new SessionInput(
            WalkInput.None,
            new PointerInput(true, pixelX, pixelY, true),
            false,
            false,
            0));
        session.Tick(new SessionInput(
            WalkInput.None,
            new PointerInput(false, pixelX, pixelY, false, true),
            false,
            false,
            0));
        Assert.NotNull(session.Menu);
        Assert.Equal(target.Actor, session.Menu.Target.Actor);
    }

    private static void ChooseAction(GameSession session, ActionId action)
    {
        ActionMenuUi menu = session.Menu ?? throw new InvalidOperationException("Action menu is closed.");
        int index = menu.Choices.ToList().FindIndex(choice => choice.Action == action);
        Assert.True(index >= 0);
        int delta = index - menu.Selection;
        if (delta != 0)
        {
            session.Tick(Menu(delta: delta > 0 ? 1 : -1));
            ChooseAction(session, action);
            return;
        }

        Confirm(session);
    }

    private static void Confirm(GameSession session) => session.Tick(Menu(confirm: true));

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);

    private static SessionInput Menu(bool confirm = false, int delta = 0) =>
        new(WalkInput.None, PointerInput.None, confirm, false, delta);

    private static GameSession LoadMorgue()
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
            GameState.CreateNewGame(),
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
                    entry.Text)).ToArray())).ToArray()),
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
            waveTable: assets.WaveTable,
            actionTimings: assets.ActionTimings, pictures: assets.PictureOf);
    }

    private static (int X, int Y) FindHitPixel(Overworld overworld, int actor)
    {
        for (int y = ActionPointer.MinPixelY; y <= ActionPointer.MaxPixelY; y++)
        {
            for (int x = ActionPointer.MinPixelX; x <= ActionPointer.MaxPixelX; x++)
            {
                if (PointerHit.Holds(
                    overworld.Objects.Single(obj => obj.Actor == actor),
                    x,
                    y,
                    overworld.Camera.X,
                    overworld.Camera.Y))
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException($"No pointer pixel hits actor {actor}.");
    }
}
