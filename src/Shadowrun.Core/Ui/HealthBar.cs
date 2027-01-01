namespace Shadowrun.Core.Ui;

/// <summary>One 8×8 cell of the bar: a window style tile and whether it is flipped.</summary>
public readonly record struct BarCell(int Column, int Row, int Tile, bool FlipX, bool FlipY);

/// <summary>Jake's health bar. It ends at a fixed cell on the right and grows to the left with his maximum.</summary>
public static class HealthBar
{
    public const int EndColumn = 30;
    public const int TopRow = 1;
    public const int HealthPerCell = 20;
    private const int HalfCell = HealthPerCell / 2;

    private const int CornerTile = 4;
    private const int EdgeTile = 5;
    private const int HalfCornerTile = 6;
    private const int EndTile = 7;
    private const int EmptyTile = 8;
    private const int FullTile = 0x10;
    private const int FullHalfTile = 0x15;

    // The tile of the cell where the red ends, by how much of that cell is left.
    private static readonly int[] PartTiles = [8, 8, 9, 9, 10, 10, 10, 11, 11, 12, 12, 13, 13, 13, 14, 14, 14, 15, 15, 16];

    // The same for the half cell at the left end.
    private static readonly int[] HalfPartTiles = [17, 17, 18, 18, 19, 19, 19, 20, 20, 21, 21];

    public static IReadOnlyList<BarCell> Cells(int health, int maxHealth)
    {
        health = Math.Clamp(health, 0, maxHealth);
        int wholeCells = maxHealth / HealthPerCell;
        bool hasHalf = maxHealth % HealthPerCell != 0;
        int leftColumn = EndColumn - 1 - wholeCells;

        var cells = new List<BarCell>();
        AddColumn(cells, EndColumn, CornerTile, EndTile, flipX: true);
        int[] body = Body(health, wholeCells, hasHalf);
        for (int i = 0; i < wholeCells; i++)
        {
            AddColumn(cells, EndColumn - 1 - i, EdgeTile, body[i], flipX: false);
        }

        AddColumn(cells, leftColumn, hasHalf ? HalfCornerTile : CornerTile, hasHalf ? body[wholeCells] : EndTile, flipX: false);
        return cells;
    }

    /// <summary>Middle tiles from right to left. Health is lost from the right.</summary>
    private static int[] Body(int health, int wholeCells, bool hasHalf)
    {
        var body = new int[wholeCells + 1];
        Array.Fill(body, FullTile, 0, wholeCells);
        body[wholeCells] = FullHalfTile;

        int rounded = health + HealthPerCell - 1 - (hasHalf ? HalfCell : 0);
        int emptyCells = wholeCells - rounded / HealthPerCell;
        Array.Fill(body, EmptyTile, 0, emptyCells);
        if (hasHalf && health <= HalfCell)
        {
            body[emptyCells] = HalfPartTiles[health];
        }
        else if (health > 0)
        {
            body[emptyCells] = PartTiles[rounded % HealthPerCell];
        }

        return body;
    }

    private static void AddColumn(List<BarCell> cells, int column, int edge, int middle, bool flipX)
    {
        cells.Add(new BarCell(column, TopRow, edge, flipX, FlipY: false));
        cells.Add(new BarCell(column, TopRow + 1, middle, flipX, FlipY: false));
        cells.Add(new BarCell(column, TopRow + 2, edge, flipX, FlipY: true));
    }
}
