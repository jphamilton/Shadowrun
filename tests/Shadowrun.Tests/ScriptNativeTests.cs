using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Combat;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Keywords;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.Status;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class ScriptNativeTests
{
    [Fact]
    public void ActionBoxBlocked_FridgeWithNothingInItsWay_ReturnsZero()
    {
        GameSession session = LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject fridge = Assert.Single(session.World.Objects, obj => obj.Actor == 688 && !obj.Removed);

        ushort result = session.CallNative(0xB1, [(ushort)fridge.Slot, 2], task);

        Assert.Equal(0, result);
    }

    [Fact]
    public void FridgeDoor_Open_RunsClearanceNative()
    {
        GameSession session = LoadMorgue();
        for (int frame = 0; frame < 2200; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        PlacedObject fridge = Assert.Single(session.World.Objects, obj => obj.Actor == 688 && !obj.Removed);
        ContentCompletionTests.WalkIntoReach(session, fridge);
        for (int frame = 0; frame < 16; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        (int pixelX, int pixelY) = FindHitPixel(session.World, fridge.Actor);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, pixelX, pixelY, true), false, false, 0));
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, pixelX, pixelY, false, true), false, false, 0));
        ActionMenuUi menu = Assert.IsType<ActionMenuUi>(session.Menu);
        int index = menu.Choices.ToList().FindIndex(choice => choice.Action == ActionId.Open);
        Assert.True(index >= 0);
        if (index != menu.Selection)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, index - menu.Selection));
        }

        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, true, false, 0));
        for (int frame = 0; frame < 40; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.NotEqual(0x0200, session.ActorWaitMask(688));
    }

    private static (int X, int Y) FindHitPixel(Overworld overworld, int actor)
    {
        for (int y = ActionPointer.MinPixelY; y <= ActionPointer.MaxPixelY; y++)
        {
            for (int x = ActionPointer.MinPixelX; x <= ActionPointer.MaxPixelX; x++)
            {
                if (PointerHit.Find(overworld.ObjectOrder.BackToFront, x, y, overworld.Camera.X, overworld.Camera.Y)?.Actor == actor)
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException($"No pointer pixel hits actor {actor}.");
    }

    [Fact]
    public void UnhandledNative_ThrowsInsteadOfReturningZero()
    {
        GameSession session = LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => session.CallNative(0xCF, [], task));

        Assert.Contains("unhandled native $CF", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PlayerSlot_NewGame_ReturnsJakeSlot()
    {
        GameSession session = LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);

        Assert.Equal(0, session.CallNative(0x28, [], task));
        Assert.Equal(ObjectPlacement.JakeKind, session.World.Objects[0].Kind);
    }

    [Fact]
    public void SetVelocity_WritesSignedXYZ()
    {
        GameSession session = LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jake = session.World.Objects[0];

        session.CallNative(0x79, [(ushort)jake.Slot, 0xFFFC, 4, 1], task);

        Assert.Equal(-4, jake.VelX);
        Assert.Equal(4, jake.VelY);
        Assert.Equal(1, jake.VelZ);
    }

    [Fact]
    public void KeywordKnown_ReturnsTrueAfterLearn()
    {
        GameSession session = LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);

        Assert.Equal(0, session.CallNative(0x97, [(ushort)KeywordId.Hiring], task));
        session.State.Keywords.Learn(KeywordId.Hiring);
        Assert.Equal(0xFFFF, session.CallNative(0x97, [(ushort)KeywordId.Hiring], task));
    }

    [Fact]
    public void CircleLeaderAlive_JesterSpiritWritesAliveWord()
    {
        GameSession session = LoadLocation(75);
        PlacedObject jester = Assert.Single(session.World.Objects, obj => obj.Actor == 421 && !obj.Removed);
        ScriptTask task = session.StartScript(414, [(ushort)jester.Slot], jester.Slot);

        ScriptVm.Run(task, session);

        Assert.Contains(KeywordId.Drake, session.State.Keywords.Known);
        Assert.Equal(CircleOrbit.SharedFill, session.CircleLeaderAlive);
        Assert.Equal(jester.Slot, session.CircleOrbit.LeaderSlot);
        Assert.Equal(CircleOrbit.SpeedFloor, session.CircleOrbit.CircleSpeed);
        Assert.True(task.Waiting);
    }

    [Fact]
    public void MoveSwarmOrbit_PlacesLeaderFromWaveTable()
    {
        GameSession session = LoadLocation(75);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jester = Assert.Single(session.World.Objects, obj => obj.Actor == 421 && !obj.Removed);
        session.CallNative(0xAC, [(ushort)jester.Slot], task);

        session.CallNative(0x8C, [0], task);

        Assert.Equal(CircleOrbit.SpeedFloor, session.CircleOrbit.CircleSpeed);
        Assert.Equal(CircleOrbit.StartPhase, session.CircleOrbit.CirclePhase);
        Assert.Equal(0x01EC, session.CircleOrbit.CircleHeightPhase);
        Assert.Equal(0x6C0, jester.FineX);
        Assert.Equal(0xAC8, jester.FineY);
        Assert.Equal(0x178, jester.FineZ);
        Assert.Equal(4, jester.Facing);
        Assert.Equal(CircleOrbit.FirstFollowerFrames - 1, session.CircleOrbit.FollowerCountdown);
        Assert.Equal(0, session.CircleOrbit.FollowerIndex);
        Assert.Equal(CircleOrbit.SharedFill, session.CircleLeaderAlive);
    }

    [Fact]
    public void MoveSwarmOrbit_SpawnsFirstFollowerAfterHundredSteps()
    {
        GameSession session = LoadLocation(75);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jester = Assert.Single(session.World.Objects, obj => obj.Actor == 421 && !obj.Removed);
        session.CallNative(0xAC, [(ushort)jester.Slot], task);
        int before = session.World.Objects.Count;

        for (int step = 0; step < CircleOrbit.FirstFollowerFrames; step++)
        {
            session.CallNative(0x8C, [0], task);
        }

        Assert.Equal(before + 1, session.World.Objects.Count);
        PlacedObject follower = session.World.Objects[^1];
        Assert.Equal(CircleOrbit.FollowerKind, follower.Kind);
        Assert.Equal(CircleOrbit.FollowerScripts[0], follower.Script);
        Assert.Equal(CircleOrbit.FollowerCoarseX << 2, follower.FineX);
        Assert.Equal(CircleOrbit.FollowerCoarseY << 2, follower.FineY);
        Assert.Equal(CircleOrbit.FollowerCoarseZ << 2, follower.FineZ);
        Assert.Equal((ushort)follower.Slot, session.CircleOrbit.Followers[0]);
        Assert.Equal(2, session.CircleOrbit.FollowerIndex);
        Assert.Equal(CircleOrbit.LaterFollowerFrames, session.CircleOrbit.FollowerCountdown);
        Assert.Equal(CircleOrbit.SharedFill, session.CircleLeaderAlive);
    }

    [Fact]
    public void StartSwarmOrbit_StoresLeaderAndResetsFollowerSpawn()
    {
        GameSession session = LoadLocation(75);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jester = Assert.Single(session.World.Objects, obj => obj.Actor == 421 && !obj.Removed);
        session.StoreState(0x1D25, 0xFFFF, word: true);

        session.CallNative(0xAC, [(ushort)jester.Slot], task);

        Assert.Equal(jester.Slot, session.CircleOrbit.LeaderSlot);
        Assert.Equal(CircleOrbit.StartPhase, session.CircleOrbit.CirclePhase);
        Assert.Equal(0, session.CircleOrbit.CircleHeightPhase);
        Assert.Equal(0, session.CircleOrbit.BobPhase);
        Assert.Equal(0, session.CircleOrbit.BobSecondPhase);
        Assert.Equal(0, session.CircleOrbit.CircleSpeed);
        Assert.Equal(0, session.CircleOrbit.CirclePhaseSpeed);
        Assert.Equal(0, session.CircleOrbit.FollowerIndex);
        Assert.Equal(CircleOrbit.FirstFollowerFrames, session.CircleOrbit.FollowerCountdown);
        Assert.Equal(CircleOrbit.SharedFill, session.CircleLeaderAlive);
        Assert.Equal(CircleOrbit.SharedFill, session.LoadState(0x1D25, word: true));
        Assert.All(session.CircleOrbit.OrbitPhases, phase => Assert.Equal(CircleOrbit.SharedFill, phase));
    }

    [Fact]
    public void BobObject_SetsFineZFromFirstBobPhase()
    {
        GameSession session = LoadLocation(75);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject spirit = Assert.Single(session.World.Objects, obj => obj.Actor == 419 && !obj.Removed);
        int fineX = spirit.FineX;
        int fineY = spirit.FineY;
        session.CallNative(0xAC, [(ushort)spirit.Slot], task);

        session.CallNative(0x5E, [(ushort)spirit.Slot], task);

        Assert.Equal(CircleOrbit.BobPhaseStep, session.CircleOrbit.BobPhase);
        Assert.Equal(0, session.CircleOrbit.BobSecondPhase);
        Assert.Equal(fineX, spirit.FineX);
        Assert.Equal(fineY, spirit.FineY);
        Assert.Equal(0x16B, spirit.FineZ);

        session.CallNative(0x5E, [(ushort)spirit.Slot], task);

        Assert.Equal(CircleOrbit.BobPhaseStep * 2, session.CircleOrbit.BobPhase);
        Assert.Equal(0x16D, spirit.FineZ);
    }

    [Fact]
    public void BobSecondObject_SetsFineZFromSecondBobPhase()
    {
        GameSession session = LoadLocation(75);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject spirit = Assert.Single(session.World.Objects, obj => obj.Actor == 418 && !obj.Removed);
        int fineX = spirit.FineX;
        int fineY = spirit.FineY;
        session.CallNative(0xAC, [(ushort)spirit.Slot], task);

        session.CallNative(0x65, [(ushort)spirit.Slot], task);

        Assert.Equal(0, session.CircleOrbit.BobPhase);
        Assert.Equal(CircleOrbit.BobPhaseStep, session.CircleOrbit.BobSecondPhase);
        Assert.Equal(fineX, spirit.FineX);
        Assert.Equal(fineY, spirit.FineY);
        Assert.Equal(0x164, spirit.FineZ);

        session.CallNative(0x65, [(ushort)spirit.Slot], task);

        Assert.Equal(CircleOrbit.BobPhaseStep * 2, session.CircleOrbit.BobSecondPhase);
        Assert.Equal(0x162, spirit.FineZ);
    }

    [Fact]
    public void AdvanceOrbitFollower_FirstSlotSetsFineXAndZFromWave()
    {
        GameSession session = LoadLocation(75);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jester = Assert.Single(session.World.Objects, obj => obj.Actor == 421 && !obj.Removed);
        session.CallNative(0xAC, [(ushort)jester.Slot], task);
        for (int step = 0; step < CircleOrbit.FirstFollowerFrames; step++)
        {
            session.CallNative(0x8C, [0], task);
        }

        PlacedObject follower = session.World.Objects[^1];
        int fineY = follower.FineY;
        Assert.Equal(CircleOrbit.SharedFill, session.CircleOrbit.OrbitPhases[0]);

        session.CallNative(0x31, [(ushort)follower.Slot], task);

        Assert.Equal(0x0188, session.CircleOrbit.OrbitPhases[0]);
        Assert.Equal(CircleOrbit.SharedFill, session.CircleOrbit.OrbitPhases[1]);
        Assert.Equal(0x068E, follower.FineX);
        Assert.Equal(fineY, follower.FineY);
        Assert.Equal(0x01B0, follower.FineZ);

        session.CallNative(0x31, [(ushort)follower.Slot], task);

        Assert.Equal(0x0190, session.CircleOrbit.OrbitPhases[0]);
        Assert.Equal(0x0694, follower.FineX);
        Assert.Equal(0x01AF, follower.FineZ);
    }

    [Fact]
    public void AdvanceOrbitFollower_KeepsIndependentSlotPhases()
    {
        GameSession session = LoadLocation(75);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jester = Assert.Single(session.World.Objects, obj => obj.Actor == 421 && !obj.Removed);
        session.CallNative(0xAC, [(ushort)jester.Slot], task);
        for (int step = 0; step < CircleOrbit.FirstFollowerFrames + CircleOrbit.LaterFollowerFrames; step++)
        {
            session.CallNative(0x8C, [0], task);
        }

        PlacedObject first = Assert.Single(session.World.Objects, obj => obj.Script == 85 && !obj.Removed);
        PlacedObject second = Assert.Single(session.World.Objects, obj => obj.Script == 90 && !obj.Removed);

        session.CallNative(0x31, [(ushort)first.Slot], task);
        session.CallNative(0x32, [(ushort)second.Slot], task);

        Assert.Equal(0x0188, session.CircleOrbit.OrbitPhases[0]);
        Assert.Equal(0x0188, session.CircleOrbit.OrbitPhases[1]);
        Assert.Equal(0x068E, first.FineX);
        Assert.Equal(0x01B0, first.FineZ);
        Assert.Equal(0x068E, second.FineX);
        Assert.Equal(0x01B0, second.FineZ);

        for (int step = 0; step < 8; step++)
        {
            session.CallNative(0x31, [(ushort)first.Slot], task);
        }

        Assert.Equal(0x01C8, session.CircleOrbit.OrbitPhases[0]);
        Assert.Equal(0x0188, session.CircleOrbit.OrbitPhases[1]);
        Assert.Equal(0x06B9, first.FineX);
        Assert.Equal(0x01A2, first.FineZ);
        Assert.Equal(0x068E, second.FineX);
        Assert.Equal(0x01B0, second.FineZ);
    }

    [Fact]
    public void JumpTowardPoint_SetsRiseVelocityAndReturnsStepCount()
    {
        GameSession session = LoadLocation(75);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jester = Assert.Single(session.World.Objects, obj => obj.Actor == 421 && !obj.Removed);
        session.CallNative(0xAC, [(ushort)jester.Slot], task);
        for (int step = 0; step < CircleOrbit.FirstFollowerFrames; step++)
        {
            session.CallNative(0x8C, [0], task);
        }

        PlacedObject follower = Assert.Single(session.World.Objects, obj => obj.Script == 85 && !obj.Removed);
        (int pointX, int pointY, int pointZ) = (461 << 2, 596 << 2, 64 << 2);
        int dx = pointX - follower.FineX;
        int dy = pointY - follower.FineY;
        int dz = pointZ - follower.FineZ;
        int steps = (Math.Abs(dx) + Math.Abs(dy) + Math.Abs(dz)) >> 4;
        if (steps == 0)
        {
            steps = 1;
        }

        int divisor = steps & 0xFF;
        ushort result = session.CallNative(0xD8, [(ushort)follower.Slot, 0], task);

        Assert.Equal((ushort)steps, result);
        Assert.Equal(dx / divisor, follower.VelX);
        Assert.Equal(dy / divisor, follower.VelY);
        Assert.Equal((dz / divisor) + (steps >> 1), follower.VelZ);
        Assert.Equal(0, session.CallNative(0xD8, [0xFFFF, 0], task));
        Assert.Equal(0, session.CallNative(0xD8, [(ushort)follower.Slot, 99], task));
    }

    [Fact]
    public void ResetCircleFollowers_ClearsSpawnAndFillsSharedWords()
    {
        GameSession session = LoadLocation(75);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jester = Assert.Single(session.World.Objects, obj => obj.Actor == 421 && !obj.Removed);
        session.CallNative(0xAC, [(ushort)jester.Slot], task);
        for (int step = 0; step < CircleOrbit.FirstFollowerFrames; step++)
        {
            session.CallNative(0x8C, [0], task);
        }

        session.CallNative(0x31, [(ushort)session.World.Objects[^1].Slot], task);
        session.StoreState(0x1D53, CircleOrbit.ScriptPhaseSpeed, word: true);
        ushort circlePhase = session.CircleOrbit.CirclePhase;
        ushort heightPhase = session.CircleOrbit.CircleHeightPhase;
        ushort circleSpeed = session.CircleOrbit.CircleSpeed;
        int leaderSlot = session.CircleOrbit.LeaderSlot;
        Assert.NotEqual(0, session.CircleOrbit.FollowerIndex);
        Assert.NotEqual(CircleOrbit.FirstFollowerFrames, session.CircleOrbit.FollowerCountdown);
        Assert.NotEqual(CircleOrbit.SharedFill, session.CircleOrbit.OrbitPhases[0]);
        Assert.NotEqual(CircleOrbit.SharedFill, session.CircleOrbit.Followers[0]);

        session.CallNative(0x18, [], task);

        Assert.Equal(leaderSlot, session.CircleOrbit.LeaderSlot);
        Assert.Equal(circlePhase, session.CircleOrbit.CirclePhase);
        Assert.Equal(heightPhase, session.CircleOrbit.CircleHeightPhase);
        Assert.Equal(circleSpeed, session.CircleOrbit.CircleSpeed);
        Assert.Equal(CircleOrbit.ScriptPhaseSpeed, session.CircleOrbit.CirclePhaseSpeed);
        Assert.Equal(0, session.CircleOrbit.FollowerIndex);
        Assert.Equal(CircleOrbit.FirstFollowerFrames, session.CircleOrbit.FollowerCountdown);
        Assert.Equal(CircleOrbit.SharedFill, session.CircleLeaderAlive);
        Assert.Equal(CircleOrbit.SharedFill, session.LoadState(0x1D25, word: true));
        Assert.All(session.CircleOrbit.Followers, slot => Assert.Equal(CircleOrbit.SharedFill, slot));
        Assert.All(session.CircleOrbit.OrbitPhases, phase => Assert.Equal(CircleOrbit.SharedFill, phase));
    }

    [Fact]
    public void CirclePhaseSpeed_JesterSpiritWritesOrbitSpeed()
    {
        GameSession session = LoadLocation(75);
        Assert.Equal(0, session.LoadState(0x1D53, word: true));

        int frame = 0;
        while (session.CircleOrbit.CirclePhaseSpeed != CircleOrbit.ScriptPhaseSpeed && frame < 400)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
            frame++;
        }

        Assert.Equal(CircleOrbit.ScriptPhaseSpeed, session.CircleOrbit.CirclePhaseSpeed);
        Assert.Equal(CircleOrbit.ScriptPhaseSpeed, session.LoadState(0x1D53, word: true));
        ushort phaseAfterWrite = session.CircleOrbit.CirclePhase;

        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));

        Assert.Equal(
            (ushort)((phaseAfterWrite + CircleOrbit.ScriptPhaseSpeed) & CircleOrbit.PhaseMask),
            session.CircleOrbit.CirclePhase);
    }

    [Fact]
    public void KeywordLearn_InsertsDrakeIntoSortedList()
    {
        GameSession session = LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);
        session.State.Keywords.Learn(KeywordId.Hiring);

        session.CallNative(0x71, [(ushort)KeywordId.Drake], task);
        session.CallNative(0x71, [(ushort)KeywordId.Drake], task);

        Assert.Equal([KeywordId.Drake, KeywordId.Hiring], session.State.Keywords.Known);
        Assert.Equal(0xFFFF, session.CallNative(0x97, [(ushort)KeywordId.Drake], task));
    }

    [Fact]
    public void RestoreRunners_RefillsJakeHealthAndMagicPoints()
    {
        GameSession session = LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);
        ObjectPool.SetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord, 10);
        session.State.Inventory.SetMagicPoints(0, 0);
        session.State.Jake.Magic = 2;

        session.CallNative(0x20, [], task);

        Assert.Equal(session.State.Jake.MaxHealth, ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord));
        Assert.Equal(20, session.State.Inventory.MagicPoints[0]);
    }

    [Fact]
    public void StartNagaSwarm_CreatesTwelveKind77Members()
    {
        GameSession session = LoadLocation(153);
        PlacedObject naga = Assert.Single(session.World.Objects, obj => obj.Actor == 283 && !obj.Removed);
        ScriptTask task = session.StartScript(0, [], naga.Slot);

        session.CallNative(0x09, [(ushort)naga.Slot], task);

        Assert.Equal(naga.Slot, session.NagaSwarm.OriginSlot);
        Assert.Equal(naga.FineX, session.NagaSwarm.OriginFineX);
        Assert.Equal(naga.FineY, session.NagaSwarm.OriginFineY);
        Assert.Equal(naga.FineZ, session.NagaSwarm.OriginFineZ);
        Assert.Equal(naga.FineX, session.NagaSwarm.CopyFineX);
        Assert.Equal(naga.FineY, session.NagaSwarm.CopyFineY);
        Assert.Equal(naga.FineZ, session.NagaSwarm.CopyFineZ);
        Assert.Equal(0, session.NagaSwarm.TimerA);
        Assert.Equal(0, session.NagaSwarm.TimerB);
        Assert.Equal(0, session.NagaSwarm.TimerC);
        Assert.Equal(NagaSwarm.MemberCount, session.NagaSwarm.Members.Count);
        for (int i = 0; i < NagaSwarm.MemberCount; i++)
        {
            PlacedObject member = session.World.Objects[session.NagaSwarm.Members[i]];
            Assert.Equal(NagaSwarm.UnflaggedKind, member.Kind);
            Assert.Equal(NagaSwarm.MemberScripts[i], member.Script);
            Assert.Equal(NagaSwarm.SpawnCoarseX << 2, member.FineX);
            Assert.Equal(NagaSwarm.SpawnCoarseY << 2, member.FineY);
            Assert.Equal(NagaSwarm.SpawnCoarseZ << 2, member.FineZ);
        }

        Assert.Equal(
            NagaSwarm.MemberCount + 1,
            session.World.Objects.Count(obj => obj.Kind == NagaSwarm.UnflaggedKind && !obj.Removed));
    }

    [Theory]
    [InlineData(283, 77)]
    [InlineData(286, 77)]
    [InlineData(285, 223)]
    [InlineData(287, 223)]
    public void NagaScript_StartsSwarmOfItsOwnKindAroundItself(int actor, int kind)
    {
        LocationCatalog locations = GameAssets.Load().Locations;
        int header = Enumerable.Range(0, locations.Headers.Count)
            .Single(index => locations.Headers[index].Actors.Any(placed => placed.Actor == actor));
        int location = Enumerable.Range(0, locations.Entries.Count)
            .First(index => locations.Entries[index].HeaderIndex == header);
        GameSession session = LoadLocation(location);
        PlacedObject naga = Assert.Single(session.World.Objects, obj => obj.Actor == actor && !obj.Removed);

        for (int frame = 0; frame < 120 && session.NagaSwarm.OriginSlot < 0; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal(naga.Slot, session.NagaSwarm.OriginSlot);
        Assert.Equal(12, session.NagaSwarm.Members.Count);
        Assert.All(session.NagaSwarm.Members, slot => Assert.Equal(kind, session.World.Objects[slot].Kind));
    }

    [Fact]
    public void NagaSwarmAim_SetsGoalFromLocationPoint()
    {
        GameSession session = LoadLocation(153);
        PlacedObject naga = Assert.Single(session.World.Objects, obj => obj.Actor == 283 && !obj.Removed);
        ScriptTask task = session.StartScript(0, [], naga.Slot);
        session.CallNative(0x09, [(ushort)naga.Slot], task);

        session.CallNative(0xA9, [1, 0, 0, 0], task);

        Assert.Equal(436 << 2, session.NagaSwarm.CopyFineX);
        Assert.Equal(592 << 2, session.NagaSwarm.CopyFineY);
        Assert.Equal(64 << 2, session.NagaSwarm.CopyFineZ);
        Assert.Equal(naga.FineX, session.NagaSwarm.OriginFineX);
        Assert.Equal(naga.FineY, session.NagaSwarm.OriginFineY);
        Assert.Equal(naga.FineZ, session.NagaSwarm.OriginFineZ);
    }

    [Fact]
    public void NagaSwarmStep_PlacesMembersAndOriginFromWaveTable()
    {
        GameSession session = LoadLocation(153);
        PlacedObject naga = Assert.Single(session.World.Objects, obj => obj.Actor == 283 && !obj.Removed);
        ScriptTask task = session.StartScript(0, [], naga.Slot);
        session.CallNative(0x09, [(ushort)naga.Slot], task);
        session.CallNative(0xA9, [1, 0, 0, 0], task);
        int startX = session.NagaSwarm.OriginFineX;
        int startY = session.NagaSwarm.OriginFineY;
        int startZ = session.NagaSwarm.OriginFineZ;
        byte[] wave = GameAssets.Load().WaveTable;

        session.CallNative(0xA9, [0, 0, 0, 0], task);

        int expectedX = startX < (436 << 2) ? startX + 2 : startX - 2;
        int expectedY = startY < (592 << 2) ? startY + 2 : startY - 2;
        Assert.Equal(expectedX, session.NagaSwarm.OriginFineX);
        Assert.Equal(expectedY, session.NagaSwarm.OriginFineY);
        Assert.Equal(startZ, session.NagaSwarm.OriginFineZ);
        Assert.Equal(0x000A, session.NagaSwarm.TimerA);
        Assert.Equal(0x01F8, session.NagaSwarm.TimerB);
        int fineY = expectedY;
        ushort phaseA = 0x000A;
        ushort phaseB = 0x01F8;
        for (int i = 0; i < NagaSwarm.MemberCount; i++)
        {
            fineY -= NagaSwarm.PlaceYStep;
            PlacedObject member = session.World.Objects[session.NagaSwarm.Members[i]];
            Assert.Equal(expectedX, member.FineX);
            Assert.Equal(fineY, member.FineY);
            Assert.Equal(wave[phaseA] + wave[phaseB] + NagaSwarm.HeightBias, member.FineZ);
            phaseA = (ushort)((phaseA + NagaSwarm.PhaseAStep) & NagaSwarm.PhaseMask);
            phaseB = (ushort)((phaseB + NagaSwarm.PhaseBStep) & NagaSwarm.PhaseMask);
        }

        fineY -= NagaSwarm.PlaceYStep;
        Assert.Equal(expectedX, naga.FineX);
        Assert.Equal(fineY, naga.FineY);
        Assert.Equal(wave[phaseA] + wave[phaseB] + NagaSwarm.HeightBias, naga.FineZ);
    }

    [Fact]
    public void NagaSwarmSecondStep_RaisesOnlyTheFirstMemberByOne()
    {
        GameSession session = LoadLocation(153);
        PlacedObject naga = Assert.Single(session.World.Objects, obj => obj.Actor == 283 && !obj.Removed);
        ScriptTask task = session.StartScript(0, [], naga.Slot);
        session.CallNative(0x09, [(ushort)naga.Slot], task);

        session.CallNative(0xA9, [0, 0, 0, 0], task);
        session.CallNative(0xA9, [0, 0, 0, 0], task);

        Assert.Equal(362 + 1, session.World.Objects[session.NagaSwarm.Members[0]].FineZ);
        Assert.Equal(384, session.World.Objects[session.NagaSwarm.Members[1]].FineZ);
    }

    [Fact]
    public void NearestPartyMember_ReturnsClosestVisiblePartySlot()
    {
        GameSession session = LoadLocation(153);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jake = session.World.Objects[0];
        PlacedObject naga = Assert.Single(session.World.Objects, obj => obj.Actor == 283 && !obj.Removed);
        naga.OnScreen = true;
        jake.OnScreen = true;

        ushort nearest = session.CallNative(0x85, [(ushort)naga.Slot], task);

        Assert.Equal((ushort)jake.Slot, nearest);

        naga.OnScreen = false;
        Assert.Equal(0xFFFF, session.CallNative(0x85, [(ushort)naga.Slot], task));
    }

    [Fact]
    public void VelocityX_ReturnsSignedObjectVelocity()
    {
        GameSession session = LoadLocation(160);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject mage = Assert.Single(session.World.Objects, obj => obj.Actor == 383 && !obj.Removed);

        Assert.Equal(0, session.CallNative(0x44, [(ushort)mage.Slot], task));
        session.CallNative(0x79, [(ushort)mage.Slot, 0xFFFC, 3, 0], task);

        Assert.Equal(0xFFFC, session.CallNative(0x44, [(ushort)mage.Slot], task));
        Assert.Equal(0, session.CallNative(0x44, [0xFFFF], task));
    }

    [Fact]
    public void VelocityY_ReturnsSignedObjectVelocity()
    {
        GameSession session = LoadLocation(160);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject mage = Assert.Single(session.World.Objects, obj => obj.Actor == 383 && !obj.Removed);

        Assert.Equal(0, session.CallNative(0x46, [(ushort)mage.Slot], task));
        session.CallNative(0x79, [(ushort)mage.Slot, 0xFFFC, 3, 0], task);

        Assert.Equal(3, session.CallNative(0x46, [(ushort)mage.Slot], task));
        Assert.Equal(0, session.CallNative(0x46, [0xFFFF], task));
    }

    [Fact]
    public void HeldPad_ScriptStateReturnsHeldButtons()
    {
        GameSession session = LoadMorgue();
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        Assert.Equal(0, session.LoadState(0x01E6, word: true));

        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, HeldPad: 0x0080));
        Assert.Equal(0x0080, session.LoadState(0x01E6, word: true));
    }

    [Fact]
    public void FacingTowardPlayer_ReturnsUsaOctant()
    {
        GameSession session = LoadLocation(177);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject actor = session.World.Objects.First(obj => !obj.Removed && obj.Kind != ObjectPlacement.JakeKind);
        PlacedObject jake = session.World.Objects.First(obj => !obj.Removed && obj.Kind == ObjectPlacement.JakeKind);

        ushort facing = session.CallNative(0x29, [(ushort)actor.Slot], task);

        Assert.Equal(
            (ushort)CombatFacing.Toward(actor.FineX, actor.FineY, jake.FineX, jake.FineY),
            facing);
    }

    [Fact]
    public void Location177_IdleTick_DoesNotFaultNative()
    {
        GameSession session = LoadLocation(177);
        for (int frame = 0; frame < 5000; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
            if (session.LocationLoopEnded)
            {
                break;
            }
        }
    }

    [Fact]
    public void WearArmour_WritesSelectedRunnerRowAndPlayerArmour()
    {
        GameSession session = LoadLocation(181);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject armour = Assert.Single(session.World.Objects, obj => obj.Actor == 529 && !obj.Removed);
        PlacedObject jake = session.World.Objects.First(obj => !obj.Removed && obj.Kind == ObjectPlacement.JakeKind);
        session.StoreState(0x1F7C, 0, word: true);

        session.CallNative(0x34, [(ushort)armour.Slot, 0x23], task);

        Assert.Equal((ushort)armour.ActorOffset, session.State.Inventory.Rows[0].ArmorObject);
        Assert.Equal(0x23, session.State.Inventory.Rows[0].ArmorRating);
        Assert.Equal(0x23, jake.Armour);
    }

    [Fact]
    public void Location181_IdleTick_DoesNotFaultNative()
    {
        GameSession session = LoadLocation(181);
        for (int frame = 0; frame < 5000; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
            if (session.LocationLoopEnded)
            {
                break;
            }
        }
    }

    [Fact]
    public void ForgetKeyword_RemovesKnownIdAndReturnsWord()
    {
        GameSession session = LoadLocation(321);
        ScriptTask task = session.StartScript(0, [], 0);
        session.State.Keywords.Learn(KeywordId.Ghouls);

        Assert.Equal(0xFFFF, session.CallNative(0x8F, [(ushort)KeywordId.Ghouls], task));
        Assert.False(session.State.Keywords.Knows(KeywordId.Ghouls));
        Assert.Equal(0, session.CallNative(0x8F, [(ushort)KeywordId.Ghouls], task));
        Assert.Equal(0, session.CallNative(0x97, [(ushort)KeywordId.Ghouls], task));
    }

    [Fact]
    public void CortexBombStop_Native2A_WritesStoppedHours()
    {
        GameSession session = LoadLocation(346);
        ScriptTask task = session.StartScript(0, [], 0);
        session.State.Bomb.Start();
        ushort frames = session.State.Bomb.Frames;

        Assert.Equal(0, session.CallNative(0x2A, [], task));
        Assert.Equal(CortexBomb.StoppedHours, session.State.Bomb.Hours);
        Assert.Equal(frames, session.State.Bomb.Frames);
        Assert.True(session.State.Bomb.IsStopped);
        Assert.False(session.State.Bomb.BlocksSave);
    }

    [Fact]
    public void ScriptWordAnd_Native03_KeepsMaskedBits()
    {
        GameSession session = LoadLocation(461);
        ScriptTask task = session.StartScript(0, [], 0);
        session.State.Flags.SetScriptWord(0x24 >> 1, 7);

        Assert.Equal(0, session.CallNative(0x03, [0x24, 1], task));
        Assert.Equal(1, session.State.Flags.GetScriptWord(0x24 >> 1));

        Assert.Equal(0, session.CallNative(0x03, [0x24, 0], task));
        Assert.Equal(0, session.State.Flags.GetScriptWord(0x24 >> 1));
    }

    [Fact]
    public void SkillSoftware_ScriptState3C05_WritesLeadership()
    {
        GameSession session = LoadLocation(238);

        Assert.Equal(0, session.State.Jake.Leadership);
        Assert.Equal(0, session.LoadState(0x3C05, word: false));
        Assert.False(session.State.Jake.HasSkillsoft);

        session.StoreState(0x3C05, 1, word: false);
        Assert.Equal(1, session.State.Jake.Leadership);
        Assert.Equal(1, session.LoadState(0x3C05, word: false));
        Assert.True(session.State.Jake.HasSkillsoft);
    }

    [Fact]
    public void WiredReflexes_ScriptState3C19_ReadsAndWritesJakeFlag()
    {
        GameSession session = LoadLocation(238);

        Assert.False(session.State.Jake.WiredReflexes);
        Assert.Equal(0, session.LoadState(0x3C19, word: false));

        session.StoreState(0x3C19, 1, word: false);
        Assert.True(session.State.Jake.WiredReflexes);
        Assert.Equal(1, session.LoadState(0x3C19, word: false));

        session.StoreState(0x3C19, 0, word: false);
        Assert.False(session.State.Jake.WiredReflexes);
        Assert.Equal(0, session.LoadState(0x3C19, word: false));
    }

    [Fact]
    public void DermalArmor_ScriptState3C18_ReadsAndWritesJakeFlag()
    {
        GameSession session = LoadLocation(238);

        Assert.False(session.State.Jake.DermalArmor);
        Assert.Equal(0, session.LoadState(0x3C18, word: false));

        session.StoreState(0x3C18, 1, word: false);
        Assert.True(session.State.Jake.DermalArmor);
        Assert.Equal(1, session.LoadState(0x3C18, word: false));

        session.StoreState(0x3C18, 0, word: false);
        Assert.False(session.State.Jake.DermalArmor);
        Assert.Equal(0, session.LoadState(0x3C18, word: false));
    }

    [Fact]
    public void CortexBombStart_NativeC8_WritesTwentyNineHours()
    {
        GameSession session = LoadLocation(476);
        ScriptTask task = session.StartScript(0, [], 0);

        Assert.True(session.State.Bomb.IsStopped);
        Assert.Equal(0, session.CallNative(0xC8, [], task));
        Assert.Equal(CortexBomb.StartHours, session.State.Bomb.Hours);
        Assert.Equal(CortexBomb.FramesPerHour, session.State.Bomb.Frames);
        Assert.True(session.State.Bomb.IsRunning);
        Assert.True(session.State.Bomb.BlocksSave);
    }

    [Fact]
    public void Location346_IdleTick_DoesNotFaultNative()
    {
        GameSession session = LoadLocation(346);
        for (int frame = 0; frame < 5000; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
            if (session.LocationLoopEnded)
            {
                break;
            }
        }
    }

    [Fact]
    public void Location321_IdleTick_DoesNotFaultNative()
    {
        GameSession session = LoadLocation(321);
        for (int frame = 0; frame < 5000; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
            if (session.LocationLoopEnded)
            {
                break;
            }
        }
    }

    [Fact]
    public void Location290_IdleTick_DoesNotFaultNative()
    {
        GameSession session = LoadLocation(290);
        for (int frame = 0; frame < 5000; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
            if (session.LocationLoopEnded)
            {
                break;
            }
        }
    }

    [Fact]
    public void SignedHalf_HalvesPositiveAndNegativeWords()
    {
        GameSession session = LoadLocation(290);
        ScriptTask task = session.StartScript(0, [], 0);

        Assert.Equal(3, session.CallNative(0xB3, [6], task));
        Assert.Equal(0xFFFE, session.CallNative(0xB3, [0xFFFC], task));
        Assert.Equal(0xFFFF, session.CallNative(0xB3, [0xFFFF], task));
    }

    [Fact]
    public void VelocityZ_ReturnsSignedObjectVelocity()
    {
        GameSession session = LoadLocation(290);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject drake = Assert.Single(session.World.Objects, obj => obj.Actor == 748 && !obj.Removed);

        Assert.Equal(0, session.CallNative(0x47, [(ushort)drake.Slot], task));
        session.CallNative(0x79, [(ushort)drake.Slot, 0, 0, 0xFFFC], task);

        Assert.Equal(0xFFFC, session.CallNative(0x47, [(ushort)drake.Slot], task));
        Assert.Equal(0, session.CallNative(0x47, [0xFFFF], task));
    }

    [Fact]
    public void Mode0StraightMotion_WalksTowardTheTarget()
    {
        GameSession session = LoadLocation(239);
        ScriptTask task = DummyTask(session);
        PlacedObject ghoul = Assert.Single(session.World.Objects, obj => obj.Actor == 638 && !obj.Removed);
        PlacedObject jake = session.World.Objects.First(obj => !obj.Removed && obj.Kind == ObjectPlacement.JakeKind);
        Assert.NotEqual(jake.FineX, ghoul.FineX);

        int startX = ghoul.FineX;
        int startY = ghoul.FineY;
        session.CallNative(0x25, [(ushort)ghoul.Slot, (ushort)jake.Slot], task);

        Assert.Equal(startX, ghoul.FineX);
        Assert.Equal(startY, ghoul.FineY);
        Assert.True(ghoul.Motion);

        int startDistance = Math.Abs(jake.FineX - startX) + Math.Abs(jake.FineY - startY);
        WalkCloser(session, ghoul, () => Math.Abs(jake.FineX - ghoul.FineX) + Math.Abs(jake.FineY - ghoul.FineY), startDistance);

        ghoul.FineX = 0;
        session.CallNative(0x25, [(ushort)ghoul.Slot, 0xFFFF], task);
        Assert.Equal(0, ghoul.FineX);
    }

    [Fact]
    public void Location239_IdleTick_DoesNotFaultNative()
    {
        GameSession session = LoadLocation(239);
        for (int frame = 0; frame < 5000; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
            if (session.LocationLoopEnded)
            {
                break;
            }
        }
    }

    [Fact]
    public void LocationLoopWord_NativeD9_WritesFFFF()
    {
        GameSession session = LoadLocation(346);
        ScriptTask task = session.StartScript(0, [], 0);
        Assert.Equal(0, session.LoadState(0x1FF4, word: true));

        session.CallNative(0xD9, [], task);

        Assert.Equal(0xFFFF, session.LoadState(0x1FF4, word: true));
        Assert.True(session.LocationLoopEnded);
    }

    [Fact]
    public void LocationEndWord_Native11_WritesFFFF()
    {
        GameSession session = LoadLocation(237);
        ScriptTask task = session.StartScript(0, [], 0);
        Assert.Equal(0, session.LoadState(0x1FF6, word: true));

        session.CallNative(0x11, [], task);

        Assert.Equal(0xFFFF, session.LoadState(0x1FF6, word: true));
        Assert.True(session.LocationLoopEnded);
    }

    [Fact]
    public void Location237_IdleTick_DoesNotFaultNative()
    {
        GameSession session = LoadLocation(237);
        for (int frame = 0; frame < 5000; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
            if (session.LocationLoopEnded)
            {
                break;
            }
        }

        Assert.True(session.LocationLoopEnded);
        Assert.Equal(0xFFFF, session.LoadState(0x1FF6, word: true));
    }

    [Fact]
    public void SetActorRecordFlags_WritesActorTableRecordByte()
    {
        GameSession session = LoadLocation(189);
        ScriptTask task = session.StartScript(0, [], 0);
        const ushort secretaryOffset = 144 * 7;
        session.OrRecordFlags(271, 0x80);

        session.CallNative(0x60, [secretaryOffset, 0], task);

        Assert.Equal(0, ObjectPool.GetFlags(session.ObjectPoolBytes, 271));
        session.CallNative(0x60, [secretaryOffset, 0x41], task);
        Assert.Equal(0x41, ObjectPool.GetFlags(session.ObjectPoolBytes, 271));
        Assert.Equal(0x41, session.CallNative(0xBA, [secretaryOffset], task));
    }

    [Fact]
    public void Location189_IdleTick_DoesNotFaultNative()
    {
        GameSession session = LoadLocation(189);
        for (int frame = 0; frame < 5000; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
            if (session.LocationLoopEnded)
            {
                break;
            }
        }
    }

    [Fact]
    public void EquipWeapon_WritesSelectedRunnerRow()
    {
        GameSession session = LoadLocation(181);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject weapon = Assert.Single(session.World.Objects, obj => obj.Actor == 530 && !obj.Removed);
        session.StoreState(0x1F7C, 0, word: true);

        session.CallNative(0x23, [(ushort)weapon.Slot, 0, 0, 0], task);

        Assert.Equal((ushort)weapon.ActorOffset, session.State.Inventory.Rows[0].WeaponObject);
        Assert.Equal(0, session.State.Inventory.Rows[0].WeaponKind);
        Assert.Equal(0, session.State.Inventory.Rows[0].WeaponDamage);
        Assert.Equal(0, session.State.Inventory.Rows[0].WeaponRange);
    }

    [Fact]
    public void PlayerHitFrames_ScriptStateReturnsCount()
    {
        GameSession session = LoadLocation(176);
        Assert.Equal(0, session.LoadState(0x1D81, word: true));

        session.StoreState(0x1D81, 11, word: true);

        Assert.Equal(11, session.LoadState(0x1D81, word: true));
    }

    [Fact]
    public void Location176_IdleTick_DoesNotFaultNative()
    {
        GameSession session = LoadLocation(176);
        for (int frame = 0; frame < 5000; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
            if (session.LocationLoopEnded)
            {
                break;
            }
        }
    }

    [Fact]
    public void LocationLoopWord_StoresScriptWrite()
    {
        GameSession session = LoadLocation(171);
        Assert.Equal(0, session.LoadState(0x1FF4, word: true));

        session.StoreState(0x1FF4, 0xFFFF, word: true);

        Assert.Equal(0xFFFF, session.LoadState(0x1FF4, word: true));
        Assert.Equal(0xFFFF, session.LocationLoopWord);
        Assert.True(session.LocationLoopEnded);
    }

    [Fact]
    public void Location171_IdleTick_WritesLocationLoopWord()
    {
        GameSession session = LoadLocation(171);
        for (int frame = 0; frame < 1500; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
            if (session.LocationLoopEnded)
            {
                break;
            }
        }

        Assert.Equal(0xFFFF, session.LocationLoopWord);
        Assert.True(session.LocationLoopEnded);
    }

    [Fact]
    public void BrightnessFade_StartsFromNegatedArgument()
    {
        GameSession session = LoadLocation(171);
        ScriptTask task = session.StartScript(0, [], 0);

        session.CallNative(0x55, [4], task);

        Assert.Equal(-4, session.Fade.Step);
        Assert.Equal(12, session.Fade.Timer);
    }

    [Fact]
    public void Location160_IdleTick_DoesNotFaultNative()
    {
        GameSession session = LoadLocation(160);
        for (int frame = 0; frame < 5000; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal(160, session.World.LocationId);
        Assert.False(session.World.Objects[0].Removed);
    }

    [Fact]
    public void Location153_IdleTick_DoesNotFaultNative()
    {
        GameSession session = LoadLocation(153);
        for (int frame = 0; frame < 5000; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal(153, session.World.LocationId);
        Assert.False(session.World.Objects[0].Removed);
        Assert.Equal(ObjectPlacement.JakeKind, session.World.Objects[0].Kind);
    }

    [Fact]
    public void Location75_IdleTick_DoesNotFaultNative()
    {
        GameSession session = LoadLocation(75);
        for (int frame = 0; frame < 5000; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal(75, session.World.LocationId);
        Assert.False(session.World.Objects[0].Removed);
        Assert.Equal(ObjectPlacement.JakeKind, session.World.Objects[0].Kind);
        Assert.True(session.World.Objects.Count <= ObjectPlacement.SlotCount);
        Assert.All(session.World.Objects, obj => Assert.InRange(obj.Slot, 0, ObjectPlacement.SlotCount - 1));
    }

    [Fact]
    public void ObjectSlot_FreedCreate_ReusesSlotAndKeepsJake()
    {
        GameSession session = LoadLocation(75);
        ScriptTask task = session.StartScript(0, [], 0);
        ushort created = session.CallNative(0xA8, [235, 0x019B, 0x0293, 0x0065, 488], task);
        Assert.InRange(created, 1, ObjectPlacement.SlotCount - 1);
        int count = session.World.Objects.Count;

        session.CallNative(0xB8, [created], task);
        ushort reused = session.CallNative(0xA8, [235, 0x019B, 0x0293, 0x0065, 488], task);

        Assert.Equal(created, reused);
        Assert.Equal(count, session.World.Objects.Count);
        Assert.False(session.World.Objects[0].Removed);
        Assert.Equal(ObjectPlacement.JakeKind, session.World.Objects[0].Kind);
        Assert.Equal(235, session.World.Objects[reused].Kind);
        Assert.False(session.World.Objects[reused].Removed);
    }

    [Fact]
    public void Location31_IdleTick_DoesNotFaultNative()
    {
        GameSession session = LoadLocation(31);
        for (int frame = 0; frame < 200; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal(31, session.World.LocationId);
    }

    [Fact]
    public void MoveStraightToPlayer_WalksDoggieTowardJake()
    {
        GameSession session = LoadLocation(1);
        ScriptTask task = DummyTask(session);
        PlacedObject doggie = Assert.Single(session.World.Objects, obj => obj.Actor == 769 && !obj.Removed);
        PlacedObject jake = session.World.Objects[0];
        Assert.NotEqual(jake.FineX, doggie.FineX);

        int startX = doggie.FineX;
        int startY = doggie.FineY;
        session.CallNative(0x21, [(ushort)doggie.Slot], task);

        Assert.Equal(startX, doggie.FineX);
        Assert.Equal(startY, doggie.FineY);
        Assert.True(doggie.Motion);

        int startDistance = Math.Abs(jake.FineX - startX) + Math.Abs(jake.FineY - startY);
        WalkCloser(session, doggie, () => Math.Abs(jake.FineX - doggie.FineX) + Math.Abs(jake.FineY - doggie.FineY), startDistance);
    }

    [Fact]
    public void Location1_IdleTick_DoesNotFaultMoveNative()
    {
        GameSession session = LoadLocation(1);
        for (int frame = 0; frame < 800; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal(1, session.World.LocationId);
    }

    [Fact]
    public void AddActorCount_SlapPatch_CapsAtSix()
    {
        GameSession session = LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);
        const ushort slapPatchOffset = 132 * 7;

        session.CallNative(0x26, [slapPatchOffset, 1], task);
        Assert.Equal(1, ObjectPool.GetCount(session.ObjectPoolBytes, 28));

        session.CallNative(0x26, [slapPatchOffset, 9], task);
        Assert.Equal(6, ObjectPool.GetCount(session.ObjectPoolBytes, 28));
    }

    [Fact]
    public void ProgressByte_NewGame_ReturnsOne()
    {
        GameSession session = LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);

        Assert.Equal(1, session.CallNative(0xD4, [], task));
        session.State.Flags.RaiseProgress(2);
        Assert.Equal(2, session.CallNative(0xD4, [], task));
    }

    [Fact]
    public void Location17_IdleTick_DoesNotFaultProgressNative()
    {
        GameSession session = LoadLocation(17);
        for (int frame = 0; frame < 200; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal(17, session.World.LocationId);
    }

    [Fact]
    public void CloseNotices_NativeA6_ClearsOpenWindows()
    {
        GameSession session = LoadLocation(380);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject gunCase = Assert.Single(session.World.Objects, obj => obj.Actor == 586 && !obj.Removed);
        session.CallNative(0xC7, [2, 2, 12, 3, 0, 0, 60], task);
        Assert.NotEmpty(session.Notices);

        session.CallNative(0xA6, [], task);

        Assert.Empty(session.Notices);
        Assert.Null(session.Notice);
        Assert.False(gunCase.Removed);
    }

    [Fact]
    public void ActorRecordHolder_GunCase_ReturnsShopOrJake()
    {
        GameSession session = LoadLocation(380);
        ScriptTask task = session.StartScript(0, [], 0);
        const ushort gunCaseOffset = 586 * 7;

        Assert.Equal(ObjectPool.GetHolder(session.ObjectPoolBytes, 507), session.CallNative(0xCC, [gunCaseOffset], task));
        session.CallNative(0x74, [gunCaseOffset, GameSession.JakeObjectNumber], task);
        Assert.Equal(GameSession.JakeObjectNumber, session.CallNative(0xCC, [gunCaseOffset], task));
    }

    [Theory]
    [InlineData(0x74)]
    [InlineData(0x6F)]
    public void SetHolder_LeavesTheObjectInTheRoom(byte native)
    {
        GameSession session = LoadLocation(380);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject gunCase = Assert.Single(session.World.Objects, obj => obj.Actor == 586 && !obj.Removed);
        ushort target = native == 0x74 ? (ushort)gunCase.ActorOffset : (ushort)gunCase.Slot;

        session.CallNative(native, [target, 0x08B2], task);

        Assert.Equal(0x08B2, ObjectPool.GetHolder(session.ObjectPoolBytes, 507));
        Assert.False(gunCase.Removed);
    }

    [Theory]
    [InlineData(2, 1, 0)]
    [InlineData(1, 0, 0xFFFF)]
    [InlineData(0, 0xFF, 0)]
    public void DecrementCount_ReportsOnlyTheStepToZero(byte count, byte left, int result)
    {
        GameSession session = LoadLocation(380);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject gunCase = Assert.Single(session.World.Objects, obj => obj.Actor == 586 && !obj.Removed);
        session.CallNative(0x9F, [(ushort)gunCase.Slot, count], task);

        Assert.Equal(result, session.CallNative(0x2B, [(ushort)gunCase.Slot], task));
        Assert.Equal(left, ObjectPool.GetCount(session.ObjectPoolBytes, 507));
    }

    [Fact]
    public void CreatedObject_HasNoActorNoRecordAndNoBox()
    {
        GameSession session = LoadLocation(380);
        ScriptTask task = session.StartScript(0, [], 0);

        ushort slot = session.CallNative(0xA8, [223, 100, 100, 100, 0xFFFF], task);

        Assert.Equal(0xFFFF, session.CallNative(0xCB, [slot], task));
        Assert.Equal(0xFFFF, session.CallNative(0x2B, [slot], task));
        Assert.Equal(default, session.World.Objects[slot].Box);
    }

    [Fact]
    public void ObjectFlags_HoldTheBlockedAndOnScreenBits()
    {
        GameSession session = LoadLocation(1);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject doggie = Assert.Single(session.World.Objects, obj => obj.Actor == 769 && !obj.Removed);
        ushort slot = (ushort)doggie.Slot;
        doggie.Blocked = true;
        doggie.OnScreen = true;

        Assert.Equal(0x000C, session.CallNative(0x92, [slot], task) & 0x000C);
        session.CallNative(0x2C, [slot, 0xFFF7], task);
        Assert.False(doggie.Blocked);
        Assert.True(doggie.OnScreen);
        session.CallNative(0x3F, [slot, 0], task);
        Assert.Equal(0, session.CallNative(0x92, [slot], task));
        Assert.False(doggie.OnScreen);
        session.CallNative(0xCE, [slot, 0x0008], task);
        Assert.Equal(0x0008, session.CallNative(0x92, [slot], task));
    }

    [Fact]
    public void ActorRecordCount_GunCase_ReturnsPoolByte()
    {
        GameSession session = LoadLocation(380);
        ScriptTask task = session.StartScript(0, [], 0);
        const ushort gunCaseOffset = 586 * 7;
        byte count = ObjectPool.GetCount(session.ObjectPoolBytes, 507);

        Assert.Equal(count, session.CallNative(0xC6, [gunCaseOffset], task));
        session.CallNative(0x26, [gunCaseOffset, 1], task);
        Assert.Equal(ObjectPool.GetCount(session.ObjectPoolBytes, 507), session.CallNative(0xC6, [gunCaseOffset], task));
    }

    [Fact]
    public void GunCase_Examine_DoesNotFaultCloseNoticeNative()
    {
        GameSession session = LoadLocation(380);
        for (int frame = 0; frame < 40; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        PlacedObject gunCase = Assert.Single(session.World.Objects, obj => obj.Actor == 586 && !obj.Removed);
        session.World.StandNear(gunCase);
        for (int frame = 0; frame < 8; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        gunCase = Assert.Single(session.World.Objects, obj => obj.Actor == 586 && !obj.Removed);
        (int pixelX, int pixelY) = FindHitPixel(session.World, gunCase.Actor);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, pixelX, pixelY, true), false, false, 0));
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, pixelX, pixelY, false, true), false, false, 0));
        ActionMenuUi menu = Assert.IsType<ActionMenuUi>(session.Menu);
        int index = menu.Choices.ToList().FindIndex(choice => choice.Action == ActionId.Examine);
        Assert.True(index >= 0);
        if (index != menu.Selection)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, index - menu.Selection));
        }

        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, true, false, 0));
        for (int frame = 0; frame < 80; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.False(gunCase.Removed);
    }

    [Fact]
    public void GunCase_Buy_SpendsThreeThousandAndGivesViper()
    {
        GameSession session = LoadLocation(380);
        session.State.Inventory.AddNuyen(5000);
        for (int frame = 0; frame < 40; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        PlacedObject gunCase = Assert.Single(session.World.Objects, obj => obj.Actor == 586 && !obj.Removed);
        session.World.StandNear(gunCase);
        for (int frame = 0; frame < 8; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        gunCase = Assert.Single(session.World.Objects, obj => obj.Actor == 586 && !obj.Removed);
        (int pixelX, int pixelY) = FindHitPixel(session.World, gunCase.Actor);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, pixelX, pixelY, true), false, false, 0));
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, pixelX, pixelY, false, true), false, false, 0));
        ActionMenuUi menu = Assert.IsType<ActionMenuUi>(session.Menu);
        int index = menu.Choices.ToList().FindIndex(choice => choice.Action == ActionId.Buy);
        Assert.True(index >= 0);
        if (index != menu.Selection)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, index - menu.Selection));
        }

        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, true, false, 0));
        for (int frame = 0; frame < 40 && session.ChoiceMenu is null; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal("yesno", session.ChoiceMenu?.Kind);
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, true, false, 0));
        for (int frame = 0; frame < 80; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal(2000u, session.State.Inventory.Nuyen);
        Assert.Equal(GameSession.JakeObjectNumber, ObjectPool.GetHolder(session.ObjectPoolBytes, 514));
        Assert.False(gunCase.Removed);
        GameAssets assets = GameAssets.Load();
        IReadOnlyList<InventoryChoice> weapons = InventoryList.Build(
            InventoryClass.Weapon,
            assets.Actors.Select(actor => new ActorDefinition(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script)).ToArray(),
            assets.Kinds.Select(kind => new KindDefinition(
                kind.Index,
                kind.Name,
                kind.Flags,
                new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight))).ToArray(),
            session.ObjectPoolBytes,
            session.State.Flags.Progress,
            InventoryList.JakeObjectNumber,
            assets.Lines);
        Assert.Contains(weapons, weapon => weapon.Label.Contains("Viper", StringComparison.Ordinal));
    }

    [Fact]
    public void ResetObject_DropsActionAndBoxButKeepsVelocity()
    {
        GameSession session = LoadLocation(1);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject doggie = Assert.Single(session.World.Objects, obj => obj.Actor == 769 && !obj.Removed);
        doggie.VelX = 3;
        doggie.VelY = -2;
        doggie.VelZ = 1;
        doggie.Motion = true;
        session.CallNative(0xD0, [(ushort)doggie.Slot, 2], task);
        doggie.Box = new HitBox(-8, 8, -8, 8, 32);

        session.CallNative(0xAE, [(ushort)doggie.Slot], task);

        Assert.Equal((3, -2, 1), (doggie.VelX, doggie.VelY, doggie.VelZ));
        Assert.Equal(default, doggie.Box);
        Assert.False(doggie.ActionActive);
        Assert.False(doggie.Motion);
        Assert.Equal(0, doggie.Action);
        Assert.False(doggie.Removed);
    }

    [Fact]
    public void CoarsePosition_MissingSlot_ReturnsZero()
    {
        GameSession session = LoadLocation(192);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jake = session.World.Objects[0];

        Assert.Equal(0, session.CallNative(0x4F, [0xFFFF], task));
        Assert.Equal(0, session.CallNative(0x50, [0xFFFF], task));
        Assert.Equal(0, session.CallNative(0x51, [0xFFFF], task));
        Assert.Equal((ushort)(jake.FineX >> 2), session.CallNative(0x4F, [(ushort)jake.Slot], task));
        Assert.Equal((ushort)(jake.FineY >> 2), session.CallNative(0x50, [(ushort)jake.Slot], task));
        Assert.Equal((ushort)(jake.FineZ >> 2), session.CallNative(0x51, [(ushort)jake.Slot], task));
    }

    [Fact]
    public void DistanceBetween_GangAndJake_IsChebyshevCoarse()
    {
        GameSession session = LoadLocation(192);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jake = session.World.Objects[0];
        PlacedObject gang = Assert.Single(session.World.Objects, obj => obj.Actor == 675 && !obj.Removed);
        int dx = Math.Abs(gang.FineX - jake.FineX);
        int dy = Math.Abs(gang.FineY - jake.FineY);

        ushort distance = session.CallNative(0x91, [(ushort)gang.Slot, (ushort)jake.Slot], task);

        Assert.Equal((ushort)(Math.Max(dx, dy) >> 2), distance);
        Assert.True(distance > 40);
    }

    [Fact]
    public void DistanceBetween_NoObject_MeasuresFromTheRoomsCorner()
    {
        GameSession session = LoadLocation(197);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject dude = Assert.Single(session.World.Objects, obj => obj.Actor == 564);
        dude.FineX = 370 << 2;
        dude.FineY = 240 << 2;

        Assert.Equal(370, session.CallNative(0x91, [(ushort)dude.Slot, 0xFFFF], task));
        Assert.Equal(370, session.CallNative(0x91, [0xFFFF, (ushort)dude.Slot], task));
        Assert.Equal(0, session.CallNative(0x91, [0xFFFF, 0xFFFF], task));
    }

    [Fact]
    public void RaiseFineZ_AddsFourTimesTheAmount()
    {
        GameSession session = LoadLocation(192);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jake = session.World.Objects[0];
        int z = jake.FineZ;

        session.CallNative(0x9B, [(ushort)jake.Slot, 0x20], task);
        session.CallNative(0x9B, [0xFFFF, 1], task);

        Assert.Equal(z + 128, jake.FineZ);
    }

    [Fact]
    public void LeapTowardObject_ReturnsStepsAndPushesUp()
    {
        GameSession session = LoadLocation(192);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jake = session.World.Objects[0];
        PlacedObject gang = Assert.Single(session.World.Objects, obj => obj.Actor == 675 && !obj.Removed);
        int dx = jake.FineX - gang.FineX;
        int dy = jake.FineY - gang.FineY;
        int dz = jake.FineZ - gang.FineZ;
        int steps = (Math.Abs(dx) + Math.Abs(dy) + Math.Abs(dz)) >> 4;
        if (steps == 0)
        {
            steps = 1;
        }

        ushort result = session.CallNative(0x62, [(ushort)gang.Slot, (ushort)jake.Slot], task);

        Assert.Equal(dy / steps, gang.VelY);
        Assert.Equal(dx / steps, gang.VelX);
        Assert.Equal(dz / steps + (steps >> 1), gang.VelZ);
        Assert.Equal((ushort)steps, result);
        Assert.Equal(0, session.CallNative(0x62, [0xFFFF, (ushort)jake.Slot], task));
    }

    [Fact]
    public void FlightTowardObject_TakesOneStepPerThirtyTwoUnits()
    {
        GameSession session = LoadLocation(192);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jake = session.World.Objects[0];
        PlacedObject gang = Assert.Single(session.World.Objects, obj => obj.Actor == 675 && !obj.Removed);
        (jake.FineX, jake.FineY, jake.FineZ) = (1000, 1000, 256);
        (gang.FineX, gang.FineY, gang.FineZ) = (1200, 880, 256);

        Assert.Equal(10, session.CallNative(0x73, [(ushort)gang.Slot, (ushort)jake.Slot], task));

        Assert.Equal((-20, 12, 0), (gang.VelX, gang.VelY, gang.VelZ));
    }

    [Fact]
    public void Location192_PeepholeFight_NoTargetDoesNotFault()
    {
        GameSession session = LoadLocation(192);
        byte health = ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord);

        for (int frame = 0; frame < 400; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal(192, session.World.LocationId);
        Assert.Equal(health, ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord));
    }

    [Fact]
    public void MoveStraightToPoint_WalksTowardFineXY()
    {
        GameSession session = LoadLocation(194);
        ScriptTask task = DummyTask(session);
        PlacedObject man = Assert.Single(session.World.Objects, obj => obj.Actor == 1016 && !obj.Removed);
        int z = man.FineZ;

        int startX = man.FineX;
        int startY = man.FineY;
        session.CallNative(0x2F, [(ushort)man.Slot, 120, 80], task);

        Assert.Equal(startX, man.FineX);
        Assert.Equal(startY, man.FineY);
        Assert.Equal(z, man.FineZ);
        Assert.True(man.Motion);

        Assert.IsType<ScriptTask>(session.ObjectTask(man.Slot)).Ended = true;
        int startDistance = Math.Abs(480 - startX) + Math.Abs(320 - startY);
        WalkCloser(session, man, () => Math.Abs(480 - man.FineX) + Math.Abs(320 - man.FineY), startDistance);
        Assert.Equal(z, man.FineZ);

        session.CallNative(0x2F, [(ushort)man.Slot, 0x4000, 0xFFFF], task);
        Assert.True(man.Motion);
        Assert.Equal(0, man.DestFineX);
        Assert.Equal(0xFFFC, man.DestFineY);
    }

    [Fact]
    public void SetObjectFlags_ReplacesTheFlagWord()
    {
        GameSession session = LoadLocation(185);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject prop = Assert.Single(session.World.Objects, obj => obj.Actor == 1156 && !obj.Removed);
        prop.Flags = 0x0140;

        session.CallNative(0x3F, [(ushort)prop.Slot, 0], task);
        Assert.Equal(0, prop.Flags);
        Assert.False(prop.NoTarget);
        Assert.False(prop.Halted);

        session.CallNative(0x3F, [(ushort)prop.Slot, 0x1400], task);
        Assert.Equal(0x1400, prop.Flags);
        Assert.True(prop.NoTarget);
        Assert.True(prop.Halted);
    }

    [Fact]
    public void MoveStraightToObject_WalksTowardTheTarget()
    {
        GameSession session = LoadLocation(295);
        ScriptTask task = DummyTask(session);
        PlacedObject rat = Assert.Single(session.World.Objects, obj => obj.Actor == 625 && !obj.Removed);
        PlacedObject jake = session.World.Objects[0];
        Assert.NotEqual(jake.FineX, rat.FineX);

        int startX = rat.FineX;
        session.CallNative(0xB0, [(ushort)rat.Slot, (ushort)jake.Slot], task);

        Assert.Equal(startX, rat.FineX);
        Assert.True(rat.Motion);

        int startDistance = Math.Abs(jake.FineX - rat.FineX) + Math.Abs(jake.FineY - rat.FineY);
        WalkCloser(session, rat, () => Math.Abs(jake.FineX - rat.FineX) + Math.Abs(jake.FineY - rat.FineY), startDistance);

        rat.FineX = 0;
        session.CallNative(0xB0, [(ushort)rat.Slot, 0xFFFF], task);
        Assert.Equal(0, rat.FineX);
    }

    [Fact]
    public void MoveTowardPlayer_WalksTowardJake()
    {
        GameSession session = LoadLocation(295);
        ScriptTask task = DummyTask(session);
        PlacedObject rat = Assert.Single(session.World.Objects, obj => obj.Actor == 625 && !obj.Removed);
        PlacedObject jake = session.World.Objects[0];

        int startX = rat.FineX;
        session.CallNative(0xAD, [(ushort)rat.Slot], task);

        Assert.Equal(startX, rat.FineX);
        Assert.True(rat.Motion);

        int startDistance = Math.Abs(jake.FineX - startX) + Math.Abs(jake.FineY - rat.FineY);
        WalkCloser(session, rat, () => Math.Abs(jake.FineX - rat.FineX) + Math.Abs(jake.FineY - rat.FineY), startDistance);
    }

    [Fact]
    public void Location185_PropScript_DoesNotFault()
    {
        GameSession session = LoadLocation(185);
        for (int frame = 0; frame < 40; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        PlacedObject prop = Assert.Single(session.World.Objects, obj => obj.Actor == 1156 && !obj.Removed);
        Assert.Equal(0, prop.Flags & ~(ObjectDepth.SceneryBehindFlag | ObjectDepth.FrontFlag));
        Assert.Equal(185, session.World.LocationId);
    }

    [Fact]
    public void Location295_RatChase_DoesNotFault()
    {
        GameSession session = LoadLocation(295);
        for (int frame = 0; frame < 200; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal(295, session.World.LocationId);
        Assert.Contains(session.World.Objects, obj => obj.Actor == 625);
    }

    [Fact]
    public void PanSongLevelToObject_SetsSongVolume()
    {
        GameSession session = LoadLocation(8);
        ScriptTask task = session.StartScript(0, [], 0);
        session.TakeAudioCues();

        session.CallNative(0x52, [0xFFFF, 0xFF], task);

        AudioCue cue = Assert.Single(session.TakeAudioCues());
        Assert.Equal(AudioCueKind.SongVolume, cue.Kind);
        Assert.Equal(SoundPan.Pack(0x3E, 0x3F), cue.Id);

        PlacedObject maria = Assert.Single(session.World.Objects, obj => obj.Actor == 348 && !obj.Removed);
        session.CallNative(0x52, [(ushort)maria.Slot, 0xFF], task);
        cue = Assert.Single(session.TakeAudioCues());
        int pan = SoundPan.PanFromObject(maria.FineX, maria.FineY, session.World.Camera.X);
        (int left, int right) = SoundPan.Volumes(0xFF, pan);
        Assert.Equal(SoundPan.Pack(left, right), cue.Id);
    }

    [Fact]
    public void StartPathSwarm_CreatesFourFlaggedDrakes()
    {
        GameSession session = LoadLocation(29);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject drake = Assert.Single(session.World.Objects, obj => obj.Actor == 747 && !obj.Removed);

        session.CallNative(0x77, [(ushort)(drake.Slot | 0x80)], task);

        Assert.Equal(drake.Slot, session.PathSwarm.OriginSlot);
        Assert.Equal(PathSwarm.MemberCount, session.PathSwarm.Members.Count);
        foreach (int slot in session.PathSwarm.Members)
        {
            PlacedObject member = session.World.Objects[slot];
            Assert.Equal(PathSwarm.FlaggedKind, member.Kind);
            Assert.Equal(PathSwarm.MemberScript, member.Script);
            Assert.Equal(drake.FineX, member.FineX);
            Assert.Equal(drake.FineY, member.FineY);
            Assert.Equal(drake.FineZ, member.FineZ);
        }

        Assert.Equal(PathSwarm.InitialGoal, session.PathSwarm.PathStartXyGoal);
        Assert.Equal(PathSwarm.InitialGoal, session.PathSwarm.PathSpeedXyGoal);
        Assert.Equal(0, session.PathSwarm.PathStartXy);
        Assert.Equal(5, session.World.Objects.Count(obj => obj.Kind == PathSwarm.FlaggedKind && !obj.Removed));
    }

    [Fact]
    public void SetPathStartXyGoal_WritesMaskedEvenIndex()
    {
        GameSession session = LoadLocation(29);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject drake = Assert.Single(session.World.Objects, obj => obj.Actor == 747 && !obj.Removed);
        session.CallNative(0x77, [(ushort)(drake.Slot | 0x80)], task);

        session.CallNative(0xA1, [0x0140], task);
        Assert.Equal(0x0140, session.PathSwarm.PathStartXyGoal);

        session.CallNative(0xA1, [0x0141], task);
        Assert.Equal(0x0140, session.PathSwarm.PathStartXyGoal);

        session.CallNative(0xA1, [0x03FF], task);
        Assert.Equal(0x01FE, session.PathSwarm.PathStartXyGoal);
    }

    [Fact]
    public void SetPathSpeedXyGoal_WritesMaskedEvenIndex()
    {
        GameSession session = LoadLocation(29);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject drake = Assert.Single(session.World.Objects, obj => obj.Actor == 747 && !obj.Removed);
        session.CallNative(0x77, [(ushort)(drake.Slot | 0x80)], task);

        session.CallNative(0xBD, [0x40], task);
        Assert.Equal(0x40, session.PathSwarm.PathSpeedXyGoal);

        session.CallNative(0xBD, [0x41], task);
        Assert.Equal(0x40, session.PathSwarm.PathSpeedXyGoal);
    }

    [Fact]
    public void SetPathHeightGoals_WriteMaskedEvenIndex()
    {
        GameSession session = LoadLocation(29);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject drake = Assert.Single(session.World.Objects, obj => obj.Actor == 747 && !obj.Removed);
        session.CallNative(0x77, [(ushort)(drake.Slot | 0x80)], task);

        session.CallNative(0x05, [0x0180], task);
        session.CallNative(0x16, [0x0181], task);

        Assert.Equal(0x0180, session.PathSwarm.PathStartHeightGoal);
        Assert.Equal(0x0180, session.PathSwarm.PathSpeedHeightGoal);
    }

    [Fact]
    public void MovePathSwarm_PlacesMembersAndOriginFromWaveTable()
    {
        GameSession session = LoadLocation(29);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject drake = Assert.Single(session.World.Objects, obj => obj.Actor == 747 && !obj.Removed);
        int originX = drake.FineX;
        int originY = drake.FineY;
        int originZ = drake.FineZ;
        session.CallNative(0x77, [(ushort)(drake.Slot | 0x80)], task);
        session.CallNative(0xA1, [0x0140], task);
        session.CallNative(0xBD, [0x40], task);
        session.CallNative(0x05, [0x0180], task);
        session.CallNative(0x16, [0x0180], task);

        session.CallNative(0x1E, [(ushort)drake.Slot], task);

        Assert.Equal(2, session.PathSwarm.PathStartXy);
        Assert.Equal(2, session.PathSwarm.PathSpeedXy);
        Assert.Equal(2, session.PathSwarm.PathStartHeight);
        Assert.Equal(2, session.PathSwarm.PathSpeedHeight);
        Assert.True(
            drake.FineX != originX || drake.FineY != originY || drake.FineZ != originZ);
        foreach (int slot in session.PathSwarm.Members)
        {
            PlacedObject member = session.World.Objects[slot];
            Assert.False(member.Removed);
        }
    }

    [Fact]
    public void Location29_DrakePathSwarm_DoesNotFault()
    {
        GameSession session = LoadLocation(29);
        for (int frame = 0; frame < 40; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal(29, session.World.LocationId);
        Assert.Equal(0x0140, session.PathSwarm.PathStartXyGoal);
        Assert.Equal(0x40, session.PathSwarm.PathSpeedXyGoal);
        Assert.Equal(0x0180, session.PathSwarm.PathStartHeightGoal);
        Assert.Equal(0x0180, session.PathSwarm.PathSpeedHeightGoal);
        Assert.Equal(PathSwarm.MemberCount, session.PathSwarm.Members.Count);
        Assert.Equal(5, session.World.Objects.Count(obj => obj.Kind == PathSwarm.FlaggedKind && !obj.Removed));
    }

    [Fact]
    public void Location29_DrakePathSwarm_FinishesTwoHundredFrameLoop()
    {
        GameSession session = LoadLocation(29);
        for (int frame = 0; frame < 250; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal(29, session.World.LocationId);
        Assert.Equal(5, session.World.Objects.Count(obj => obj.Kind == PathSwarm.FlaggedKind && !obj.Removed));
    }

    [Fact]
    public void Location8_MariaSongPan_DoesNotFault()
    {
        GameSession session = LoadLocation(8);
        for (int frame = 0; frame < 40; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal(8, session.World.LocationId);
        Assert.Contains(session.World.Objects, obj => obj.Actor == 348 && !obj.Removed);
        Assert.Contains(session.TakeAudioCues(), cue => cue.Kind == AudioCueKind.SongVolume);
    }

    [Fact]
    public void Location194_BusyManWander_DoesNotFault()
    {
        GameSession session = LoadLocation(194);
        for (int frame = 0; frame < 200; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        Assert.Equal(194, session.World.LocationId);
        Assert.Contains(session.World.Objects, obj => obj.Actor == 1016 && !obj.Removed);
    }

    [Fact]
    public void StraightMoveToPoint_WalksUntilArrived()
    {
        GameSession session = LoadLocation(1);
        ScriptTask task = DummyTask(session);
        PlacedObject doggie = Assert.Single(session.World.Objects, obj => obj.Actor == 769 && !obj.Removed);
        int startX = doggie.FineX;
        int startY = doggie.FineY;

        Assert.IsType<ScriptTask>(session.ObjectTask(doggie.Slot)).Ended = true;
        session.CallNative(0x80, [(ushort)doggie.Slot, 12], task);

        Assert.Equal(startX, doggie.FineX);
        Assert.Equal(startY, doggie.FineY);
        Assert.True(doggie.Motion);

        session.Tick(Idle());
        Assert.True(doggie.FineX != startX || doggie.FineY != startY);
        Assert.True(doggie.Motion);
        Assert.True(Math.Abs((500 << 2) - doggie.FineX) + Math.Abs((469 << 2) - doggie.FineY) >= 16);
    }

    [Fact]
    public void MoveToPoint_WalksUntilArrived()
    {
        GameSession session = LoadLocation(1);
        ScriptTask task = DummyTask(session);
        PlacedObject doggie = Assert.Single(session.World.Objects, obj => obj.Actor == 769 && !obj.Removed);
        int startX = doggie.FineX;
        int startY = doggie.FineY;

        Assert.IsType<ScriptTask>(session.ObjectTask(doggie.Slot)).Ended = true;
        session.CallNative(0x1D, [(ushort)doggie.Slot, 12], task);

        Assert.Equal(startX, doggie.FineX);
        Assert.Equal(startY, doggie.FineY);
        Assert.True(doggie.Motion);

        for (int frame = 0; frame < 8; frame++)
        {
            session.Tick(Idle());
        }

        Assert.True(doggie.FineX != startX || doggie.FineY != startY);
        Assert.True(Math.Abs((500 << 2) - doggie.FineX) + Math.Abs((469 << 2) - doggie.FineY) >= 16);
    }

    [Fact]
    public void ArrivedWait_CompletesWhenActorArrives()
    {
        GameSession session = LoadLocation(194);
        ScriptTask dummy = DummyTask(session);
        PlacedObject man = Assert.Single(session.World.Objects, obj => obj.Actor == 1016 && !obj.Removed);
        ScriptTask task = Assert.IsType<ScriptTask>(session.ObjectTask(man.Slot));
        task.Ended = true;
        ushort destX = (ushort)((man.FineX >> 2) + 12);
        ushort destY = (ushort)(man.FineY >> 2);

        session.CallNative(0x2F, [(ushort)man.Slot, destX, destY], dummy);
        session.CallNative(0x9E, [GameSession.ArrivedEvent, 0], task);
        task.Waiting = true;
        task.WaitMask = GameSession.ArrivedEvent;
        task.WaitFrames = 0;
        task.WaitEvents = 0;

        session.Tick(Idle());
        Assert.Equal(GameSession.ArrivedEvent, task.WaitMask);
        Assert.True(task.Waiting);
        Assert.True(man.Motion);

        bool completed = false;
        for (int frame = 0; frame < 800; frame++)
        {
            session.Tick(Idle());
            if (!task.Waiting || task.WaitMask != GameSession.ArrivedEvent)
            {
                completed = true;
                break;
            }
        }

        Assert.True(completed, $"Busy Man wait stayed on mask {task.WaitMask} motion={man.Motion} pos=({man.FineX},{man.FineY}) dest=({man.DestFineX},{man.DestFineY}).");
        Assert.False(man.Motion);
    }

    [Fact]
    public void AnimationEndWait_CompletesWhenActionFinishes()
    {
        GameSession session = LoadMorgue();
        for (int frame = 0; frame < 2200; frame++)
        {
            session.Tick(Idle());
        }

        PlacedObject fridge = Assert.Single(session.World.Objects, obj => obj.Actor == 688 && !obj.Removed);
        ContentCompletionTests.WalkIntoReach(session, fridge);
        for (int frame = 0; frame < 16; frame++)
        {
            session.Tick(Idle());
        }

        (int pixelX, int pixelY) = FindHitPixel(session.World, fridge.Actor);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, pixelX, pixelY, true), false, false, 0));
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, pixelX, pixelY, false, true), false, false, 0));
        ActionMenuUi menu = Assert.IsType<ActionMenuUi>(session.Menu);
        int index = menu.Choices.ToList().FindIndex(choice => choice.Action == ActionId.Open);
        Assert.True(index >= 0);
        if (index != menu.Selection)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, index - menu.Selection));
        }

        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, true, false, 0));

        bool sawAnimationWait = false;
        for (int frame = 0; frame < 120; frame++)
        {
            session.Tick(Idle());
            ushort mask = session.ActorWaitMask(688);
            if (mask == GameSession.AnimationEvent)
            {
                sawAnimationWait = true;
            }
            else if (sawAnimationWait)
            {
                break;
            }
        }

        Assert.True(sawAnimationWait);
        Assert.NotEqual(GameSession.AnimationEvent, session.ActorWaitMask(688));
    }

    private static ScriptTask DummyTask(GameSession session)
    {
        ScriptTask task = session.StartScript(0, [], 0);
        task.Ended = true;
        return task;
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);

    private static void WalkCloser(GameSession session, PlacedObject mover, Func<int> distance, int startDistance)
    {
        for (int frame = 0; frame < 200; frame++)
        {
            session.Tick(Idle());
            if (distance() < startDistance)
            {
                return;
            }
        }

        throw new InvalidOperationException($"Actor {mover.Actor} did not walk closer.");
    }

    internal static GameSession LoadMorgue() => LoadLocation(GameState.NewGameLocationId);

    internal static GameSession LoadNewGame() => LoadLocation(GameState.NewGameLocationId, newGame: true);

    internal static GameSession LoadLocation(
        int locationId,
        bool newGame = false,
        Action<GameState>? prepare = null,
        params ScriptProgram[] extraScripts)
    {
        GameAssets assets = GameAssets.Load();
        GameState state = GameState.CreateNewGame();
        state.EnsurePool(assets.NewGameObjectPool);
        if (newGame)
        {
            state.Party.Clear();
        }

        prepare?.Invoke(state);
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
                script.Bytecode)).Concat(extraScripts).ToArray()),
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
            actionTimings: assets.ActionTimings,
            colourCycles: assets.ComposeLocationCycles(locationId).Cycles.Select(cycle =>
                new ColourCycle(cycle.Speed, cycle.Steps, Shadowrun.Assets.Graphics.SceneryCycleMap.IsBackward(cycle))), pictures: assets.PictureOf);
    }
}
