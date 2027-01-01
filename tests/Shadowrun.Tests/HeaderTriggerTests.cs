using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class HeaderTriggerTests
{
    [Fact]
    public void HeaderScriptTrigger_StandingInBox_StartsListedScript()
    {
        GameAssets assets = GameAssets.Load();
        LocationScript trigger = Assert.Single(assets.GetLocation(1).Scripts);
        Assert.Equal(622, trigger.Script);
        Assert.Equal(658, trigger.Box.LowX);
        Assert.Equal(408, trigger.Box.LowY);
        Assert.Equal(76, trigger.Box.LowZ);
        Assert.Equal(675, trigger.Box.HighX);
        Assert.Equal(434, trigger.Box.HighY);
        Assert.Equal(129, trigger.Box.HighZ);

        GameSession spawn = LoadLocation(1);
        Assert.Equal(650, spawn.World.CoarseX);
        Assert.Equal(421, spawn.World.CoarseY);
        Assert.Equal(87, spawn.World.CoarseZ);
        Assert.Null(spawn.Tick(Idle));
        Assert.Equal(1, spawn.State.LocationId);

        GameSession inside = LoadLocation(1);
        inside.World.PlaceAt(trigger.Box.LowX, 421, 87, inside.World.Facing);
        // The box is tested after the scripts, so the listed script first runs on the next frame.
        Assert.Null(inside.Tick(Idle));
        Assert.Equal(232, inside.Tick(Idle));
        Assert.Equal(232, inside.State.LocationId);
    }

    [Fact]
    public void HeaderScriptTrigger_InclusiveHighCorner_StartsListedScript()
    {
        GameAssets assets = GameAssets.Load();
        LocationScript trigger = Assert.Single(assets.GetLocation(1).Scripts);
        GameSession session = LoadLocation(1);
        session.World.PlaceAt(trigger.Box.HighX, trigger.Box.HighY, trigger.Box.HighZ, session.World.Facing);

        Assert.Null(session.Tick(Idle));
        Assert.Equal(232, session.Tick(Idle));
    }

    private static SessionInput Idle { get; } = new(WalkInput.None, PointerInput.None, false, false, 0);

    private static GameSession LoadLocation(int locationId)
    {
        GameAssets assets = GameAssets.Load();
        GameState state = GameState.CreateNewGame();
        state.EnsurePool(assets.NewGameObjectPool);
        state.LocationId = locationId;
        LocationEntry spawn = assets.Locations.Entries[locationId];
        LocationHeader header = assets.GetLocation(locationId);
        DrawingRecord drawing = assets.GetLocationDrawing(locationId);
        CameraBox? box = header.Camera is LocationCamera camera
            ? new CameraBox(camera.Min0, camera.Max0, camera.Min1, camera.Max1)
            : null;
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
            objects: placed,
            scripts: header.Scripts.Select(trigger => new RoomScript(
                new CollisionVolume(
                    trigger.Box.LowX,
                    trigger.Box.LowY,
                    trigger.Box.LowZ,
                    trigger.Box.HighX,
                    trigger.Box.HighY,
                    trigger.Box.HighZ),
                trigger.Script)).ToArray());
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
                    entry.Text)).ToArray(),
                dialog.Music,
                dialog.MirrorPortrait)).ToArray()),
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
