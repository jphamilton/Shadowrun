namespace Shadowrun.Core.Matrix;

public sealed class MatrixCatalog
{
    public const int SystemCount = 17;
    public const int LoginCount = 6;

    public MatrixCatalog(
        IReadOnlyList<MatrixSystemMap> systems,
        IReadOnlyList<string> texts,
        IReadOnlyList<int> loginTexts)
    {
        if (systems.Count != SystemCount)
        {
            throw new ArgumentException($"Matrix catalog needs {SystemCount} system maps.", nameof(systems));
        }

        Systems = systems;
        Texts = texts;
        LoginTexts = loginTexts;
    }

    public IReadOnlyList<MatrixSystemMap> Systems { get; }
    /// <summary>The messages with their command letters: 1 to 3 colour, 4 new line, 5 wait, 6 step back.</summary>
    public IReadOnlyList<string> Texts { get; }
    public IReadOnlyList<int> LoginTexts { get; }
}

public sealed class MatrixSystemMap
{
    public const int Size = 32;

    /// <summary>The colours of every tile that changes during a run.</summary>
    public const byte ChangedPalette = 4;

    public MatrixSystemMap(int system, int startColumn, int startRow, IReadOnlyList<ushort> tiles, IReadOnlyList<byte> palettes)
    {
        if (tiles.Count != Size * Size || palettes.Count != tiles.Count)
        {
            throw new ArgumentException("A Matrix map is 32 by 32 tiles.", nameof(tiles));
        }

        System = system;
        StartColumn = startColumn;
        StartRow = startRow;
        Tiles = [.. tiles];
        Palettes = [.. palettes];
    }

    public int System { get; }
    public int StartColumn { get; }
    public int StartRow { get; }
    public ushort[] Tiles { get; }
    public byte[] Palettes { get; }

    public ushort this[int column, int row] =>
        InBounds(column, row) ? Tiles[row * Size + column] : (ushort)0;

    public void Set(int column, int row, ushort tile)
    {
        if (InBounds(column, row))
        {
            Tiles[row * Size + column] = tile;
            Palettes[row * Size + column] = ChangedPalette;
        }
    }

    public MatrixSystemMap Copy() => new(System, StartColumn, StartRow, Tiles, Palettes);

    public static bool InBounds(int column, int row) =>
        (uint)column < Size && (uint)row < Size;
}
