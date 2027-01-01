namespace Shadowrun.Core.Ui;

public static class GameFont
{
    public const int GlyphSize = 8;
    public const byte BoldMark = (byte)'|';
    public const byte BoldPlaceholder = 0x1A;
    public const int EmptyWordWidth = 5;
    public const int BoldExtra = 1;

    /// <summary>A blank one cell wide. It also fills the gap between two texts printed in turn.</summary>
    public const char CellGap = '\b';

    public static readonly byte[] UsaWidths =
    [
        0, 1, 2, 3, 4, 5, 6, 7, 8, 0, 0, 0, 0, 6, 8, 8,
        8, 8, 8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 7, 7,
        6, 2, 4, 6, 6, 6, 6, 3, 3, 3, 7, 4, 3, 4, 2, 6,
        6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 2, 3, 4, 4, 4, 6,
        6, 6, 6, 6, 6, 6, 6, 6, 6, 4, 6, 6, 6, 6, 6, 6,
        6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 4, 6, 4, 4, 6,
        3, 6, 6, 6, 6, 6, 5, 6, 6, 3, 4, 5, 3, 6, 6, 6,
        6, 6, 5, 6, 5, 6, 6, 6, 6, 6, 6, 4, 0, 4, 5, 6
    ];

    /// <summary>Bold lasts from its mark to the end of that word.</summary>
    public static bool IsBold(char ch, bool bold) => ch == BoldMark || (bold && ch is not (' ' or CellGap));

    public static int WidthOf(char ch, bool bold, IReadOnlyList<byte>? widths = null)
    {
        if (ch == BoldMark)
        {
            return BoldExtra;
        }

        IReadOnlyList<byte> table = widths ?? UsaWidths;
        int code = ch;
        int width = (uint)code < (uint)table.Count ? table[code] : GlyphSize;
        return bold ? width + BoldExtra : width;
    }

    /// <summary>
    /// One glyph row placed at the pen: bit 7 is the pen column. Stored glyphs are right-aligned
    /// in their cell, so the row moves left by <c>8 - advance</c>; bold ORs in a copy one pixel left.
    /// See docs/reverse-engineering/windows-and-font.md (Font).
    /// </summary>
    public static byte PlaceRow(byte row, int advance, bool bold)
    {
        int bits = bold ? (row | (row << 1)) & 0xFF : row;
        int shift = Math.Max(0, GlyphSize - advance);
        return (byte)((bits << shift) & 0xFF);
    }
}
