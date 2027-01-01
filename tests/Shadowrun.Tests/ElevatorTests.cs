using Shadowrun.Assets.Loading;
using Shadowrun.Core;
using Shadowrun.Core.Cutscene;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class ElevatorTests
{
    private const int UpWord = 16;
    private const int DownWord = 17;
    private const int UpDirectionWord = 18;
    private const int DownDirectionWord = 19;
    private const byte Unlocked = 0x20;
    private const int TopFloor = 376;
    private const int TriggerLowY = 526;
    private const int ClosedDoorY = 522;

    /// <summary>Into the doors, which stand on the far side of every hall.</summary>
    private static readonly WalkInput IntoDoor = new(Up: true, Down: false, Left: false, Right: true);

    [Theory]
    [InlineData(462, 591, 2, 356, 670, 536)]
    [InlineData(356, 454, 3, 363, 575, 519)]
    [InlineData(363, 468, 4, 370, 575, 519)]
    [InlineData(370, 471, 5, 376, 575, 519)]
    public void UpElevator_UnlockedDoor_RidesToTheNextFloor(int hall, int doorRecord, int floor, int destination, int x, int y)
    {
        GameSession session = Enter(hall, upFloor: 3, downFloor: 7, doorRecord);
        session.World.PlaceAt(x, y, 64, session.World.Facing);

        Assert.Equal(destination, Ride(session, ElevatorRide.UpScene, floor, UpWord));
    }

    [Theory]
    [InlineData(377, 6, 371)]
    [InlineData(371, 5, 364)]
    [InlineData(364, 4, 357)]
    [InlineData(357, 3, 462)]
    public void DownElevator_RidesToTheFloorBelow(int hall, int floor, int destination)
    {
        GameSession session = Enter(hall, upFloor: 3, downFloor: 6);

        Assert.Equal(destination, Ride(session, ElevatorRide.DownScene, floor, DownWord));
    }

    [Fact]
    public void UpElevator_LockedDoor_NeverOpens()
    {
        GameSession session = Enter(370, upFloor: 3, downFloor: 7);

        // Long enough for the car to stop by at floor 5, and too short for the hall's guard to kill Jake.
        Assert.Contains(5, AssertDoorHolds(session, frames: 200));
    }

    [Fact]
    public void TopFloor_UpElevatorRunsOnBehindAClosedDoor()
    {
        GameSession session = Enter(TopFloor, upFloor: 5, downFloor: 6);

        List<int> floors = AssertDoorHolds(session, frames: 1200);

        // The car left at floor 5 goes on to 7, then down to 1, then up again.
        Assert.Equal([6, 7, 6, 5, 4, 3, 2, 1, 2], floors.Take(9));
    }

    private static List<int> AssertDoorHolds(GameSession session, int frames)
    {
        List<int> floors = [];
        for (int frame = 0; frame < frames; frame++)
        {
            Assert.Null(session.Tick(Walk()));
            Assert.Null(session.Cutscene);
            Assert.True(session.World.CoarseY < TriggerLowY);
            int floor = session.State.Flags.GetScriptWord(UpWord);
            if (floors.LastOrDefault() != floor)
            {
                floors.Add(floor);
            }
        }

        Assert.Equal(ClosedDoorY, session.World.CoarseY);
        return floors;
    }

    private static int? Ride(GameSession session, int scene, int floor, int word)
    {
        for (int frame = 0; frame < 1500 && session.Cutscene is null; frame++)
        {
            session.Tick(Walk());
        }

        Assert.NotNull(session.Cutscene);
        Assert.Equal(scene, session.Cutscene.Scene);
        ElevatorRide ride = Assert.IsType<ElevatorRide>(session.Cutscene.Motion);
        Assert.Equal(floor - 1, ride.Floor);
        Assert.Equal(floor, session.State.Flags.GetScriptWord(word));
        int? destination = null;
        for (int frame = 0; frame < 20 && destination is null; frame++)
        {
            destination = session.Tick(Walk() with { SkipScene = true });
        }

        return destination;
    }

    private static GameSession Enter(int hall, ushort upFloor, ushort downFloor, int? unlockedRecord = null)
    {
        GameSession session = CutscenePlaybackTests.LoadLocation(hall, GameAssets.Load(), includeTriggers: true);
        WorldFlags flags = session.State.Flags;
        flags.SetScriptWord(UpWord, upFloor);
        flags.SetScriptWord(DownWord, downFloor);
        flags.SetScriptWord(UpDirectionWord, 1);
        flags.SetScriptWord(DownDirectionWord, 0);
        if (unlockedRecord is int record)
        {
            ObjectPool.OrFlags(session.State.ObjectPool, record, Unlocked);
        }

        return session;
    }

    private static SessionInput Walk() => new(IntoDoor, PointerInput.None, false, false, 0);
}
