using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class JakeWalkCameraTests
{
    [Fact]
    public void WalkTable_ControlTypeA_MapsPadToFineSteps()
    {
        Assert.Equal(new WalkStep(1, 3, 3), WalkTable.FromPad(new WalkInput(true, false, false, false)));
        Assert.Equal(new WalkStep(5, -3, -3), WalkTable.FromPad(new WalkInput(false, true, false, false)));
        Assert.Equal(new WalkStep(7, -3, 3), WalkTable.FromPad(new WalkInput(false, false, false, true)));
        Assert.Equal(new WalkStep(3, 3, -3), WalkTable.FromPad(new WalkInput(false, false, true, false)));
        Assert.Equal(new WalkStep(0, 0, 4), WalkTable.FromPad(new WalkInput(true, false, false, true)));
        Assert.Equal(new WalkStep(2, 4, 0), WalkTable.FromPad(new WalkInput(true, false, true, false)));
        Assert.Equal(new WalkStep(6, -4, 0), WalkTable.FromPad(new WalkInput(false, true, false, true)));
        Assert.Equal(new WalkStep(4, 0, -4), WalkTable.FromPad(new WalkInput(false, true, true, false)));
        Assert.True(WalkTable.FromPad(WalkInput.None).IsIdle);
        Assert.True(WalkTable.FromPad(new WalkInput(true, true, false, false)).IsIdle);
    }

    [Fact]
    public void MorgueSpawn_JakeWalk_MovesFineThenKeepsCoarseCollision()
    {
        Overworld overworld = LoadMorgue();

        Assert.Equal(396 << 2, overworld.FineX);
        Assert.Equal(476 << 2, overworld.FineY);
        Assert.Equal(64 << 2, overworld.FineZ);
        Assert.Equal(2, overworld.Facing);

        overworld.Tick(new WalkInput(true, false, false, false));

        Assert.Equal((396 << 2) + 3, overworld.FineX);
        Assert.Equal((476 << 2) + 3, overworld.FineY);
        Assert.Equal(1, overworld.Facing);
        Assert.Equal(396, overworld.CoarseX);
        Assert.Equal(476, overworld.CoarseY);
    }

    [Fact]
    public void MorgueWall_JakeWalk_RevertsBlockedAxis()
    {
        Overworld overworld = LoadMorgue();
        int startX = overworld.FineX;
        int startY = overworld.FineY;

        for (int i = 0; i < 80; i++)
        {
            overworld.Tick(new WalkInput(false, true, false, false));
        }

        Assert.True(overworld.FineX <= startX);
        Assert.True(overworld.FineY <= startY);
        Assert.Equal(WalkHit.Clear, WalkCollision.ProbeStanding(overworld.Collision, overworld.Body));
    }

    [Fact]
    public void LocationFeet_MorgueSpawn_UsesFurniturePixelSpace()
    {
        Overworld overworld = LoadMorgue();

        Assert.Equal((464, 268), overworld.FootPixels);
    }

    [Fact]
    public void MorgueCamera_NewGame_ShowsTheRoomFromTheLineBelowTheCamera()
    {
        Overworld overworld = LoadMorgue();

        Assert.Equal(1312, overworld.Camera.X);
        Assert.Equal(588, overworld.Camera.Y);
        Assert.Equal((328, 148), overworld.Camera.CropOrigin(FloorComposerMapWidth, FloorComposerMapHeight));
    }

    [Fact]
    public void MorgueCamera_JakeWhereTheStillShowsHim_ReachesTheStillWindow()
    {
        GameAssets assets = GameAssets.Load();
        LocationCamera limits = assets.GetLocation(GameState.NewGameLocationId).Camera!;
        var box = new CameraBox(limits.Min0, limits.Max0, limits.Min1, limits.Max1);

        // The dead zone leaves the still's (317, 141) between the rests reached from either side.
        Assert.Equal((319, 143), RestAt(406, 464, 396, 476, box));
        Assert.Equal((316, 140), RestAt(406, 464, 420, 440, box));
    }

    private static (int X, int Y) RestAt(int x, int y, int fromX, int fromY, CameraBox box)
    {
        var camera = new RoomCamera();
        camera.PlaceAtSpawn(fromX, fromY, 64, box);
        for (int frame = 0; frame < 200; frame++)
        {
            camera.Follow(x << 2, y << 2, 64 << 2, box);
            camera.ApplySpeed();
        }

        return (camera.CropX, camera.CropY);
    }

    [Fact]
    public void MorgueCamera_Follow_MovesTheWindowAfterJakeWalks()
    {
        Overworld overworld = LoadMorgue();
        (int startX, int startY) = overworld.Camera.CropOrigin(FloorComposerMapWidth, FloorComposerMapHeight);

        for (int i = 0; i < 24; i++)
        {
            overworld.Tick(new WalkInput(true, false, false, false));
        }

        (int cropX, int cropY) = overworld.Camera.CropOrigin(FloorComposerMapWidth, FloorComposerMapHeight);
        Assert.NotEqual((startX, startY), (cropX, cropY));
        Assert.InRange(cropX, 0, FloorComposerMapWidth - 256);
        Assert.InRange(cropY, 0, FloorComposerMapHeight - 224);
    }

    private const int FloorComposerMapWidth = 24 * 32;
    private const int FloorComposerMapHeight = 32 * 16;

    private static Overworld LoadMorgue()
    {
        GameAssets assets = GameAssets.Load();
        LocationEntry spawn = assets.Locations.Entries[GameState.NewGameLocationId];
        LocationHeader header = assets.GetLocation(GameState.NewGameLocationId);
        CameraBox? box = header.Camera is LocationCamera camera
            ? new CameraBox(camera.Min0, camera.Max0, camera.Min1, camera.Max1)
            : null;
        return new Overworld(
            GameState.NewGameLocationId,
            spawn.Facing,
            spawn.X,
            spawn.Y,
            spawn.Z,
            WalkCollisionTests.Build(assets, GameState.NewGameLocationId, assets.Morgue),
            box);
    }
}
