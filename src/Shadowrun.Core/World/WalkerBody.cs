namespace Shadowrun.Core.World;

public readonly record struct WalkerBody(
    int X,
    int Y,
    int Z,
    int LowX,
    int HighX,
    int LowY,
    int HighY,
    int Height)
{
    public CollisionVolume Volume => new(X + LowX, Y + LowY, Z, X + HighX, Y + HighY, Z + Height);

    public WalkerBody At(int x, int y, int z) => this with { X = x, Y = y, Z = z };

    public int EyeHeight => Z + (Height >> 1) + (Height >> 2);
}
