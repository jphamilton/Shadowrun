using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.Spells;
using Shadowrun.Core.Status;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class KarmaSpendTests
{
    [Fact]
    public void Bed_UseKarma_OpensSpendScreens()
    {
        GameSession session = OpenBedKarma();

        KarmaUi karma = Assert.IsType<KarmaUi>(session.KarmaView);
        Assert.Null(session.ChoiceMenu);
        Assert.Equal(new[] { "Exit", "Attribute", "Skills", "Magic" }, karma.CategoryChoices);
        Assert.Equal(0, karma.ShownKarma);

        session.Tick(Menu(1));
        session.Tick(Confirm());
        Assert.Equal(KarmaPage.Attribute, session.KarmaView!.Page);
        Assert.Equal(new[] { "Exit", "Body \b3", "Strength\b \b3", "Charisma\b \b3" }, session.KarmaView.ListChoices);

        session.Tick(Cancel());
        Assert.Equal(KarmaPage.Category, session.KarmaView!.Page);

        session.Tick(Menu(2));
        session.Tick(Confirm());
        Assert.Equal(new[] { "Exit", "Firearm\b \b1", "Computer\b \b1" }, session.KarmaView!.ListChoices);

        session.Tick(Cancel());
        session.Tick(Menu(3));
        session.Tick(Confirm());
        Assert.Equal(new[] { "Exit" }, session.KarmaView!.ListChoices);

        session.Tick(Cancel());
        session.Tick(Confirm());
        Assert.Null(session.KarmaView);
        Assert.Equal("sleep", session.ChoiceMenu?.Kind);
    }

    [Fact]
    public void Bed_UseKarma_RaisesBodyAndSpendsCost()
    {
        GameSession session = OpenBedKarma();
        session.State.Inventory.AddKarma(24);
        byte health = ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord);

        session.Tick(Menu(1));
        session.Tick(Confirm());
        session.Tick(Menu(1));
        session.Tick(Confirm());

        Assert.Equal(4, session.State.Jake.Body);
        Assert.Equal(40, session.State.Jake.MaxHealth);
        Assert.Equal(health + 10, ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord));
        Assert.Equal(0, session.State.Inventory.Karma);
        Assert.Equal(new[] { "Exit", "Body \b4", "Strength\b \b3", "Charisma\b \b3" }, session.KarmaView!.ListChoices);
    }

    [Fact]
    public void Bed_UseKarma_ShortTotalPrintsNotice()
    {
        GameSession session = OpenBedKarma();
        session.Tick(Menu(1));
        session.Tick(Confirm());
        session.Tick(Menu(1));
        session.Tick(Confirm());

        Assert.Equal("Not enough Karma", session.KarmaView!.Notice);
        Assert.True(session.WaitsForButton);
        Assert.Equal(3, session.State.Jake.Body);
        session.Tick(Confirm());
        Assert.Null(session.KarmaView!.Notice);
        Assert.Equal(KarmaPage.Attribute, session.KarmaView.Page);
        Assert.Equal(1, session.KarmaView.ListSelection);
        Assert.False(session.WaitsForButton);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KarmaScreens_Leaving_FillsHealthAndMagicPoints(bool cancel)
    {
        GameSession session = OpenBedKarma();
        session.State.Jake.Magic = 2;
        session.State.Inventory.SetMagicPoints(0, 1);
        ObjectPool.SetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord, 1);

        session.Tick(cancel ? Cancel() : Confirm());

        Assert.Null(session.KarmaView);
        Assert.Equal(30, ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord));
        Assert.Equal(20, session.State.Inventory.MagicPoints[0]);
    }

    [Fact]
    public void KarmaMenus_Cursor_StopsAtBothEnds()
    {
        GameSession session = OpenBedKarma();
        session.Tick(Menu(-1));
        Assert.Equal(0, session.KarmaView!.CategorySelection);

        for (int press = 0; press < 5; press++)
        {
            session.Tick(Menu(1));
        }

        Assert.Equal(3, session.KarmaView.CategorySelection);
        session.Tick(Cancel());
        session.Tick(Menu(2));
        session.Tick(Confirm());
        session.Tick(Menu(1));
        session.Tick(Confirm());
        session.Tick(Menu(-1));
        Assert.Equal(0, session.KarmaView!.ListSelection);
    }

    [Fact]
    public void KarmaList_RaiseToCap_DropsRowAndReturnsCursorToExit()
    {
        GameSession session = OpenBedKarma();
        session.State.Jake.Strength = 4;
        session.State.Inventory.AddKarma((4 + 5) * 8);
        session.Tick(Menu(1));
        session.Tick(Confirm());
        session.Tick(Menu(2));
        session.Tick(Confirm());
        Assert.Equal(2, session.KarmaView!.ListSelection);

        session.Tick(Confirm());

        Assert.Equal(6, session.State.Jake.Strength);
        Assert.Equal(0, session.State.Inventory.Karma);
        Assert.Equal(new[] { "Exit", "Body \b3", "Charisma\b \b3" }, session.KarmaView.ListChoices);
        Assert.Equal(0, session.KarmaView.ListSelection);
    }

    [Fact]
    public void KarmaList_SpellNames_HaveNoPadding()
    {
        GameSession session = OpenBedKarma();
        session.State.Jake.SetSpellLevel(SpellId.Heal, 1);
        session.State.Jake.SetSpellLevel(SpellId.Armor, 6);
        session.Tick(Menu(3));
        session.Tick(Confirm());

        Assert.Equal(new[] { "Exit", "Heal\b \b1" }, session.KarmaView!.ListChoices);
    }

    private static GameSession OpenBedKarma()
    {
        GameSession session = LoadLocation(120);
        PlacedObject bed = session.World.Objects.Single(obj => obj.Actor == 927);
        StandNear(session, bed);
        OpenActionMenu(session, bed);
        // The script goes on in the frame that closes the list, so the room can change at once.
        int? bedroom = ChooseAction(session, ActionId.Use);
        session = LoadLocation(bedroom!.Value, session.State);
        TickUntilSleep(session);
        session.Tick(Menu(2));
        session.Tick(Confirm());
        Assert.NotNull(session.KarmaView);
        return session;
    }

    private static void TickUntilSleep(GameSession session)
    {
        for (int frame = 0; frame < 400; frame++)
        {
            if (session.ChoiceMenu?.Kind == "sleep")
            {
                return;
            }

            session.Tick(Idle());
        }

        throw new InvalidOperationException("Sleep menu did not open.");
    }

    private static void StandNear(GameSession session, PlacedObject target)
    {
        session.World.StandNear(target);
        for (int frame = 0; frame < 80; frame++)
        {
            session.Tick(Idle());
        }
    }

    private static void OpenActionMenu(GameSession session, PlacedObject target)
    {
        (int pixelX, int pixelY) = FindHitPixel(session.World, target.Actor);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, pixelX, pixelY, true), false, false, 0));
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, pixelX, pixelY, false, true), false, false, 0));
        Assert.NotNull(session.Menu);
        Assert.Equal(target.Actor, session.Menu.Target.Actor);
    }

    private static int? ChooseAction(GameSession session, ActionId action)
    {
        ActionMenuUi menu = session.Menu ?? throw new InvalidOperationException("Action menu is closed.");
        int index = menu.Choices.ToList().FindIndex(choice => choice.Action == action);
        Assert.True(index >= 0);
        int delta = index - menu.Selection;
        if (delta != 0)
        {
            session.Tick(Menu(delta > 0 ? 1 : -1));
            return ChooseAction(session, action);
        }

        return session.Tick(Confirm());
    }

    private static (int X, int Y) FindHitPixel(Overworld overworld, int actor)
    {
        for (int y = ActionPointer.MinPixelY; y <= ActionPointer.MaxPixelY; y++)
        {
            for (int x = ActionPointer.MinPixelX; x <= ActionPointer.MaxPixelX; x++)
            {
                PlacedObject? hit = PointerHit.Find(
                    overworld.ObjectOrder.BackToFront,
                    x,
                    y,
                    overworld.Camera.X,
                    overworld.Camera.Y);
                if (hit?.Actor == actor)
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException($"No pointer pixel hits actor {actor}.");
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);

    private static SessionInput Confirm() => new(WalkInput.None, PointerInput.None, true, false, 0);

    private static SessionInput Cancel() => new(WalkInput.None, PointerInput.None, false, true, 0);

    private static SessionInput Menu(int delta) => new(WalkInput.None, PointerInput.None, false, false, delta);

    private static GameSession LoadLocation(int locationId, GameState? state = null)
    {
        GameAssets assets = GameAssets.Load();
        LocationEntry spawn = assets.Locations.Entries[locationId];
        LocationHeader header = assets.GetLocation(locationId);
        DrawingRecord drawing = assets.GetLocationDrawing(locationId);
        CameraBox? box = header.Camera is LocationCamera camera
            ? new CameraBox(camera.Min0, camera.Max0, camera.Min1, camera.Max1)
            : null;
        state ??= GameState.CreateNewGame();
        state.EnsurePool(assets.NewGameObjectPool);
        state.LocationId = locationId;
        ActorDefinition[] actors = assets.Actors.Select(actor => new ActorDefinition(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script)).ToArray();
        KindDefinition[] kinds = assets.Kinds.Select(kind => new KindDefinition(
            kind.Index,
            kind.Name,
            kind.Flags,
            new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight))).ToArray();
        List<PlacedObject> placed =
        [
            .. ObjectPlacement.Place(
                header.Actors.Select(actor => new HeaderActor(actor.X, actor.Y, actor.Flags, actor.Actor)).ToArray(),
                actors,
                kinds,
                state.ObjectPool,
                state.Flags.Progress,
                spawn.X,
                spawn.Y,
                spawn.Z)
        ];
        ObjectPlacement.PlaceHired(placed, state.Party, actors, kinds, spawn.X, spawn.Y, spawn.Z, spawn.Facing);
        var world = new Overworld(
            locationId,
            spawn.Facing,
            spawn.X,
            spawn.Y,
            spawn.Z,
            WalkCollisionTests.Build(assets, locationId, drawing),
            box,
            objects: placed);
        return new GameSession(
            state,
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
            actors,
            kinds,
            assets.Locations.Entries.Select(entry => entry.HeaderIndex ?? 0xFFFF).ToArray(),
            state.ObjectPool,
            actionBoxes: assets.KindActions.Select(kind =>
                (IReadOnlyList<HitBox>)kind.Actions.Select(action =>
                    new HitBox(action.BoxX0, action.BoxX1, action.BoxY0, action.BoxY1, action.Height)).ToArray()).ToArray(),
            waveTable: assets.WaveTable,
            actionTimings: assets.ActionTimings, pictures: assets.PictureOf);
    }
}
