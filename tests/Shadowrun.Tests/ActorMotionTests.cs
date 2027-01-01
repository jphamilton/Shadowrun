using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Core;
using Shadowrun.Core.Spells;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class ActorMotionTests
{
    [Fact]
    public void ActorWalk_ArrivesWhenManhattanDistanceIsBelowSixteen()
    {
        var mover = new PlacedObject(1, 769, 8, "Doggie", 0, 0, 256, new HitBox(0, 8, 0, 8, 7));
        mover.Action = ActorMotion.WalkAction;
        ActorMotion.StartPoint(mover, 80, 40, mode: 0);
        var collision = new CollisionWorld([], [], []);
        bool arrived = false;

        for (int frame = 0; frame < 80; frame++)
        {
            arrived |= ActorMotion.Aim(mover, [mover]);
            ActorMotion.Integrate(mover, collision, []);
            if (arrived)
            {
                break;
            }
        }

        Assert.True(arrived);
        Assert.False(mover.Motion);
        Assert.True(Math.Abs(80 - mover.FineX) + Math.Abs(40 - mover.FineY) < ActorMotion.ArriveDistance);
        Assert.True(mover.FineX != 0 || mover.FineY != 0);
        Assert.NotEqual(80, mover.FineX);
    }

    [Fact]
    public void StraightWalk_ChangesCourseAtOnceButTurnsOnTheSecondMatchingAim()
    {
        PlacedObject mover = Walker(1000, 1000);
        ActorMotion.StartPoint(mover, 1400, 1000, mode: 0);
        ActorMotion.Aim(mover, [mover]);
        Assert.Equal((2, 4, 0), (mover.Facing, mover.VelX, mover.VelY));

        mover.DestFineY = 1400;
        AimAgain(mover, 2);
        Assert.Equal((2, 3, 3), (mover.Facing, mover.VelX, mover.VelY));

        AimAgain(mover, 2);
        Assert.Equal((1, 3, 3), (mover.Facing, mover.VelX, mover.VelY));
    }

    [Fact]
    public void AxisWalk_BlockedTriesTheOtherAxisForThirtyFramesThenReturns()
    {
        PlacedObject mover = Walker(1000, 1000);
        ActorMotion.StartPoint(mover, 1400, 1400, mode: 1);
        ActorMotion.Aim(mover, [mover]);
        Assert.Equal((2, 4, 0), (mover.Facing, mover.VelX, mover.VelY));

        mover.Blocked = true;
        AimAgain(mover, 2);
        Assert.Equal((0, 0, 4), (mover.Facing, mover.VelX, mover.VelY));
        Assert.Equal(30, mover.MotionWait);

        mover.Blocked = false;
        AimAgain(mover, 30);
        Assert.Equal((2, 4, 0), (mover.Facing, mover.VelX, mover.VelY));
    }

    [Fact]
    public void WalkSpeed_FinishedWalkActionDropsFromFourToTwo()
    {
        PlacedObject mover = Walker(1000, 1000);
        ActionPlayback.Start(mover, new ActionTiming(64, 1, Loops: false));
        mover.Facing = 2;
        ActorMotion.StartPoint(mover, 1400, 1000, mode: 0);
        ActorMotion.Aim(mover, [mover]);
        Assert.Equal(4, mover.VelX);

        while (!ActionPlayback.Step(mover))
        {
        }

        AimAgain(mover, 2);
        Assert.Equal(2, mover.VelX);
    }

    [Fact]
    public void WalkGoal_NoTargetIsTheCornerAndARemovedTargetKeepsItsPlace()
    {
        PlacedObject mover = Walker(1000, 1000);
        ActorMotion.StartObject(mover, 0xFFFF, mode: 0);
        ActorMotion.Aim(mover, [mover]);
        Assert.Equal((5, -3, -3), (mover.Facing, mover.VelX, mover.VelY));

        PlacedObject gone = Walker(1400, 1000);
        gone.Removed = true;
        ActorMotion.StartObject(mover, 0, mode: 0);
        ActorMotion.Aim(mover, [gone]);
        Assert.Equal((2, 4, 0), (mover.Facing, mover.VelX, mover.VelY));
    }

    [Fact]
    public void WalkGoal_LeftOfTheRoomIsNegative()
    {
        PlacedObject mover = Walker(1000, 1000);
        ActorMotion.StartPoint(mover, 0xFFEC, 1000, mode: 0);
        ActorMotion.Aim(mover, [mover]);

        Assert.Equal((6, -4, 0), (mover.Facing, mover.VelX, mover.VelY));
    }

    [Fact]
    public void Jump_StepCountOf256StopsEveryAxisAndStillPushesUp()
    {
        PlacedObject mover = Walker(0, 0);

        Assert.Equal(256, SpellMotion.JumpToward(mover, 4096, 0, 256));
        Assert.Equal((0, 0, 128), (mover.VelX, mover.VelY, mover.VelZ));
    }

    private static PlacedObject Walker(int fineX, int fineY)
    {
        var walker = new PlacedObject(0, 769, 8, "Doggie", fineX, fineY, 256, new HitBox(0, 8, 0, 8, 7))
        {
            Action = ActorMotion.WalkAction
        };
        ActionPlayback.Start(walker, new ActionTiming(0x11, 4, Loops: true));
        return walker;
    }

    /// <summary>Counts the frames down to the next aim, without moving.</summary>
    private static void AimAgain(PlacedObject mover, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            ActorMotion.Aim(mover, [mover]);
        }
    }

    [Fact]
    public void AnimationEnd_OneShotIdle_RaisesAfterTheActionFinishes()
    {
        var actor = new PlacedObject(1, 688, 24, "Fridge Door", 0, 0, 256, new HitBox(-2, 4, -2, 4, 24));
        ActionPlayback.Start(actor, new ActionTiming(64, 3, Loops: false));
        int endedAt = -1;

        for (int frame = 0; frame < 16; frame++)
        {
            if (ActionPlayback.Step(actor))
            {
                endedAt = frame;
                break;
            }
        }

        Assert.True(endedAt >= 0, $"remaining={actor.AnimRemaining} loop={actor.AnimLoopWord} acc={actor.AnimAccumulator} active={actor.ActionActive} done={actor.AnimationDone}");
        Assert.True(actor.AnimationDone);
    }

    [Fact]
    public void AnimationEnd_LoopingWalk_DoesNotFinish()
    {
        var actor = new PlacedObject(0, 318, 11, "Me", 0, 0, 256, new HitBox(-2, 4, -2, 4, 24));
        ActionPlayback.Start(actor, new ActionTiming(0x11, 4, Loops: true));

        for (int frame = 0; frame < 200; frame++)
        {
            Assert.False(ActionPlayback.Step(actor));
        }

        Assert.False(actor.AnimationDone);
    }

    [Fact]
    public void WalkCycle_SpeedElevenHex_ShowsFourFramesAndRepeats()
    {
        var actor = new PlacedObject(0, 318, 11, "Me", 0, 0, 256, new HitBox(-2, 4, -2, 4, 24));
        ActionPlayback.Start(actor, new ActionTiming(0x11, 4, Loops: true));
        var changes = new List<(int Step, int Frame)>();
        int last = -1;

        for (int step = 1; step <= 31; step++)
        {
            ActionPlayback.Step(actor);
            if (actor.AnimFrame != last)
            {
                last = actor.AnimFrame;
                changes.Add((step, last));
            }
        }

        Assert.Equal([(1, 0), (8, 1), (16, 2), (23, 3), (31, 0)], changes);
    }

    [Fact]
    public void Turn_LoopingActionKeepsItsPlaceAndAdvancesOnTheNextStep()
    {
        var actor = new PlacedObject(0, 318, 11, "Me", 0, 0, 256, new HitBox(-2, 4, -2, 4, 24));
        ActionPlayback.Start(actor, new ActionTiming(0x11, 4, Loops: true));
        for (int step = 0; step < 8; step++)
        {
            ActionPlayback.Step(actor);
        }

        Assert.Equal(1, actor.AnimFrame);
        ActionPlayback.Turn(actor, 5);
        Assert.Equal(1, actor.AnimFrame);
        ActionPlayback.Step(actor);

        Assert.Equal(5, actor.Facing);
        Assert.Equal(2, actor.AnimFrame);
    }

    [Fact]
    public void Turn_FinishedOneShotStartsAgain()
    {
        var actor = new PlacedObject(1, 688, 24, "Fridge Door", 0, 0, 256, new HitBox(-2, 4, -2, 4, 24));
        ActionPlayback.Start(actor, new ActionTiming(64, 3, Loops: false));
        while (!ActionPlayback.Step(actor))
        {
        }

        Assert.Equal(2, actor.AnimFrame);
        ActionPlayback.Turn(actor, 5);

        Assert.False(actor.AnimationDone);
        Assert.Equal(0, actor.AnimFrame);
    }

    [Fact]
    public void JakeWalk_StartsWalkActionThenIdlesOnRelease()
    {
        GameSession session = ScriptNativeTests.LoadMorgue();
        PlacedObject jake = session.World.Objects[0];
        Assert.Equal(0, jake.Action);
        var frames = new HashSet<int>();

        for (int frame = 0; frame < 31; frame++)
        {
            session.Tick(new SessionInput(new WalkInput(false, true, false, false), PointerInput.None, false, false, 0));
            Assert.Equal(2, jake.Action);
            Assert.Equal(5, jake.Facing);
            frames.Add(jake.AnimFrame);
        }

        Assert.Equal([0, 1, 2, 3], frames.Order());
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        Assert.Equal(0, jake.Action);
        Assert.Equal(0, jake.AnimFrame);
        Assert.Equal(5, jake.Facing);
    }

    [Fact]
    public void PartyTrail_IsStillOnlyWhileTheLeaderStands()
    {
        var follow = new PartyFollow();
        follow.Record(100, 100, 256, 0);
        Assert.False(follow.Still);
        follow.Record(100, 100, 256, 0);
        Assert.True(follow.Still);
        follow.Record(103, 103, 256, 1);
        Assert.False(follow.Still);
        follow.Record(103, 103, 256, 1);
        Assert.True(follow.Still);
    }

    [Fact]
    public void WalkCycle_JakePicturesDifferAcrossTheFourFrames()
    {
        GameAssets assets = GameAssets.Load();
        for (int facing = 0; facing < 8; facing++)
        {
            var pictures = new List<ushort>();
            for (int frame = 0; frame < 4; frame++)
            {
                Assert.True(assets.TryGetActorFrame(11, 2, facing, frame, out ActorPictureRecord picture, out byte palette));
                Assert.Equal(2, palette);
                pictures.Add(picture.Id);
            }

            Assert.True(pictures.Distinct().Count() > 1);
            Assert.False(assets.TryGetActorFrame(11, 2, facing, 4, out _, out _));
        }
    }
}
