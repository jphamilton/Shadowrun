namespace Shadowrun.Assets.Graphics;

/// <summary>A decoded background layer. Each pixel is a palette index, and 0 shows what is behind it.</summary>
internal sealed class TileLayer
{
    public const int TileSize = 8;
    private const int SectionColumns = 32;
    private const int SectionRows = 32;

    private readonly byte[] _pixels;
    private readonly bool[] _front;
    private readonly int _columns;

    private TileLayer(int columns, int rows)
    {
        _columns = columns;
        Width = columns * TileSize;
        Height = rows * TileSize;
        _pixels = new byte[Width * Height];
        _front = new bool[columns * rows];
    }

    public int Width { get; }
    public int Height { get; }

    /// <summary>Decodes 32×32 map sections laid side by side.</summary>
    public static TileLayer Decode(IReadOnlyList<byte[]> sections, ReadOnlySpan<byte> tiles, bool fourColours)
    {
        var layer = new TileLayer(SectionColumns * sections.Count, SectionRows);
        for (int section = 0; section < sections.Count; section++)
        {
            byte[] map = sections[section];
            for (int cell = 0; cell < map.Length / 2; cell++)
            {
                int column = section * SectionColumns + cell % SectionColumns;
                int row = cell / SectionColumns;
                ushort word = SnesPalette.ReadWord(map, cell * 2);
                layer._front[row * layer._columns + column] = (word & 0x2000) != 0;
                byte[] tile = DecodeTile(word, tiles, fourColours);
                for (int y = 0; y < TileSize; y++)
                {
                    tile.AsSpan(y * TileSize, TileSize)
                        .CopyTo(layer._pixels.AsSpan((row * TileSize + y) * layer.Width + column * TileSize));
                }
            }
        }

        return layer;
    }

    /// <summary>Decodes one map word into palette indices.</summary>
    public static byte[] DecodeTile(ushort word, ReadOnlySpan<byte> tiles, bool fourColours)
    {
        byte[] pixels = new byte[TileSize * TileSize];
        int size = fourColours ? InterleavedPlanar2bpp.TileBytes : SnesObjChr.TileBytes;
        int start = (word & 0x3FF) * size;
        if (start + size > tiles.Length)
        {
            return pixels;
        }

        ReadOnlySpan<byte> source = tiles.Slice(start, size);
        byte[] decoded = new byte[pixels.Length];
        if (fourColours)
        {
            decoded = InterleavedPlanar2bpp.DecodeTile(source);
        }
        else
        {
            SnesObjChr.DecodeTile(source, decoded, TileSize, 0, 0);
        }

        int palette = ((word >> 10) & 7) * (fourColours ? 4 : 16);
        int flipX = (word & 0x4000) != 0 ? TileSize - 1 : 0;
        int flipY = (word & 0x8000) != 0 ? TileSize - 1 : 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            byte colour = decoded[(i / TileSize ^ flipY) * TileSize + (i % TileSize ^ flipX)];
            pixels[i] = colour == 0 ? (byte)0 : (byte)(palette + colour);
        }

        return pixels;
    }

    public byte this[int x, int y] => _pixels[y * Width + x];

    public bool IsFront(int x, int y) => _front[y / TileSize * _columns + x / TileSize];
}
