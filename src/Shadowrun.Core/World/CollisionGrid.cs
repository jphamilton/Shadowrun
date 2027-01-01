namespace Shadowrun.Core.World;

public static class CollisionGrid
{
    public const int CellUnits = 64;
    public const int AxisMask = 0x03C0;

    public static int Column(int coordinate) => ((coordinate & AxisMask) >> 5) & 0x1E;

    public static int Row(int coordinate) => (coordinate & AxisMask) >> 1;
}
