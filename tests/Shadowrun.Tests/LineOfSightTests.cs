using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Runners;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class LineOfSightTests
{
    [Fact]
    public void MorgueSightWall_BlocksLineAcrossTheBackRoom()
    {
        GameAssets assets = GameAssets.Load();
        CollisionWorld world = WalkCollisionTests.Build(
            assets,
            GameState.NewGameLocationId,
            assets.Morgue);
        SightWall wall = Assert.Single(world.Sight);
        WalkerBody viewer = JakeBody.At(396, 476, 64);

        Assert.Equal(new SightWall(463, 380, 466, 515, 123), wall);
        Assert.Equal(SightResult.Clear, LineOfSight.Trace(world, viewer, JakeBody.At(450, 476, 64)));
        Assert.True(LineOfSight.Trace(world, viewer, JakeBody.At(500, 476, 64)).Blocked);
    }

    [Fact]
    public void MagicShopSightList_Empty_LeavesLineClear()
    {
        GameAssets assets = GameAssets.Load();
        CollisionWorld world = WalkCollisionTests.Build(assets, LocationRom.MagicShopIndex, assets.MagicShop);
        WalkerBody viewer = JakeBody.At(602, 449, 64);

        Assert.Empty(world.Sight);
        Assert.Equal(SightResult.Clear, LineOfSight.Trace(world, viewer, JakeBody.At(610, 449, 64)));
    }

    [Fact]
    public void LocationCollisionAabb_DoesNotBlockSightByItself()
    {
        GameAssets assets = GameAssets.Load();
        CollisionWorld world = WalkCollisionTests.Build(
            assets,
            GameState.NewGameLocationId,
            assets.Morgue);
        CollisionVolume wall = world.Blocking.First(volume => volume.LowY == 376 && volume.HighY == 385 && volume.LowX == 328);
        WalkerBody viewer = JakeBody.At(400, 400, 64);
        WalkerBody target = JakeBody.At(400, 370, 64);

        Assert.True(wall.Overlaps(viewer.Volume) || wall.Contains(400, 380, 64));
        Assert.False(LineOfSight.Trace(world, viewer, target).Blocked);
    }
}
