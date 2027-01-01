using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class MorgueMorticianTests
{
    [Fact]
    public void MorgueOpening_AfterWake_MorticiansWaitTimerWithoutTalk()
    {
        GameSession session = LoadMorgue();
        FinishOpening(session);

        Assert.False(session.State.Jake.AlternatePortrait);
        Assert.Equal(GameSession.TimerEvent, session.ActorWaitMask(290));
        Assert.Equal(GameSession.TimerEvent, session.ActorWaitMask(292));
        Assert.False(session.ActorWaitsForTalk(290));
        Assert.False(session.ActorWaitsForTalk(292));
        Assert.Equal(129, RecordFlags(session, 290));
        Assert.Equal(1, RecordFlags(session, 292));
    }

    [Fact]
    public void MorgueReturn_BareJake_MorticiansFleeWhenApproached()
    {
        GameSession opening = LoadMorgue();
        FinishOpening(opening);

        GameSession session = LoadMorgue(opening.State);
        session.Tick(Idle());
        Assert.False(session.ActorWaitsForTalk(290));
        Assert.False(session.ActorWaitsForTalk(292));

        PlacedObject mortician = session.World.Objects.Single(obj => obj.Actor == 292 && !obj.Removed);
        session.World.StandNear(mortician);

        var notices = new List<string>();
        for (int frame = 0; frame < 400; frame++)
        {
            session.Tick(Idle());
            if (session.Notice is string notice && (notices.Count == 0 || notices[^1] != notice))
            {
                notices.Add(notice);
            }
        }

        Assert.Contains("Oh no! The zombie!!", notices);
        Assert.Contains("Eeeeek!", notices);
        Assert.DoesNotContain(session.World.Objects, obj => obj.Actor == 290 && !obj.Removed);
        Assert.DoesNotContain(session.World.Objects, obj => obj.Actor == 292 && !obj.Removed);
    }

    [Fact]
    public void MorgueReturn_Shades_Actor290WaitsTalk()
    {
        GameSession opening = LoadMorgue();
        FinishOpening(opening);
        opening.State.Jake.AlternatePortrait = true;

        GameSession session = LoadMorgue(opening.State);
        for (int frame = 0; frame < 8; frame++)
        {
            session.Tick(Idle());
        }

        Assert.True(session.ActorWaitsForTalk(290));
        Assert.Equal(GameSession.TalkEvent, session.ActorWaitMask(290));
        Assert.False(session.ActorWaitsForTalk(292));
    }

    [Fact]
    public void MorgueReturn_Shades_Actor292WaitsTalkWhenJakeIsNear()
    {
        GameSession opening = LoadMorgue();
        FinishOpening(opening);
        opening.State.Jake.AlternatePortrait = true;

        GameSession session = LoadMorgue(opening.State);
        session.Tick(Idle());
        PlacedObject mortician = session.World.Objects.Single(obj => obj.Actor == 292 && !obj.Removed);
        session.World.StandNear(mortician);

        for (int frame = 0; frame < 20; frame++)
        {
            session.Tick(Idle());
            if (session.ActorWaitsForTalk(292))
            {
                break;
            }
        }

        Assert.True(session.ActorWaitsForTalk(292));
        Assert.Equal(GameSession.TalkEvent, session.ActorWaitMask(292));
        Assert.True(session.ActorWaitsForTalk(290));
    }

    private static void FinishOpening(GameSession session)
    {
        for (int frame = 0; frame < 2200; frame++)
        {
            session.Tick(Idle());
            if (RecordFlags(session, 292) == 1 && RecordFlags(session, 290) == 129)
            {
                session.Tick(Idle());
                return;
            }
        }

        throw new InvalidOperationException("Morgue opening did not finish.");
    }

    private static byte RecordFlags(GameSession session, int actor)
    {
        PlacedObject obj = session.World.Objects.Single(candidate => candidate.Actor == actor);
        Assert.NotNull(obj.Record);
        return ObjectPool.GetFlags(session.ObjectPoolBytes, obj.Record.Value);
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);

    private static GameSession LoadMorgue(GameState? state = null)
    {
        GameAssets assets = GameAssets.Load();
        state ??= GameState.CreateNewGame();
        state.EnsurePool(assets.NewGameObjectPool);
        LocationEntry spawn = assets.Locations.Entries[GameState.NewGameLocationId];
        LocationHeader header = assets.GetLocation(GameState.NewGameLocationId);
        DrawingRecord drawing = assets.GetLocationDrawing(GameState.NewGameLocationId);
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
            GameState.NewGameLocationId,
            spawn.Facing,
            spawn.X,
            spawn.Y,
            spawn.Z,
            WalkCollisionTests.Build(assets, GameState.NewGameLocationId, drawing),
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
            waveTable: assets.WaveTable,
            actionTimings: assets.ActionTimings, pictures: assets.PictureOf);
    }
}
