namespace Shadowrun.Core.Frontend;

/// <summary>One fire picture: a block of 8×8 tiles and the offset of its anchor.</summary>
public sealed record TitleFireCell(int Tile, int Columns, int Rows, int OffsetX, int OffsetY);

/// <summary>A fire that starts at a frame count, or at a frame-list entry for the fires already burning.</summary>
public sealed record TitleFireSpawn(int Start, int X, int Y);

public sealed record TitleFireTable(
    IReadOnlyList<TitleFireCell> Cells,
    IReadOnlyList<int> Frames,
    IReadOnlyList<TitleFireSpawn> Standing,
    IReadOnlyList<TitleFireSpawn> Fireballs,
    IReadOnlyList<TitleFireSpawn> Embers);
