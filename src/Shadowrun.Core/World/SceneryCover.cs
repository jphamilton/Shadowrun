namespace Shadowrun.Core.World;

/// <summary>One 8x8 furniture tile. Bit <c>y * 8 + x</c> of the mask is set where the tile is not see-through.</summary>
public readonly record struct CoverTile(int Depth, ulong Opaque);

/// <summary>The furniture that can hide objects, by 8x8 cell of the room. Each cell lists its deepest tile first.</summary>
public sealed class SceneryCover
{
    public const int CellPixels = 8;
    public const int MaxTiles = 3;

    private readonly IReadOnlyDictionary<(int Column, int Row), CoverTile[]> _cells;

    public SceneryCover(IReadOnlyDictionary<(int Column, int Row), CoverTile[]> cells) => _cells = cells;

    public static SceneryCover Empty { get; } = new(new Dictionary<(int Column, int Row), CoverTile[]>());

    public IReadOnlyDictionary<(int Column, int Row), CoverTile[]> Cells => _cells;

    public ReadOnlySpan<CoverTile> TilesAt(int column, int row) =>
        _cells.TryGetValue((column, row), out CoverTile[]? tiles) ? tiles : [];

    /// <summary>True when the scenery hides that room pixel of an object.</summary>
    public bool Hides(PlacedObject obj, int x, int y)
    {
        if (ObjectDepth.IsAlwaysInFront(obj))
        {
            return false;
        }

        ulong bit = 1UL << ((y & (CellPixels - 1)) * CellPixels + (x & (CellPixels - 1)));
        bool behindAll = obj.DepthMode != 0;
        int depth = ObjectDepth.Of(obj);
        foreach (CoverTile tile in TilesAt(x >> 3, y >> 3))
        {
            if ((tile.Opaque & bit) != 0 && (behindAll || tile.Depth < depth))
            {
                return true;
            }
        }

        return false;
    }
}
