namespace Shadowrun.Assets.Graphics;

public sealed record ObjectGraphicRecord(
    int Index,
    byte Palette,
    bool DepthPerRow,
    int Columns,
    int Rows,
    IReadOnlyList<ObjectGraphicCell> Cells);

public sealed record ObjectGraphicCell(byte Depth, ushort Tile);
