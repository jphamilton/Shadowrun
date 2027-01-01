using Shadowrun.Assets.Graphics;

namespace Shadowrun.Assets.Catalog;

public sealed record PalettesAsset(int RowCount, IReadOnlyList<IReadOnlyList<string>> Rows);

public sealed record TilesetsAsset(int Count, IReadOnlyList<TilesetAsset> Tilesets);

public sealed record TilesetAsset(int Index, IReadOnlyList<TilesetBlockAsset> Blocks);

public sealed record TilesetBlockAsset(byte Palette, IReadOnlyList<ushort> TileWords);

public sealed record DrawingsAsset(int Count, IReadOnlyList<DrawingAsset> Drawings);

public sealed record DrawingAsset(
    int Index,
    ushort Backdrop,
    byte Tileset,
    IReadOnlyList<OccupancyShapeAsset> Shapes,
    IReadOnlyList<DrawingObjectAsset> FirstLayer,
    IReadOnlyList<DrawingObjectAsset> SecondLayer);

public sealed record OccupancyShapeAsset(
    int GridOffset,
    bool Rectangle,
    bool Alternate,
    byte Value,
    byte WidthOrLength,
    byte Height);

public sealed record DrawingObjectAsset(
    int Type,
    bool FlipHorizontal,
    int X,
    int Y,
    int Z);

public static class GraphicsAssetMaps
{
    public static PalettesAsset ToAsset(ushort[][] rows) =>
        new(
            rows.Length,
            rows.Select(row => (IReadOnlyList<string>)row.Select(color => color.ToString("X4")).ToArray()).ToArray());

    public static ushort[][] FromAsset(PalettesAsset asset)
    {
        if (asset.RowCount != asset.Rows.Count)
        {
            throw new InvalidDataException("Palette row count does not match the stored rows.");
        }

        return asset.Rows
            .Select(row => row.Select(color => Convert.ToUInt16(color, 16)).ToArray())
            .ToArray();
    }

    public static TilesetsAsset ToAsset(TilesetRecord[] tilesets) =>
        new(
            tilesets.Length,
            tilesets.Select(tileset => new TilesetAsset(
                tileset.Index,
                tileset.Blocks.Select(block => new TilesetBlockAsset(block.Palette, block.TileWords.ToArray())).ToArray()))
            .ToArray());

    public static TilesetRecord[] FromAsset(TilesetsAsset asset)
    {
        if (asset.Count != asset.Tilesets.Count)
        {
            throw new InvalidDataException("Tileset count does not match the stored tilesets.");
        }

        return asset.Tilesets
            .Select(tileset => new TilesetRecord(
                tileset.Index,
                tileset.Blocks.Select(block => new TilesetBlock(block.Palette, block.TileWords.ToArray())).ToArray()))
            .ToArray();
    }

    public static DrawingsAsset ToAsset(DrawingRecord[] drawings) =>
        new(drawings.Length, drawings.Select(ToAsset).ToArray());

    public static DrawingRecord[] FromAsset(DrawingsAsset asset)
    {
        if (asset.Count != asset.Drawings.Count)
        {
            throw new InvalidDataException("Drawing count does not match the stored drawings.");
        }

        return asset.Drawings.Select(FromAsset).ToArray();
    }

    public static DrawingAsset ToAsset(DrawingRecord drawing) =>
        new(
            drawing.Index,
            drawing.Backdrop,
            drawing.Tileset,
            drawing.Shapes.Select(shape => new OccupancyShapeAsset(
                shape.GridOffset,
                shape.Rectangle,
                shape.Alternate,
                shape.Value,
                shape.WidthOrLength,
                shape.Height)).ToArray(),
            drawing.FirstLayer.Select(ToAsset).ToArray(),
            drawing.SecondLayer.Select(ToAsset).ToArray());

    public static DrawingRecord FromAsset(DrawingAsset asset) =>
        new(
            asset.Index,
            asset.Backdrop,
            asset.Tileset,
            asset.Shapes.Select(shape => new OccupancyShape(
                shape.GridOffset,
                shape.Rectangle,
                shape.Alternate,
                shape.Value,
                shape.WidthOrLength,
                shape.Height)).ToArray(),
            asset.FirstLayer.Select(FromAsset).ToArray(),
            asset.SecondLayer.Select(FromAsset).ToArray());

    private static DrawingObjectAsset ToAsset(DrawingObject obj) =>
        new(obj.Type, obj.FlipHorizontal, obj.X, obj.Y, obj.Z);

    private static DrawingObject FromAsset(DrawingObjectAsset obj) =>
        new(obj.Type, obj.FlipHorizontal, obj.X, obj.Y, obj.Z);
}
