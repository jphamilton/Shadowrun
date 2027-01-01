using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Runners;
using Shadowrun.Core.Combat;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.Spells;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class SpellCastTests
{
    [Fact]
    public void SpellGlove_NoSelectedSpell_PrintsNoSpellSelected()
    {
        GameSession session = LoadMorgue();

        session.Tick(OpenSpell());

        Assert.Equal(PointerKind.Closed, session.World.Pointer.Kind);
        Assert.Equal("No spell selected!", session.Notice);
    }

    [Fact]
    public void SpellGlove_SelectedSpell_OpensOverPlayer()
    {
        GameSession session = LoadMorgue();
        session.State.SelectSpell(SpellId.Heal, 1);

        session.Tick(OpenSpell());

        Assert.Equal(PointerKind.Spell, session.World.Pointer.Kind);
        Assert.True(session.World.Pointer.IsOpen);
    }

    [Fact]
    public void SpellGlove_HitTest_OffersJake()
    {
        GameSession session = LoadMorgue();
        session.State.SelectSpell(SpellId.Heal, 1);
        session.Tick(OpenSpell());
        PlacedObject jake = session.World.Objects[0];
        (int x, int y) = FindHitPixel(session.World, jake, PointerKind.Spell);

        session.Tick(Move(x, y));

        Assert.Equal(jake.Slot, session.World.Pointer.Target?.Slot);
        Assert.Equal("Me", session.World.Pointer.Target?.Name);
    }

    [Fact]
    public void Heal_CastOnJake_SpendsDrainAndRestoresHealth()
    {
        GameSession session = LoadMorgue();
        session.State.SelectSpell(SpellId.Heal, 1);
        session.State.Inventory.SetMagicPoints(0, 20);
        ObjectPool.SetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord, 10);
        OpenAndAim(session, session.World.Objects[0]);

        session.Tick(CastAt(session, session.World.Objects[0]));
        FinishCastAction(session);

        Assert.Equal(15, session.State.Inventory.MagicPoints[0]);
        Assert.Equal(25, ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord));
    }

    [Fact]
    public void Heal_HiredRunner_StopsAtTheRunnersOwnMaximum()
    {
        GameSession session = LoadMorgue();
        session.State.Party.ResetToJake();
        session.State.Party.TryHire(new HiredMember(0x1458, 5, fightsLeft: 40));
        int record = FirstFreeRecord(session.ObjectPoolBytes);
        ObjectPool.SetHealth(session.ObjectPoolBytes, record, 20);
        KindRecord kind = GameAssets.Load().Kinds[5];
        var runner = new PlacedObject(
            session.World.Objects.Count, 744, kind.Index, kind.Name, 1600, 1904, 256, new HitBox(0, 0, 0, 0, 0), record, 0xFFFF, kind.Flags);
        session.World.Objects.Add(runner);
        ScriptTask task = session.StartScript(0, [], 0);

        session.CallNative(0x27, [(ushort)runner.Slot, 15], task);
        Assert.Equal(35, ObjectPool.GetHealth(session.ObjectPoolBytes, record));
        session.CallNative(0x27, [(ushort)runner.Slot, 90], task);
        Assert.Equal(60, ObjectPool.GetHealth(session.ObjectPoolBytes, record));
    }

    [Fact]
    public void SpellDrain_Shortfall_PrintsNotEnoughSpellPoints()
    {
        GameSession session = LoadMorgue();
        session.State.SelectSpell(SpellId.Heal, 1);
        ObjectPool.SetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord, 10);
        OpenAndAim(session, session.World.Objects[0]);

        session.Tick(CastAt(session, session.World.Objects[0]));
        FinishCastAction(session);

        Assert.Equal(0, session.State.Inventory.MagicPoints[0]);
        Assert.Equal(10, ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord));
        Assert.Equal("Not enough spell points", session.Notice);
    }

    [Fact]
    public void Powerball_FightTarget_SpendsDrainAndDamagesTarget()
    {
        GameSession session = LoadMorgue(new GameRandom(() => 0));
        session.State.SelectSpell(SpellId.Powerball, 1);
        session.State.Inventory.SetMagicPoints(0, 20);
        PlacedObject dude = PlaceFightingDude(session);
        for (int frame = 0; frame < 220; frame++)
        {
            session.Tick(Idle());
        }

        Assert.Contains(dude.Slot, session.FightSlots);
        byte health = ObjectPool.GetHealth(session.ObjectPoolBytes, dude.Record!.Value);
        OpenAndAim(session, dude);

        session.Tick(CastAt(session, dude));
        FinishCastAction(session);
        for (int frame = 0; frame < 20; frame++)
        {
            session.Tick(Idle());
        }

        Assert.Equal(15, session.State.Inventory.MagicPoints[0]);
        Assert.True(ObjectPool.GetHealth(session.ObjectPoolBytes, dude.Record.Value) < health);
    }

    [Fact]
    public void JakePose_Cast_StartsSpellWhenCastActionEnds()
    {
        GameSession session = LoadMorgue();
        session.State.SelectSpell(SpellId.Heal, 1);
        session.State.Inventory.SetMagicPoints(0, 20);
        PlacedObject jake = session.World.Objects[0];
        OpenAndAim(session, jake);
        Assert.Equal(3, jake.Action);

        session.Tick(CastAt(session, jake));
        for (int frame = 1; frame < 24; frame++)
        {
            Assert.Equal(6, jake.Action);
            session.Tick(Idle());
        }

        Assert.Equal(20, session.State.Inventory.MagicPoints[0]);
        session.Tick(Idle());
        Assert.Equal(20, session.State.Inventory.MagicPoints[0]);
        Assert.Equal(6, jake.Action);

        // The spell script starts behind the frame's own scripts, so it first runs on the next frame.
        session.Tick(Idle());
        Assert.Equal(15, session.State.Inventory.MagicPoints[0]);
        Assert.Equal(3, jake.Action);
    }

    [Fact]
    public void JakePose_SwitchAimPointer_ChangesPoseNextFrame()
    {
        GameSession session = LoadMorgue();
        session.State.Inventory.SetWeapon(0, 0x0142, 0, 7, 2);
        session.State.SelectSpell(SpellId.Heal, 1);
        PlacedObject jake = session.World.Objects[0];
        OpenAndAim(session, jake);
        (int x, int y) = (session.World.Pointer.PixelX, session.World.Pointer.PixelY);

        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, 0, 0, false, OpenCrosshair: true), false, false, 0));

        Assert.Equal(PointerKind.Crosshair, session.World.Pointer.Kind);
        Assert.Equal((x, y), (session.World.Pointer.PixelX, session.World.Pointer.PixelY));
        Assert.Equal(3, jake.Action);
        session.Tick(Idle());
        Assert.Equal(7, jake.Action);

        PlacedObject mortician = session.World.Objects.First(obj => obj.Name == "Mortician");
        (int targetX, int targetY) = FindHitPixel(session.World, mortician, PointerKind.Crosshair);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, targetX, targetY, false, OpenSpell: true), false, false, 0));

        Assert.Equal(PointerKind.Spell, session.World.Pointer.Kind);
        session.Tick(Idle());
        Assert.Equal(3, jake.Action);
    }

    private static void FinishCastAction(GameSession session)
    {
        for (int frame = 0; frame < 25; frame++)
        {
            session.Tick(Idle());
        }
    }

    private static void OpenAndAim(GameSession session, PlacedObject target)
    {
        session.Tick(OpenSpell());
        (int x, int y) = FindHitPixel(session.World, target, PointerKind.Spell);
        session.Tick(Move(x, y));
        Assert.Equal(target.Slot, session.World.Pointer.Target?.Slot);
    }

    internal static PlacedObject PlaceFightingDude(GameSession session, int x = 400, int y = 476, int z = 64)
    {
        GameAssets assets = GameAssets.Load();
        KindRecord kind = assets.Kinds[0];
        int record = FirstFreeRecord(session.ObjectPoolBytes);
        ObjectPool.SetHealth(session.ObjectPoolBytes, record, 12);
        var dude = new PlacedObject(
            session.World.Objects.Count,
            actor: -1,
            kind.Index,
            kind.Name,
            x << 2,
            y << 2,
            z << 2,
            new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight),
            record,
            script: 360,
            kind.Flags);
        session.World.Objects.Add(dude);
        session.StartObjectScript(dude);
        session.World.ObjectOrder.Update(session.World.Objects, _ => null);
        return dude;
    }

    internal static int FirstFreeRecord(byte[] pool)
    {
        for (int record = 0; record < ObjectPool.RecordCount; record++)
        {
            if (record != ObjectPlacement.JakeRecord && ObjectPool.GetHealth(pool, record) == 0)
            {
                return record;
            }
        }

        throw new InvalidOperationException("No free state record.");
    }

    internal static GameSession LoadMorgue(GameRandom? random = null)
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
            random,
            waveTable: assets.WaveTable,
            actionTimings: assets.ActionTimings, pictures: assets.PictureOf);
    }

    internal static (int X, int Y) FindHitPixel(Overworld overworld, PlacedObject target, PointerKind kind)
    {
        for (int y = ActionPointer.MinPixelY; y <= ActionPointer.MaxPixelY; y++)
        {
            for (int x = ActionPointer.MinPixelX; x <= ActionPointer.MaxPixelX; x++)
            {
                if (PointerHit.Find(overworld.ObjectOrder.BackToFront, x, y, overworld.Camera.X, overworld.Camera.Y, kind)?.Slot == target.Slot)
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException($"No spell pixel hits slot {target.Slot}.");
    }

    private static SessionInput OpenSpell() =>
        new(WalkInput.None, new PointerInput(false, 0, 0, false, OpenSpell: true), false, false, 0);

    private static SessionInput Move(int x, int y) =>
        new(WalkInput.None, new PointerInput(true, x, y, false), false, false, 0);

    private static SessionInput CastAt(GameSession session, PlacedObject target)
    {
        (int x, int y) = FindHitPixel(session.World, target, PointerKind.Spell);
        return new SessionInput(WalkInput.None, new PointerInput(true, x, y, false, Cast: true), false, false, 0);
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);
}
