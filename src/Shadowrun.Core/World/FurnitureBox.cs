namespace Shadowrun.Core.World;

public readonly record struct FurnitureBox(int X, int XSize, int Y, int YSize, int Z, int ZSize);

public readonly record struct FurniturePlacement(
    int X,
    int Y,
    int Z,
    bool FlipHorizontal,
    IReadOnlyList<FurnitureBox> Boxes);
