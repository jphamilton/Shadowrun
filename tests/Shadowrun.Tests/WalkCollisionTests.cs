using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Runners;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class WalkCollisionTests
{
    [Fact]
    public void MorgueSpawn_JakeBody_IsOutsideCollisionVolumes()
    {
        CollisionWorld world = LoadMorgue();
        WalkerBody jake = JakeBody.At(396, 476, 64);

        Assert.Equal(WalkHit.Clear, WalkCollision.ProbeStanding(world, jake));
        Assert.DoesNotContain(world.Zones, zone => zone.Contains(396, 476, 64));
        Assert.Contains(world.Zones, zone => zone.Contains(560, 384, 64));
    }

    [Fact]
    public void MorgueWall_BlocksJakeStandingInsideLocationAabb()
    {
        CollisionWorld world = LoadMorgue();
        WalkerBody jake = JakeBody.At(400, 380, 64);
        WalkHit hit = WalkCollision.ProbeStanding(world, jake);

        Assert.False(hit.Free);
        Assert.True(WalkCollision.BlocksAxis(hit));
        Assert.Equal(103 - 64, hit.Height);
    }

    [Fact]
    public void MorgueCabinet_PlacesType100BoxesFromDrawingOrigin()
    {
        CollisionWorld world = LoadMorgue();
        CollisionVolume cap = CollisionWorld.Place(
            new FurnitureBox(12, 19, -4, 3, 52, 3),
            104 << 2,
            128 << 2,
            8 << 3,
            flipHorizontal: false);

        Assert.Equal(new CollisionVolume(428, 508, 116, 447, 511, 119), cap);
        Assert.Contains(cap, world.Blocking);
        Assert.False(WalkCollision.ProbeStanding(world, JakeBody.At(420, 512, 64)).Free);
    }

    [Fact]
    public void MagicShopSpawn_JakeBody_IsOutsideCollisionVolumes()
    {
        GameAssets assets = GameAssets.Load();
        CollisionWorld world = Build(assets, LocationRom.MagicShopIndex, assets.MagicShop);
        LocationEntry spawn = assets.Locations.Entries[LocationRom.MagicShopIndex];
        WalkerBody jake = JakeBody.At(spawn.X, spawn.Y, spawn.Z);

        Assert.Equal(3, assets.GetLocation(LocationRom.MagicShopIndex).Collision.Count);
        Assert.Equal(WalkHit.Clear, WalkCollision.ProbeStanding(world, jake));
        Assert.Empty(world.Sight);
    }

    [Fact]
    public void OccupancyFloor_DoesNotAddWalkVolumes()
    {
        GameAssets assets = GameAssets.Load();
        CollisionWorld world = LoadMorgue();
        int furnitureBoxes = CountFurnitureBoxes(assets.Morgue, assets.ObjectTypes);
        int locationBoxes = assets.GetLocation(GameState.NewGameLocationId).Collision.Count;

        Assert.Equal(furnitureBoxes + locationBoxes, world.Blocking.Count);
        Assert.NotEmpty(assets.Morgue.Shapes);
    }

    private static CollisionWorld LoadMorgue()
    {
        GameAssets assets = GameAssets.Load();
        return Build(assets, GameState.NewGameLocationId, assets.Morgue);
    }

    internal static CollisionWorld Build(GameAssets assets, int locationId, DrawingRecord drawing)
    {
        LocationHeader header = assets.GetLocation(locationId);
        return CollisionWorld.Build(
            header.Collision.Select(ToVolume),
            header.Scripts.Select(script => ToVolume(script.Box))
                .Concat(header.Exits.Select(exit => ToVolume(exit.Box))),
            drawing.FirstLayer.Concat(drawing.SecondLayer).Select(obj => ToPlacement(obj, assets.ObjectTypes)),
            header.Sight.Select(wall => new SightWall(wall.X0, wall.Y0, wall.X1, wall.Y1, wall.Height)));
    }

    private static FurniturePlacement ToPlacement(DrawingObject obj, IReadOnlyList<ObjectTypeRecord> types) =>
        new(
            obj.X,
            obj.Y,
            obj.Z,
            obj.FlipHorizontal,
            types[obj.Type].Boxes.Select(box => new FurnitureBox(box.X, box.XSize, box.Y, box.YSize, box.Z, box.ZSize)).ToArray());

    private static CollisionVolume ToVolume(LocationBox box) =>
        new(box.LowX, box.LowY, box.LowZ, box.HighX, box.HighY, box.HighZ);

    private static int CountFurnitureBoxes(DrawingRecord drawing, IReadOnlyList<ObjectTypeRecord> types) =>
        drawing.FirstLayer.Concat(drawing.SecondLayer)
            .Where(obj => obj.X >= 0 && obj.Y >= 0 && obj.Z >= 0)
            .Sum(obj => types[obj.Type].Boxes.Count);
}
