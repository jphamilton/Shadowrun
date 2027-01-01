using Shadowrun.Assets.Loading;
using Shadowrun.Core;
using Shadowrun.Core.Runners;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class SolidWorldTests
{
    private const int HallwayId = 31;
    private const int HallwayDoorActor = 7;

    [Fact]
    public void MirroredFurniture_SwapsTheBoxButKeepsThePiecesPlace()
    {
        CollisionVolume box = CollisionWorld.Place(
            new FurnitureBox(12, 19, -4, 3, 52, 3),
            originX: 400,
            originY: 500,
            originZ: 64,
            flipHorizontal: true);

        Assert.Equal(new CollisionVolume(396, 512, 116, 399, 531, 119), box);
    }

    [Theory]
    [InlineData(480)]
    [InlineData(560)]
    [InlineData(640)]
    public void HallwayWall_StopsJakeOnTheFloor(int x)
    {
        GameSession session = ContentCompletionTests.LoadLocation(HallwayId);
        session.World.PlaceAt(x, 435, 64, 0);

        Walk(session, UpRight, 60);

        // The wall starts at 447 and Jake's box reaches 4 past his feet.
        Assert.Equal(442, session.World.CoarseY);
        Assert.Equal(64, session.World.CoarseZ);
    }

    [Fact]
    public void ClosedDoor_StopsJakeUntilItOpens()
    {
        GameSession session = ContentCompletionTests.LoadLocation(HallwayId);
        Walk(session, WalkInput.None, 5);
        PlacedObject door = session.World.Objects.Single(obj => obj.Actor == HallwayDoorActor);
        session.World.PlaceAt(615, 436, 64, 0);

        Walk(session, UpRight, 30);
        Assert.Equal(442, session.World.CoarseY);

        session.World.PlaceAt(615, 420, 64, 0);
        Walk(session, WalkInput.None, 40);
        ContentCompletionTests.OpenActionMenu(session, door);
        ContentCompletionTests.ChooseAction(session, ActionId.Open);
        Walk(session, WalkInput.None, 40);
        Walk(session, UpRight, 60);

        // Past the closed door's near edge, in the doorway.
        Assert.True(session.World.CoarseY > 446, $"Jake stopped at {session.World.CoarseY}.");
    }

    [Fact]
    public void DoorSwing_StaysShutWhileJakeStandsInItsWay()
    {
        GameSession session = ContentCompletionTests.LoadLocation(HallwayId);
        Walk(session, WalkInput.None, 5);
        PlacedObject door = session.World.Objects.Single(obj => obj.Actor == HallwayDoorActor);

        session.World.PlaceAt(600, 435, 64, 0);
        Assert.Equal(0, session.CallNative(0xB1, [(ushort)door.Slot, 1], session.StartScript(0, [], 0)));

        session.World.PlaceAt(622, 438, 64, 0);
        Assert.Equal(0xFFFF, session.CallNative(0xB1, [(ushort)door.Slot, 1], session.StartScript(0, [], 0)));
    }

    [Fact]
    public void Gravity_FallsOneUnitFasterEachFrameAndLandsOnTheFloor()
    {
        PlacedObject jake = JakeBody.CreateAlone();
        jake.FineZ = 0x0100 + 7;
        var empty = new CollisionWorld([], [], []);
        var heights = new List<int>();

        for (int frame = 0; frame < 5; frame++)
        {
            ActorMotion.Integrate(jake, empty, []);
            heights.Add(jake.FineZ - 0x0100);
        }

        Assert.Equal([6, 4, 1, 1, 0], heights);
    }

    [Fact]
    public void Step_ClimbsFourUnitsButNotFive()
    {
        Assert.Equal(68, WalkOnto(top: 68).FineZ >> 2);
        PlacedObject stopped = WalkOnto(top: 69);
        Assert.Equal(64, stopped.FineZ >> 2);
        Assert.True(stopped.Blocked);
    }

    [Fact]
    public void ExitBox_HoldsAHiredRunnerButNotJake()
    {
        var world = new CollisionWorld([], [new CollisionVolume(100, 90, 64, 110, 110, 100)], []);
        PlacedObject jake = JakeBody.CreateAlone();
        PlacedObject runner = JakeBody.CreateAlone();
        runner.Flags |= SolidObject.RunnerClass;
        foreach (PlacedObject walker in new[] { jake, runner })
        {
            (walker.FineX, walker.FineY, walker.FineZ, walker.VelX) = (99 << 2, 100 << 2, 64 << 2, 4);
            ActorMotion.Integrate(walker, world, []);
        }

        Assert.Equal(100, jake.FineX >> 2);
        Assert.Equal(99, runner.FineX >> 2);
    }

    private static PlacedObject WalkOnto(int top)
    {
        PlacedObject jake = JakeBody.CreateAlone();
        (jake.FineX, jake.FineY, jake.FineZ, jake.VelX) = (95 << 2, 100 << 2, 64 << 2, 4);
        ActorMotion.Integrate(jake, new CollisionWorld([new CollisionVolume(100, 90, 64, 120, 110, top)], [], []), []);
        return jake;
    }

    private static WalkInput UpRight => new(true, false, false, true);

    private static void Walk(GameSession session, WalkInput pad, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            session.Tick(new SessionInput(pad, PointerInput.None, false, false, 0));
        }
    }
}
