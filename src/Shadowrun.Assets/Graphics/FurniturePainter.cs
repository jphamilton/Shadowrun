using Shadowrun.Core.World;

namespace Shadowrun.Assets.Graphics;

public static class FurniturePainter
{
    public const int FootPixelXBias = 384;
    public const int FootPixelYBias = 768;
    private const int PackedClipLow = 0x2000;
    private const int PackedClipHigh = 0x8000;
    private const int LayerRowBias = 32;

    public static void Draw(
        byte[] map,
        DrawingRecord drawing,
        IReadOnlyList<ObjectTypeRecord> types,
        IReadOnlyList<ObjectGraphicRecord> graphics,
        ReadOnlySpan<byte> decodedTiles,
        IReadOnlyList<ushort[]> palettes)
    {
        DrawLayer(map, drawing.FirstLayer, int.MaxValue, types, graphics, decodedTiles, palettes);
        DrawLayer(map, drawing.SecondLayer, SceneryCover.MaxTiles, types, graphics, decodedTiles, palettes);
    }

    /// <summary>Lists the tiles that can hide objects. Only the second layer can.</summary>
    public static SceneryCover Cover(
        DrawingRecord drawing,
        IReadOnlyList<ObjectTypeRecord> types,
        IReadOnlyList<ObjectGraphicRecord> graphics,
        ReadOnlySpan<byte> decodedTiles,
        IReadOnlyList<ushort[]> palettes) =>
        new(StackTiles(drawing.SecondLayer, SceneryCover.MaxTiles, types, graphics, decodedTiles, palettes)
            .ToDictionary(
                cell => (cell.Key.X / SceneryCover.CellPixels, cell.Key.Y / SceneryCover.CellPixels),
                cell => cell.Value.Select(tile => new CoverTile(tile.Depth, OpaqueMask(tile.Pixels))).ToArray()));

    private static ulong OpaqueMask(byte[] pixels)
    {
        ulong mask = 0;
        for (int pixel = 0; pixel < pixels.Length; pixel++)
        {
            if (pixels[pixel] != 0)
            {
                mask |= 1UL << pixel;
            }
        }

        return mask;
    }

    public static (int X, int Y) FootPixels(int x, int y, int z) =>
        (4 * (y - x) + FootPixelXBias, FootPixelYBias - 2 * (x + y) - 8 * z);

    private static void DrawLayer(
        byte[] map,
        IReadOnlyList<DrawingObject> objects,
        int maxTiles,
        IReadOnlyList<ObjectTypeRecord> types,
        IReadOnlyList<ObjectGraphicRecord> graphics,
        ReadOnlySpan<byte> decodedTiles,
        IReadOnlyList<ushort[]> palettes)
    {
        foreach (((int x, int y), List<StackedTile> stack) in
            StackTiles(objects, maxTiles, types, graphics, decodedTiles, palettes))
        {
            foreach (StackedTile tile in stack)
            {
                BlitTile(map, x, y, tile.Pixels, tile.Palette);
            }
        }
    }

    /// <summary>Piles up the tiles of each cell, deepest first, and keeps the ones nearest the front.</summary>
    private static Dictionary<(int X, int Y), List<StackedTile>> StackTiles(
        IReadOnlyList<DrawingObject> objects,
        int maxTiles,
        IReadOnlyList<ObjectTypeRecord> types,
        IReadOnlyList<ObjectGraphicRecord> graphics,
        ReadOnlySpan<byte> decodedTiles,
        IReadOnlyList<ushort[]> palettes)
    {
        var cells = new Dictionary<(int X, int Y), List<StackedTile>>();
        int order = 0;
        foreach (DrawingObject obj in objects)
        {
            if ((uint)obj.Type >= (uint)types.Count)
            {
                throw new InvalidDataException($"Furniture type {obj.Type} is outside the object table.");
            }

            CollectObject(cells, ref order, obj, types[obj.Type], graphics, decodedTiles, palettes);
        }

        foreach (List<StackedTile> stack in cells.Values)
        {
            stack.Sort(static (left, right) =>
            {
                int depth = right.Depth.CompareTo(left.Depth);
                return depth != 0 ? depth : right.Order.CompareTo(left.Order);
            });
            stack.RemoveRange(0, Math.Max(0, stack.Count - maxTiles));
        }

        return cells;
    }

