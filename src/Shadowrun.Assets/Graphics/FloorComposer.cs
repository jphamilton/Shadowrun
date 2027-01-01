namespace Shadowrun.Assets.Graphics;

public sealed class FloorImage
{
    public FloorImage(int width, int height, byte[] rgba, ColorRgb backdrop)
    {
        Width = width;
        Height = height;
        Rgba = rgba;
        Backdrop = backdrop;
    }

    public int Width { get; }
    public int Height { get; }
    public byte[] Rgba { get; }
    public ColorRgb Backdrop { get; }
}

public readonly record struct FloorCellOrigin(int Column, int DrawnRow, byte Block, int ViewX, int ViewY);

public sealed class FloorScene
{
    public FloorScene(FloorImage image, IReadOnlyList<FloorCellOrigin> cells)
    {
        Image = image;
        Cells = cells;
    }

    public FloorImage Image { get; }
    public IReadOnlyList<FloorCellOrigin> Cells { get; }
}

public static class FloorComposer
{
    public const int ViewWidth = 256;
    public const int ViewHeight = 224;
    public const int ScreenCellWidth = 32;
    public const int ScreenCellHeight = 16;
    public const int MapWidth = OccupancyGrid.DrawnRows * ScreenCellWidth;
    public const int MapHeight = OccupancyGrid.Columns * ScreenCellHeight;
    public const int MorgueViewX = 317;
    public const int MorgueViewY = 141;

    public static FloorImage Compose(
        DrawingRecord drawing,
        TilesetRecord tileset,
        ReadOnlySpan<byte> decodedTiles,
        IReadOnlyList<ushort[]> palettes,
        int? viewX = null,
        int? viewY = null) =>
        ComposeScene(drawing, tileset, decodedTiles, palettes, viewX, viewY).Image;

    public static FloorImage ComposeMap(
        DrawingRecord drawing,
        TilesetRecord tileset,
        ReadOnlySpan<byte> decodedTiles,
        IReadOnlyList<ushort[]> palettes,
        IReadOnlyList<ObjectTypeRecord>? types = null,
        IReadOnlyList<ObjectGraphicRecord>? graphics = null) =>
        PaintMap(drawing, tileset, decodedTiles, palettes, types, graphics).Image;

    public static FloorScene ComposeScene(
        DrawingRecord drawing,
        TilesetRecord tileset,
        ReadOnlySpan<byte> decodedTiles,
        IReadOnlyList<ushort[]> palettes,
        int? viewX = null,
        int? viewY = null,
        IReadOnlyList<ObjectTypeRecord>? types = null,
        IReadOnlyList<ObjectGraphicRecord>? graphics = null)
    {
        (FloorImage map, List<(int Column, int Row, byte Block)> painted, ColorRgb backdrop) =
            PaintMap(drawing, tileset, decodedTiles, palettes, types, graphics);
        (byte[] view, int originXView, int originYView) = CropToView(map.Rgba, backdrop, viewX, viewY);
        var cells = painted
            .Select(cell => new FloorCellOrigin(
                cell.Column,
                cell.Row,
                cell.Block,
                cell.Row * ScreenCellWidth - originXView,
                cell.Column * ScreenCellHeight - originYView))
            .ToArray();
        return new FloorScene(new FloorImage(ViewWidth, ViewHeight, view, backdrop), cells);
    }

    public static byte[] Crop(FloorImage map, int viewX, int viewY) =>
        CropToView(map.Rgba, map.Backdrop, viewX, viewY).View;

