namespace Shadowrun.Core.World;

public readonly record struct CollisionVolume(int LowX, int LowY, int LowZ, int HighX, int HighY, int HighZ)
{
    public bool Contains(int x, int y, int z) =>
        x >= LowX && x <= HighX &&
        y >= LowY && y <= HighY &&
        z >= LowZ && z <= HighZ;

    public bool Overlaps(CollisionVolume other) =>
        LowX <= other.HighX && other.LowX <= HighX &&
        LowY <= other.HighY && other.LowY <= HighY &&
        LowZ <= other.HighZ && other.LowZ <= HighZ;

    public bool CoversCell(int column, int row)
    {
        int x0 = CollisionGrid.Column(LowX);
        int x1 = CollisionGrid.Column(HighX);
        int y0 = CollisionGrid.Row(LowY);
        int y1 = CollisionGrid.Row(HighY);
        return column >= x0 && column <= x1 && row >= y0 && row <= y1;
    }
}