    private static void CollectObject(
        Dictionary<(int X, int Y), List<StackedTile>> cells,
        ref int order,
        DrawingObject obj,
        ObjectTypeRecord type,
        IReadOnlyList<ObjectGraphicRecord> graphics,
        ReadOnlySpan<byte> decodedTiles,
        IReadOnlyList<ushort[]> palettes)
    {
        int packed = Project(obj.X, obj.Y, obj.Z);
        packed = (packed + (obj.FlipHorizontal ? type.HotspotFlipped : type.Hotspot)) & 0xFFFF;
        int objectDepth = ObjectDepth(obj.X, obj.Y) + type.DepthBias;
        foreach (ObjectPart part in type.Parts)
        {
            if ((uint)part.Graphic >= (uint)graphics.Count)
            {
                throw new InvalidDataException($"Furniture graphic {part.Graphic} is outside the graphic table.");
            }

            ObjectGraphicRecord graphic = graphics[part.Graphic];
            if (graphic.Palette >= palettes.Count)
            {
                throw new InvalidDataException($"Furniture palette row {graphic.Palette} is outside the background table.");
            }

            int cell = (packed + part.Column) & 0xFFFF;
            int rowStep = part.Row << 8;
            cell = obj.FlipHorizontal ? (cell - rowStep) & 0xFFFF : (cell + rowStep) & 0xFFFF;
            bool flip = part.FlipHorizontal ^ obj.FlipHorizontal;
            int rowStart = cell;
            int partDepth = objectDepth + part.Depth;
            ushort[] palette = palettes[graphic.Palette];
            for (int row = 0; row < graphic.Rows; row++)
            {
                cell = rowStart;
                for (int column = 0; column < graphic.Columns; column++)
                {
                    ObjectGraphicCell graphicCell = graphic.Cells[row * graphic.Columns + column];
                    if (graphicCell.Tile != 0 && TryScreenPixel(cell, out int px, out int py))
                    {
                        ushort word = flip ? (ushort)(graphicCell.Tile ^ OccupancyChr.FlipHorizontal) : graphicCell.Tile;
                        var stacked = new StackedTile(
                            partDepth + graphicCell.Depth,
                            order++,
                            OccupancyChr.DecodeTileWord(decodedTiles, word),
                            palette);
                        if (!cells.TryGetValue((px, py), out List<StackedTile>? stack))
                        {
                            stack = [];
                            cells[(px, py)] = stack;
                        }

                        stack.Add(stacked);
                    }

                    cell = (cell + 2) & 0xFFFF;
                }

                rowStart = flip ? (rowStart - 0x100) & 0xFFFF : (rowStart + 0x100) & 0xFFFF;
            }
        }
    }

    private static int ObjectDepth(int x, int y) => ((x + y) * 4 & 0xFFFF) >> 1;

    private readonly record struct StackedTile(int Depth, int Order, byte[] Pixels, ushort[] Palette);

    private static int Project(int x, int y, int z)
    {
        int fineX = (x * 4) & 0xFFFF;
        int fineY = (y * 4) & 0xFFFF;
        int fineZ = (z * 8) & 0xFFFF;
        int depth = ObjectDepth(x, y);
        int row = (depth + fineZ - 0x300) & 0xFFFF;
        row = ((row ^ 0xFFFF) + 1) & 0xFFFF;
        row >>= 3;
        if ((row & 0x1000) != 0)
        {
            row |= 0xE000;
        }

        int packed = (row << 1) & 0xFFFF;
        int column = ((fineY - fineX + 0x280) & 0xFFFF) >> 3;
        packed = (packed + (((column & 0xFF) << 8) | ((column >> 8) & 0xFF))) & 0xFFFF;
        return packed;
    }

    private static bool TryScreenPixel(int packed, out int px, out int py)
    {
        px = 0;
        py = 0;
        if (packed < PackedClipLow || packed >= PackedClipHigh || (packed & 0x80) != 0)
        {
            return false;
        }

        int layerColumn = (packed & 0x7F) / 2;
        int layerRow = (packed >> 8) - LayerRowBias;
        px = layerRow * LinearPlanar4bpp.TileWidth;
        py = layerColumn * LinearPlanar4bpp.TileHeight;
        return true;
    }

    private static void BlitTile(byte[] map, int originX, int originY, byte[] pixels, ushort[] palette)
    {
        for (int y = 0; y < LinearPlanar4bpp.TileHeight; y++)
        {
            int destY = originY + y;
            if ((uint)destY >= FloorComposer.MapHeight)
            {
                continue;
            }

            for (int x = 0; x < LinearPlanar4bpp.TileWidth; x++)
            {
                int destX = originX + x;
                if ((uint)destX >= FloorComposer.MapWidth)
                {
                    continue;
                }

                int index = pixels[y * LinearPlanar4bpp.TileWidth + x];
                if (index == 0)
                {
                    continue;
                }

                ColorRgb color = SnesPalette.ToRgb(palette[index]);
                int dest = (destY * FloorComposer.MapWidth + destX) * 4;
                map[dest] = color.R;
                map[dest + 1] = color.G;
                map[dest + 2] = color.B;
                map[dest + 3] = 255;
            }
        }
    }
}
