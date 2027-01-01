namespace Shadowrun.Core.World;

public sealed class CollisionWorld
{
    public CollisionWorld(
        IReadOnlyList<CollisionVolume> blocking,
        IReadOnlyList<CollisionVolume> zones,
        IReadOnlyList<SightWall> sight)
    {
        Blocking = blocking;
        Zones = zones;
        Sight = sight;
    }

    public IReadOnlyList<CollisionVolume> Blocking { get; }
    public IReadOnlyList<CollisionVolume> Zones { get; }
    public IReadOnlyList<SightWall> Sight { get; }

    public static CollisionWorld Build(
        IEnumerable<CollisionVolume> locationCollision,
        IEnumerable<CollisionVolume> scriptAndExitBoxes,
        IEnumerable<FurniturePlacement> furniture,
        IEnumerable<SightWall> sight)
    {
        var blocking = new List<CollisionVolume>();
        foreach (FurniturePlacement placement in furniture)
        {
            if (placement.X < 0 || placement.Y < 0 || placement.Z < 0)
            {
                continue;
            }

            int originX = placement.X << 2;
            int originY = placement.Y << 2;
            int originZ = placement.Z << 3;
            foreach (FurnitureBox box in placement.Boxes)
            {
                blocking.Add(Place(box, originX, originY, originZ, placement.FlipHorizontal));
            }
        }

        blocking.AddRange(locationCollision);
        return new CollisionWorld(blocking, scriptAndExitBoxes.ToArray(), sight.ToArray());
    }

    public static CollisionVolume Place(FurnitureBox box, int originX, int originY, int originZ, bool flipHorizontal)
    {
        // Mirroring swaps the box's own axes. The piece itself stays where it was placed.
        int startX = originX + (flipHorizontal ? box.Y : box.X);
        int startY = originY + (flipHorizontal ? box.X : box.Y);
        int sizeX = flipHorizontal ? box.YSize : box.XSize;
        int sizeY = flipHorizontal ? box.XSize : box.YSize;
        int startZ = box.Z + originZ;
        return new CollisionVolume(startX, startY, startZ, startX + sizeX, startY + sizeY, startZ + box.ZSize);
    }
}
