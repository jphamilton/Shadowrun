using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class PlayerDeathTests
{
    [Fact]
    public void JakeHealthZero_LoadsDeathLocation346()
    {
        GameSession session = LoadLocation(374);
        session.State.BackgroundMusic = BackgroundMusic.Off;
        ObjectPool.SetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord, 0);

        int? destination = null;
        for (int frame = 0; frame < 40; frame++)
        {
            destination = session.Tick(Idle());
            if (destination is not null)
            {
                break;
            }
        }

        Assert.Equal(GameSession.PlayerDeathLocation, destination);
        Assert.Equal(0, ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord));
        Assert.Equal(0x03, session.State.BackgroundMusic);
    }

    [Fact]
    public void JakeHealthZero_ScriptWordFive_KeepsTheLocationRunning()
    {
        GameSession session = LoadLocation(374);
        session.State.Flags.SetScriptWord(GameSession.PlayerDeathSkipWord, 1);
        ObjectPool.SetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord, 0);

        for (int frame = 0; frame < 40; frame++)
        {
            Assert.Null(session.Tick(Idle()));
        }

        Assert.False(session.LocationLoopEnded);
        Assert.Equal(374, session.World.LocationId);
    }

    [Fact]
    public void Location374_StandThroughOttoFight_JakeHealthZeroLoadsDeathLocation346()
    {
        GameSession session = LoadLocation(374);
        int? destination = null;
        bool sawZero = false;
        for (int frame = 0; frame < 5000; frame++)
        {
            destination = session.Tick(Idle());
            if (ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord) == 0)
            {
                sawZero = true;
            }

            if (destination is not null)
            {
                break;
            }
        }

        Assert.True(sawZero);
        Assert.Equal(GameSession.PlayerDeathLocation, destination);
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);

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
            exits: header.Exits.Select(exit => new RoomExit(
                new CollisionVolume(
                    exit.Box.LowX,
                    exit.Box.LowY,
                    exit.Box.LowZ,
                    exit.Box.HighX,
                    exit.Box.HighY,
                    exit.Box.HighZ),
                exit.Destination)).ToArray(),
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
