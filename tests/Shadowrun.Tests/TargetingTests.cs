using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Combat;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class TargetingTests
{
    [Fact]
    public void Crosshair_UnarmedJake_PrintsNotArmed()
    {
        GameSession session = LoadMorgue();

        session.Tick(Aim());

        Assert.Equal(PointerKind.Closed, session.World.Pointer.Kind);
        Assert.Equal("You are not armed yet!", session.Notice);
    }

    [Fact]
    public void Crosshair_ArmedJake_OpensOverPlayer()
    {
        GameSession session = ArmedMorgue();

        session.Tick(Aim());

        Assert.Equal(PointerKind.Crosshair, session.World.Pointer.Kind);
        Assert.True(session.World.Pointer.IsOpen);
    }

    [Fact]
    public void Crosshair_HitTest_UsesCrosshairBases()
    {
        GameSession session = ArmedMorgue();
        session.Tick(Aim());
        PlacedObject door = session.World.Objects.Single(obj => obj.Actor == 35);
        (int crosshairX, int crosshairY) = FindHitPixel(session.World, door, PointerKind.Crosshair);
        (int actionX, int actionY) = FindHitPixel(session.World, door, PointerKind.Action);

        Assert.NotEqual((actionX, actionY), (crosshairX, crosshairY));
        Assert.True(PointerHit.Holds(
            door,
            crosshairX,
            crosshairY,
            session.World.Camera.X,
            session.World.Camera.Y,
            PointerKind.Crosshair));
        Assert.False(PointerHit.Holds(
            door,
            crosshairX,
            crosshairY,
            session.World.Camera.X,
            session.World.Camera.Y,
            PointerKind.Action));
    }

    [Fact]
    public void Shot_Miss_PlacesKindE6NearTarget()
    {
        GameSession session = ArmedMorgue(Draws(7, 0, 0));
        PlacedObject target = PlaceHeavyDude(session, health: 12);
        OpenAndAim(session, target);

        session.Tick(FireAt(session, target));

        PlacedObject miss = Assert.Single(session.World.Objects, obj => obj.Kind == ShotEffects.MissKind && !obj.Removed);
        (int x, int y, int z, ushort armour) = ShotEffects.MissPlacement(target, 0, 0);
        Assert.Equal(x << 2, miss.FineX);
        Assert.Equal(y << 2, miss.FineY);
        Assert.Equal(z << 2, miss.FineZ);
        Assert.Equal(armour, miss.Armour);
        Assert.Equal(ShotEffects.MissScript, miss.Script);
    }

    [Fact]
    public void Shot_Hit_PlacesSparkAndImpact()
    {
        GameSession session = ArmedMorgue(Draws(0, 5));
        PlacedObject target = PlaceHeavyDude(session, health: 12);
        OpenAndAim(session, target);

        session.Tick(FireAt(session, target));

        Assert.Equal(6, ObjectPool.GetHealth(session.ObjectPoolBytes, target.Record!.Value));
        PlacedObject spark = Assert.Single(session.World.Objects, obj => obj.Kind == ShotEffects.HitSparkKind && !obj.Removed);
        PlacedObject impact = Assert.Single(session.World.Objects, obj => obj.Kind == ShotEffects.ImpactKind && !obj.Removed);
        (int sparkX, int sparkY, int sparkZ, ushort sparkArmour) = ShotEffects.HitSparkPlacement(target, 5, 6);
        (int impactX, int impactY, int impactZ, ushort impactArmour) = ShotEffects.ImpactPlacement(target, session.World.Facing);
        Assert.Equal((sparkX << 2, sparkY << 2, sparkZ << 2, sparkArmour), (spark.FineX, spark.FineY, spark.FineZ, spark.Armour));
        Assert.Equal((impactX << 2, impactY << 2, impactZ << 2, impactArmour), (impact.FineX, impact.FineY, impact.FineZ, impact.Armour));
    }

    [Fact]
    public void Shot_Mortician_CountsHarmlessHit()
    {
        GameSession session = ArmedMorgue(Draws(0));
        PlacedObject mortician = session.World.Objects.First(obj => obj.Name == "Mortician");
        OpenAndAim(session, mortician);

        session.Tick(FireAt(session, mortician));

        Assert.Equal(1, session.HarmlessHits);
        Assert.DoesNotContain(session.World.Objects, obj => obj.Kind == ShotEffects.HitSparkKind && !obj.Removed);
    }

    [Theory]
    [InlineData(7, 0)]
    [InlineData(8, 0)]
    [InlineData(20, 12)]
    public void HarmlessAttack_Eighth_TakesKarmaAndStopsAtZero(ushort karma, ushort left)
    {
        GameSession session = ArmedMorgue(new GameRandom(() => 0));
        PlacedObject mortician = session.World.Objects.First(obj => obj.Name == "Mortician");
        PlacedObject jake = session.World.Objects[0];
        session.State.Inventory.AddKarma(karma);
        ScriptTask task = session.StartScript(0, [], 0);

        ushort[] results = Enumerable.Range(0, 8)
            .Select(_ => session.CallNative(0x10, [(ushort)jake.Slot, (ushort)mortician.Slot, 1, 0, 4, 0], task))
            .ToArray();

        Assert.Equal([0, 0, 0, 1, 0, 0, 0, 1], results);
        Assert.Equal(left, session.State.Inventory.Karma);
        Assert.Equal(0, session.HarmlessHits);
        Assert.Equal(karma >= 8 ? 2 : 1, session.Notices.Count);
    }

    [Fact]
    public void HarmlessWarning_WaitsThirtyFramesThenForAButton()
    {
        GameSession session = ArmedMorgue(new GameRandom(() => 0));
        PlacedObject mortician = session.World.Objects.First(obj => obj.Name == "Mortician");
        ScriptTask task = session.StartScript(0, [], 0);
        for (int shot = 0; shot < 4; shot++)
        {
            session.CallNative(0x10, [0, (ushort)mortician.Slot, 1, 0, 4, 0], task);
        }

        task.Ended = true;
        SessionInput press = Idle() with { Confirm = true };
        for (int frame = 0; frame < 30; frame++)
        {
            session.Tick(press);
        }

        session.Tick(Idle());
        Assert.Equal("Jake, do not attack those who mean you no harm.", session.Notice);
        session.Tick(press);
        Assert.Null(session.Notice);
    }

    [Fact]
    public void Shot_ObjectThatCannotBeHit_MarksItAndCanMiss()
    {
        GameSession session = ArmedMorgue(Draws(7, 0, 0));
        PlacedObject target = PlaceHeavyDude(session, health: 12);
        target.Flags = 0;
        OpenAndAim(session, target);

        session.Tick(FireAt(session, target));

        Assert.Contains(session.World.Objects, obj => obj.Kind == ShotEffects.MissKind && !obj.Removed);
        Assert.Equal(0x0010, target.Flags & 0x0010);
    }

    [Fact]
    public void Shot_BlockedSight_PrintsTargetNotVisibleOnFifthMiss()
    {
        GameSession session = ArmedMorgue();
        PlacedObject target = PlaceHeavyDude(session, health: 12, x: 500, y: 476, z: 64);
        OpenAndAim(session, target);

        for (int shot = 0; shot < ShotNoticeLimit; shot++)
        {
            session.Tick(FireAt(session, target));
            for (int frame = 0; frame < GameSession.BlockedRecoveryFrames; frame++)
            {
                session.Tick(Idle());
            }
        }

        Assert.Equal("Target not visible.", session.Notice);
    }

    [Theory]
    [InlineData(6, 4, 5)]
    [InlineData(7, 7, 8)]
    public void JakePose_AimAndFire_FollowWeaponDamage(byte damage, int aim, int fire)
    {
        GameSession session = ArmedMorgue(damage: damage);
        PlacedObject jake = session.World.Objects[0];

        session.Tick(Aim());
        Assert.Equal(aim, jake.Action);

        session.Tick(FireAtNothing());
        for (int frame = 1; frame <= 24; frame++)
        {
            Assert.Equal(fire, jake.Action);
            session.Tick(Idle());
        }

        Assert.True(jake.AnimationDone);
        for (int frame = 1; frame < 10; frame++)
        {
            session.Tick(Idle());
            Assert.Equal(fire, jake.Action);
        }

        session.Tick(Idle());
        Assert.Equal(aim, jake.Action);
        Assert.Equal(PointerKind.Crosshair, session.World.Pointer.Kind);
    }

    [Fact]
    public void JakePose_WiredReflexes_AimsAgainWhenFireActionEnds()
    {
        GameSession session = ArmedMorgue();
        session.State.Jake.WiredReflexes = true;
        PlacedObject jake = session.World.Objects[0];
        session.Tick(Aim());
        session.Tick(FireAtNothing());
        for (int frame = 1; frame < 24; frame++)
        {
            session.Tick(Idle());
            Assert.Equal(5, jake.Action);
        }

        session.Tick(Idle());

        Assert.Equal(4, jake.Action);
    }

    [Fact]
    public void JakePose_BlockedShot_KeepsAimAction()
    {
        GameSession session = ArmedMorgue();
        PlacedObject target = PlaceHeavyDude(session, health: 12, x: 500, y: 476, z: 64);
        OpenAndAim(session, target);

        session.Tick(FireAt(session, target));

        Assert.Equal(4, session.World.Objects[0].Action);
    }

    [Fact]
    public void JakePose_CloseCrosshair_Idles()
    {
        GameSession session = ArmedMorgue();
        session.Tick(Aim());

        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, 0, 0, false, Close: true), false, false, 0));

        Assert.Equal(0, session.World.Objects[0].Action);
        Assert.Equal(PointerKind.Closed, session.World.Pointer.Kind);
    }

    [Fact]
    public void JakePose_FireAction_HoldsPositionAndFacing()
    {
        GameSession session = ArmedMorgue();
        PlacedObject jake = session.World.Objects[0];
        session.Tick(Aim());
        session.Tick(FireAtNothing());
        (int x, int y, int facing) = (jake.FineX, jake.FineY, jake.Facing);
        int farX = session.World.Pointer.PixelX > 120 ? ActionPointer.MinPixelX : ActionPointer.MaxPixelX;

        session.Tick(new SessionInput(new WalkInput(true, false, false, false), new PointerInput(true, farX, 3, false), false, false, 0));

        Assert.Equal((x, y, facing), (jake.FineX, jake.FineY, jake.Facing));
        Assert.Equal(PointerKind.Crosshair, session.World.Pointer.Kind);
    }

    [Theory]
    [InlineData(40, 0, 7)]
    [InlineData(-40, 0, 3)]
    [InlineData(0, 40, 5)]
    [InlineData(0, -40, 1)]
    [InlineData(40, 40, 6)]
    [InlineData(40, -40, 0)]
    [InlineData(-40, 40, 4)]
    [InlineData(-40, -40, 2)]
    [InlineData(40, 20, 7)]
    [InlineData(40, 21, 6)]
    public void JakePose_AimPointer_TurnsJake(int right, int down, int facing)
    {
        Assert.Equal(facing, PointerFacing.FromOffset(right, down));
    }

    [Fact]
    public void JakePose_MovedCrosshair_TurnsJakeInAimAction()
    {
        GameSession session = ArmedMorgue();
        PlacedObject jake = session.World.Objects[0];
        session.Tick(Aim());
        (int x, int y) = (session.World.Pointer.PixelX, session.World.Pointer.PixelY);

        session.Tick(Move(x + 40, y));
        Assert.Equal((4, 7), (jake.Action, jake.Facing));

        session.Tick(Move(x - 40, y));
        Assert.Equal((4, 3), (jake.Action, jake.Facing));
        Assert.Equal(3, session.World.Facing);
    }

    private const int ShotNoticeLimit = GameSession.BlockedShotLimit;

    private static void OpenAndAim(GameSession session, PlacedObject target)
    {
        session.Tick(Aim());
        (int x, int y) = FindHitPixel(session.World, target, PointerKind.Crosshair);
        session.Tick(Move(x, y));
        Assert.Equal(target.Slot, session.World.Pointer.Target?.Slot);
    }

    private static PlacedObject PlaceHeavyDude(GameSession session, byte health, int x = 400, int y = 476, int z = 64)
    {
        GameAssets assets = GameAssets.Load();
        KindRecord kind = assets.Kinds[0];
        int record = FirstFreeRecord(session.ObjectPoolBytes);
        ObjectPool.SetHealth(session.ObjectPoolBytes, record, health);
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
            script: 0xFFFF,
            kind.Flags);
        session.World.Objects.Add(dude);
        ActionPlayback.Start(dude, new ActionTiming(0, 1, Loops: true));
        return dude;
    }

    private static int FirstFreeRecord(byte[] pool)
    {
        for (int record = 0; record < ObjectPool.RecordCount; record++)
        {
            if (ObjectPool.GetHealth(pool, record) == 0)
            {
                return record;
            }
        }

        throw new InvalidOperationException("No free state record.");
    }

    private static GameSession ArmedMorgue(GameRandom? random = null, byte damage = 6)
    {
        GameSession session = LoadMorgue(random);
        session.State.Inventory.SetWeapon(0, 0x0142, 0, damage, 2);
        return session;
    }

    private static GameSession LoadMorgue(GameRandom? random = null)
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

    private static (int X, int Y) FindHitPixel(Overworld overworld, PlacedObject target, PointerKind kind)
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

        throw new InvalidOperationException($"No crosshair pixel hits slot {target.Slot}.");
    }

    private static GameRandom Draws(params ushort[] words)
    {
        var draws = new Queue<ushort>(words);
        return new GameRandom(() => draws.Dequeue());
    }

    private static SessionInput Aim() =>
        new(WalkInput.None, new PointerInput(false, 0, 0, false, OpenCrosshair: true), false, false, 0);

    private static SessionInput Move(int x, int y) =>
        new(WalkInput.None, new PointerInput(true, x, y, false), false, false, 0);

    private static SessionInput FireAtNothing() =>
        new(WalkInput.None, new PointerInput(true, 3, 3, false, Fire: true), false, false, 0);

    private static SessionInput FireAt(GameSession session, PlacedObject target)
    {
        (int x, int y) = FindHitPixel(session.World, target, PointerKind.Crosshair);
        return new SessionInput(WalkInput.None, new PointerInput(true, x, y, false, Fire: true), false, false, 0);
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);
}
