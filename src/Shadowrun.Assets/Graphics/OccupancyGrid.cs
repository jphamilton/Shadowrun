namespace Shadowrun.Assets.Graphics;

public sealed class OccupancyGrid
{
    public const int RowBytes = 0x80;
    public const int HiddenRows = 8;
    public const int DrawnRows = 24;
    public const int Columns = 32;
    public const int GridBytes = 0x1000;
    public const int LayerCellPixelWidth = 16;
    public const int LayerCellPixelHeight = 32;
    public const int ScreenCellPixelWidth = 32;
    public const int ScreenCellPixelHeight = 16;
    public const int StepLeft = RowBytes - 2;
    public const int StepRight = RowBytes + 2;

    private readonly byte[] _cells = new byte[GridBytes / 2];

    public byte this[int column, int drawnRow]
    {
        get
        {
            int offset = ((drawnRow + HiddenRows) * RowBytes) + column * 2;
            return _cells[offset / 2];
        }
    }

    public static OccupancyGrid Paint(IReadOnlyList<OccupancyShape> shapes)
    {
        var grid = new OccupancyGrid();
        foreach (OccupancyShape shape in shapes)
        {
            if (shape.Rectangle)
            {
                if (shape.Alternate)
                {
                    grid.PaintBorder(shape.GridOffset, shape.Value, shape.WidthOrLength, shape.Height);
                }

                grid.FillRectangle(shape.GridOffset, shape.Value, shape.WidthOrLength, shape.Height);
            }
            else
            {
                grid.Diagonal(
                    shape.GridOffset,
                    shape.Alternate ? StepRight : StepLeft,
                    shape.WidthOrLength,
                    shape.Value);
            }
        }

        return grid;
    }

    public IEnumerable<(int Column, int Row, byte Block)> PaintedDrawnCells()
    {
        for (int row = 0; row < DrawnRows; row++)
        {
            for (int column = 0; column < Columns; column++)
            {
                byte block = this[column, row];
                if (block != 0)
                {
                    yield return (column, row, block);
                }
            }
        }
    }

    private void PaintBorder(int start, byte value, byte width, byte height)
    {
        int edge = value + 1;
        if (start >= RowBytes)
        {
            Set(start - RowBytes, edge + 6);
        }

        int x = Diagonal(start - 2, StepLeft, width - 1, edge);
        edge++;
        if (x < 0xFFF)
        {
            Set(x, edge + 3);
        }

        x = (x + StepRight) & 0xFFFF;
        Diagonal(x, StepRight, height - 1, edge);
        edge++;
        x = Diagonal(start + 2, StepRight, height - 1, edge);
        edge++;
        if (x < 0xFFF)
        {
            Set(x, edge + 2);
        }

        x = (x + StepLeft) & 0xFFFF;
        x = Diagonal(x, StepLeft, width - 1, edge);
        if (x < 0xFFF)
        {
            Set(x, edge + 4);
        }
    }

    private void FillRectangle(int start, byte value, byte width, byte height)
    {
        int x = start;
        int rows = height;
        while (true)
        {
            Diagonal(x, StepLeft, width, value);
            rows--;
            if (rows < 0)
            {
                return;
            }

            Diagonal(x + RowBytes, StepLeft, width - 1, value);
            x = (x + StepRight) & 0xFFFF;
        }
    }

    private int Diagonal(int x, int step, int cells, int value)
    {
        if (cells < 0)
        {
            return x;
        }

        do
        {
            if (x < 0xFFF)
            {
                Set(x, value);
            }

            x = (x + step) & 0xFFFF;
            cells--;
        }
        while (cells >= 0);

        return x;
    }

    private void Set(int offset, int value)
    {
        if ((uint)offset >= GridBytes || (offset & 1) != 0)
        {
            return;
        }

        _cells[offset / 2] = (byte)value;
    }
}
