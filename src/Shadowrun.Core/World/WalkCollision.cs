namespace Shadowrun.Core.World;

public readonly record struct WalkHit(bool Free, int Height)
{
    public static WalkHit Clear { get; } = new(true, 0);
}

public static class WalkCollision
{
    public const int StepLimit = 5;
    public const int ZoneHeight = 0x40;

    public static WalkHit ProbeStanding(
        CollisionWorld world,
        WalkerBody walker,
        PlacedObject? mover = null,
        IReadOnlyList<SolidObject>? solids = null) =>
        ProbeCells(world, walker, CornerCells(walker.Volume), mover, solids);

    public static WalkHit ProbeX(
        CollisionWorld world,
        WalkerBody walker,
        int deltaX,
        PlacedObject? mover = null,
        IReadOnlyList<SolidObject>? solids = null)
    {
        CollisionVolume volume = walker.Volume;
        int edgeX = deltaX >= 0 ? volume.HighX : volume.LowX;
        int column = CollisionGrid.Column(edgeX);
        return ProbeCells(
            world,
            walker,
            [
                CollisionGrid.Row(volume.HighY) | column,
                CollisionGrid.Row(volume.LowY) | column
            ],
            mover,
            solids);
    }

    public static WalkHit ProbeY(
        CollisionWorld world,
        WalkerBody walker,
        int deltaY,
        PlacedObject? mover = null,
        IReadOnlyList<SolidObject>? solids = null)
    {
        CollisionVolume volume = walker.Volume;
        int edgeY = deltaY >= 0 ? volume.HighY : volume.LowY;
        int row = CollisionGrid.Row(edgeY);
        return ProbeCells(
            world,
            walker,
            [
                row | CollisionGrid.Column(volume.HighX),
                row | CollisionGrid.Column(volume.LowX)
            ],
            mover,
            solids);
    }

    public static bool BlocksAxis(WalkHit hit) => !hit.Free && hit.Height >= StepLimit;

    public static bool Climbs(WalkHit hit) => !hit.Free && hit.Height < StepLimit;

    /// <summary>Whether a box at the mover's place would touch any other solid object. Walls do not count.</summary>
    public static bool TouchesSolid(CollisionVolume body, PlacedObject mover, IReadOnlyList<SolidObject> solids)
    {
        foreach (SolidObject solid in solids)
        {
            if (!solid.Ignores(mover) && body.Overlaps(solid.Volume) && solid.Volume.HighZ > body.LowZ)
            {
                return true;
            }
        }

        return false;
    }

    private static WalkHit ProbeCells(
        CollisionWorld world,
        WalkerBody walker,
        IReadOnlyList<int> cells,
        PlacedObject? mover,
        IReadOnlyList<SolidObject>? solids)
    {
        CollisionVolume body = walker.Volume;
        int height = 0;
        foreach (CollisionVolume volume in world.Blocking)
        {
            if (!TouchesAnyCell(volume, cells) || !body.Overlaps(volume))
            {
                continue;
            }

            int offered = volume.HighZ - body.LowZ;
            if (volume.HighZ >= body.LowZ && offered > height)
            {
                height = offered;
            }
        }

        if (mover is not null && SolidObject.IsRunner(mover))
        {
            // Exits and script areas hold a hired runner back. Only Jake walks through them.
            foreach (CollisionVolume zone in world.Zones)
            {
                if (HoldsRunner(zone, walker) && height < ZoneHeight)
                {
                    height = ZoneHeight;
                }
            }
        }

        if (mover is not null && solids is not null)
        {
            foreach (SolidObject solid in solids)
            {
                if (!solid.Ignores(mover) && TouchesAnyCell(solid.Volume, cells) && body.Overlaps(solid.Volume))
                {
                    height = Math.Max(height, solid.Volume.HighZ - body.LowZ);
                }
            }
        }

        return height == 0 ? WalkHit.Clear : new WalkHit(false, height);
    }

    private static bool HoldsRunner(CollisionVolume zone, WalkerBody walker) =>
        walker.X >= zone.LowX && walker.X < zone.HighX
        && walker.Y >= zone.LowY && walker.Y < zone.HighY
        && walker.Z >= zone.LowZ && walker.Z <= zone.HighZ;

    private static bool TouchesAnyCell(CollisionVolume volume, IReadOnlyList<int> cells)
    {
        foreach (int cell in cells)
        {
            int column = cell & 0x1E;
            int row = cell & ~0x1E;
            if (volume.CoversCell(column, row))
            {
                return true;
            }
        }

        return false;
    }

    private static int[] CornerCells(CollisionVolume volume) =>
    [
        CollisionGrid.Row(volume.LowY) | CollisionGrid.Column(volume.LowX),
        CollisionGrid.Row(volume.LowY) | CollisionGrid.Column(volume.HighX),
        CollisionGrid.Row(volume.HighY) | CollisionGrid.Column(volume.LowX),
        CollisionGrid.Row(volume.HighY) | CollisionGrid.Column(volume.HighX)
    ];
}
