using Shadowrun.Assets.Catalog;

namespace Shadowrun.Assets.Graphics;

/// <summary>Finds and recolours the pixels of a composed room that belong to its colour cycles.</summary>
public sealed class SceneryCycleMap
{
    private const int BackwardBit = 0x8000;
    private const int ColorMask = 0x0F;

    private readonly PaletteCycleAsset[] _cycles;
    private readonly List<(int Offset, int Color)>[] _pixels;

    private SceneryCycleMap(PaletteCycleAsset[] cycles, List<(int Offset, int Color)>[] pixels)
    {
        _cycles = cycles;
        _pixels = pixels;
    }

    public IReadOnlyList<PaletteCycleAsset> Cycles => _cycles;

    /// <summary>Every cycle in a room copies as many colours as the first one does, never more than its own.</summary>
    public int ColorCount(int cycle) => ColorCount(_cycles, cycle);

    public int PixelCount(int cycle) => _pixels[cycle].Count;

    public static bool IsBackward(PaletteCycleAsset cycle) => (cycle.FirstColor & BackwardBit) != 0;

    /// <summary>Lists the cycles a drawing uses, in the order it first uses them.</summary>
    public static PaletteCycleAsset[] Find(
        DrawingRecord drawing,
        TilesetRecord tileset,
        IReadOnlyList<ObjectTypeRecord> types,
        IReadOnlyList<ObjectGraphicRecord> graphics,
        IReadOnlyList<PaletteCycleAsset> cycles,
        int limit)
    {
        IEnumerable<int> floor = OccupancyGrid.Paint(drawing.Shapes)
            .PaintedDrawnCells()
            .Select(cell => (int)tileset.Blocks[cell.Item3].Palette);
        IEnumerable<int> furniture = drawing.FirstLayer
            .Concat(drawing.SecondLayer)
            .SelectMany(obj => types[obj.Type].Parts)
            .Select(part => (int)graphics[part.Graphic].Palette);
        return floor
            .Concat(furniture)
            .Distinct()
            .Select(row => cycles.FirstOrDefault(cycle => cycle.Palette == row))
            .OfType<PaletteCycleAsset>()
            .Take(limit)
            .ToArray();
    }

    public static SceneryCycleMap Create(
        DrawingRecord drawing,
        TilesetRecord tileset,
        ReadOnlySpan<byte> decodedTiles,
        int paletteRows,
        IReadOnlyList<ObjectTypeRecord> types,
        IReadOnlyList<ObjectGraphicRecord> graphics,
        PaletteCycleAsset[] cycles)
    {
        var pixels = cycles.Select(_ => new List<(int Offset, int Color)>()).ToArray();
        if (cycles.Length == 0)
        {
            return new SceneryCycleMap(cycles, pixels);
        }

        // Compose the room once more in black, with a distinct red level for each cycling colour.
        ushort[][] markers = Enumerable.Range(0, paletteRows)
            .Select(_ => new ushort[SnesPalette.ColorsPerRow])
            .ToArray();
        var owners = new List<(int Cycle, int Color)>();
        for (int cycle = 0; cycle < cycles.Length; cycle++)
        {
            int first = cycles[cycle].FirstColor & ColorMask;
            for (int color = 0; color < ColorCount(cycles, cycle); color++)
            {
                owners.Add((cycle, color));
                markers[cycles[cycle].Palette][first + color] = (ushort)owners.Count;
            }
        }

        byte[] marked = FloorComposer.ComposeMap(
            drawing with { Backdrop = 0 },
            tileset,
            decodedTiles,
            markers,
            types,
            graphics).Rgba;
        for (int offset = 0; offset < marked.Length; offset += 4)
        {
            int marker = marked[offset] >> 3;
            if (marker != 0)
            {
                (int cycle, int color) = owners[marker - 1];
                pixels[cycle].Add((offset, color));
            }
        }

        return new SceneryCycleMap(cycles, pixels);
    }

    private static int ColorCount(PaletteCycleAsset[] cycles, int cycle) =>
        Math.Min(cycles[0].Length, cycles[cycle].Length) / 2;

    public ColorRgb ColorAt(int cycle, int step, int color)
    {
        int offset = (step + color) * 2;
        IReadOnlyList<byte> colors = _cycles[cycle].Colors;
        return SnesPalette.ToRgb((ushort)(colors[offset] | (colors[offset + 1] << 8)));
    }

    public void Apply(byte[] rgba, int cycle, int step)
    {
        foreach ((int offset, int color) in _pixels[cycle])
        {
            ColorRgb value = ColorAt(cycle, step, color);
            rgba[offset] = value.R;
            rgba[offset + 1] = value.G;
            rgba[offset + 2] = value.B;
        }
    }
}
