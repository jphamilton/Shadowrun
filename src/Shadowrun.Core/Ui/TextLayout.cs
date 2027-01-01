namespace Shadowrun.Core.Ui;

public static class TextLayout
{
    public static int Measure(string text, IReadOnlyList<byte>? widths = null)
    {
        int width = 0;
        bool bold = false;
        foreach (char ch in text)
        {
            bold = GameFont.IsBold(ch, bold);
            width += GameFont.WidthOf(ch, bold, widths);
        }

        return width;
    }

    /// <summary>
    /// Splits text into lines. Bold marks stay in the lines so the renderer can draw bold words.
    /// See docs/reverse-engineering/windows-and-font.md (Font).
    /// </summary>
    public static IReadOnlyList<string> Wrap(string text, int pixelWidth, IReadOnlyList<byte>? widths = null) =>
        Wrap([text], pixelWidth, widths);

    /// <summary>
    /// Texts printed one after the other on one line, starting on a cell. A text that ends inside a cell is
    /// followed by a gap one cell wide.
    /// </summary>
    public static string Join(params string[] parts)
    {
        string joined = string.Empty;
        foreach (string part in parts)
        {
            if (!EndsOnCell(Measure(joined)))
            {
                joined += GameFont.CellGap;
            }

            joined += part;
        }

        return joined;
    }

    /// <summary>
    /// Wraps texts that are printed one after the other, with the same gaps as <see cref="Join"/>. A line can
    /// also break where one text ends, even with no space there. <paramref name="left"/> is the pixel where
    /// each line starts.
    /// </summary>
    public static IReadOnlyList<string> Wrap(
        IReadOnlyList<string> parts,
        int pixelWidth,
        IReadOnlyList<byte>? widths = null,
        int left = 0)
    {
        if (parts.All(string.IsNullOrEmpty) || pixelWidth <= 0)
        {
            return [string.Concat(parts)];
        }

        var lines = new List<string>();
        string line = string.Empty;
        int remaining = pixelWidth;
        foreach (string text in parts.Where(part => part.Length > 0))
        {
            if (line.Length > 0 && !EndsOnCell(left + pixelWidth - remaining))
            {
                line += GameFont.CellGap;
                remaining -= GameFont.GlyphSize;
                if (remaining <= 0)
                {
                    EndLine();
                }
            }

            int index = 0;
            while (index < text.Length)
            {
                int wordEnd = text.IndexOf(' ', index);
                if (wordEnd < 0)
                {
                    wordEnd = text.Length;
                }

                bool isSpace = wordEnd == index;
                int wordWidth = isSpace
                    ? GameFont.EmptyWordWidth
                    : Measure(text[index..wordEnd], widths);
                if (wordWidth >= remaining && line.Length > 0)
                {
                    EndLine();
                    if (isSpace)
                    {
                        index++;
                    }

                    continue;
                }

                int next = isSpace ? index + 1 : wordEnd;
                line += text[index..next];
                remaining -= isSpace ? GameFont.WidthOf(' ', bold: false, widths) : wordWidth;
                index = next;
            }
        }

        if (line.Length > 0)
        {
            lines.Add(line.TrimEnd(' ', GameFont.CellGap));
        }

        return lines;

        void EndLine()
        {
            lines.Add(line.TrimEnd(' ', GameFont.CellGap));
            line = string.Empty;
            remaining = pixelWidth;
        }
    }

    private static bool EndsOnCell(int pixel) => pixel % GameFont.GlyphSize == 0;
}