    private static (FloorImage Image, List<(int Column, int Row, byte Block)> Painted, ColorRgb Backdrop) PaintMap(
        DrawingRecord drawing,
        TilesetRecord tileset,
        ReadOnlySpan<byte> decodedTiles,
        IReadOnlyList<ushort[]> palettes,
        IReadOnlyList<ObjectTypeRecord>? types,
        IReadOnlyList<ObjectGraphicRecord>? graphics)
    {
        if (drawing.Tileset != tileset.Index)
        {
            throw new InvalidDataException("Drawing tileset does not match the loaded tileset.");
        }

        OccupancyGrid grid = OccupancyGrid.Paint(drawing.Shapes);
        ColorRgb backdrop = SnesPalette.ToRgb(drawing.Backdrop);
        byte[] map = new byte[MapWidth * MapHeight * 4];
        Fill(map, backdrop);
        var painted = new List<(int Column, int Row, byte Block)>();

        foreach ((int column, int row, byte blockIndex) in grid.PaintedDrawnCells())
        {
            if (blockIndex >= tileset.Blocks.Count)
            {
                throw new InvalidDataException($"Occupancy block {blockIndex} is outside tileset {tileset.Index}.");
            }

            TilesetBlock block = tileset.Blocks[blockIndex];
            if (block.Palette >= palettes.Count)
            {
                throw new InvalidDataException($"Palette row {block.Palette} is outside the background table.");
            }

            painted.Add((column, row, blockIndex));
            ushort[] palette = palettes[block.Palette];
            int originX = row * ScreenCellWidth;
            int originY = column * ScreenCellHeight;
            for (int slot = 0; slot < TilesetRom.WordsPerBlock; slot++)
            {
                ushort tileWord = block.TileWords[slot];
                if (tileWord == 0)
                {
                    continue;
                }

                int layerColumn = slot / 4;
                int layerRow = slot % 4;
                byte[] pixels = OccupancyChr.DecodeTileWord(decodedTiles, tileWord);
                BlitTile(
                    map,
                    originX + layerRow * LinearPlanar4bpp.TileWidth,
                    originY + layerColumn * LinearPlanar4bpp.TileHeight,
                    pixels,
                    palette);
            }
        }

        if (types is not null && graphics is not null)
        {
            FurniturePainter.Draw(map, drawing, types, graphics, decodedTiles, palettes);
        }

        return (new FloorImage(MapWidth, MapHeight, map, backdrop), painted, backdrop);
    }

    private static void BlitTile(byte[] map, int originX, int originY, byte[] pixels, ushort[] palette)
    {
        for (int y = 0; y < LinearPlanar4bpp.TileHeight; y++)
        {
            for (int x = 0; x < LinearPlanar4bpp.TileWidth; x++)
            {
                int index = pixels[y * LinearPlanar4bpp.TileWidth + x];
                if (index == 0)
                {
                    continue;
                }

                ColorRgb color = SnesPalette.ToRgb(palette[index]);
                int dest = ((originY + y) * MapWidth + originX + x) * 4;
                map[dest] = color.R;
                map[dest + 1] = color.G;
                map[dest + 2] = color.B;
                map[dest + 3] = 255;
            }
        }
    }

    private static (byte[] View, int OriginX, int OriginY) CropToView(
        byte[] map,
        ColorRgb backdrop,
        int? viewX,
        int? viewY)
    {
        byte[] view = new byte[ViewWidth * ViewHeight * 4];
        Fill(view, backdrop);

        int originX;
        int originY;
        if (viewX is int fixedX && viewY is int fixedY)
        {
            originX = fixedX;
            originY = fixedY;
        }
        else
        {
            int minX = MapWidth;
            int minY = MapHeight;
            int maxX = -1;
            int maxY = -1;
            for (int y = 0; y < MapHeight; y++)
            {
                for (int x = 0; x < MapWidth; x++)
                {
                    int i = (y * MapWidth + x) * 4;
                    if (map[i] == backdrop.R && map[i + 1] == backdrop.G && map[i + 2] == backdrop.B)
                    {
                        continue;
                    }

                    minX = Math.Min(minX, x);
                    minY = Math.Min(minY, y);
                    maxX = Math.Max(maxX, x);
                    maxY = Math.Max(maxY, y);
                }
            }

            if (maxX < minX)
            {
                return (view, 0, 0);
            }

            int floorWidth = maxX - minX + 1;
            int floorHeight = maxY - minY + 1;
            originX = minX - Math.Max(0, (ViewWidth - floorWidth) / 2);
            originY = minY - Math.Max(0, (ViewHeight - floorHeight) / 2);
        }

        for (int y = 0; y < ViewHeight; y++)
        {
            int sourceY = originY + y;
            if ((uint)sourceY >= MapHeight)
            {
                continue;
            }

            for (int x = 0; x < ViewWidth; x++)
            {
                int sourceX = originX + x;
                if ((uint)sourceX >= MapWidth)
                {
                    continue;
                }

                int source = (sourceY * MapWidth + sourceX) * 4;
                int dest = (y * ViewWidth + x) * 4;
                view[dest] = map[source];
                view[dest + 1] = map[source + 1];
                view[dest + 2] = map[source + 2];
                view[dest + 3] = 255;
            }
        }

        return (view, originX, originY);
    }

    private static void Fill(byte[] rgba, ColorRgb color)
    {
        for (int i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = color.R;
            rgba[i + 1] = color.G;
            rgba[i + 2] = color.B;
            rgba[i + 3] = 255;
        }
    }
}
