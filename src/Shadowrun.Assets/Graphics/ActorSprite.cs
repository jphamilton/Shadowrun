namespace Shadowrun.Assets.Graphics;

public sealed class ActorImage
{
    public ActorImage(int width, int height, int layoutWidth, int layoutHeight, byte[] rgba)
    {
        Width = width;
        Height = height;
        LayoutWidth = layoutWidth;
        LayoutHeight = layoutHeight;
        Rgba = rgba;
    }

    public int Width { get; }
    public int Height { get; }
    public int LayoutWidth { get; }
    public int LayoutHeight { get; }
    public byte[] Rgba { get; }
}

public static class ActorSprite
{
    public static (int X, int Y) Origin(int footX, int footY, int layoutWidth, int layoutHeight) =>
        (footX - ((layoutWidth * 2) >> 2), footY - ((layoutHeight * 2) >> 2));

    public static ActorImage Compose(
        ActorPictureRecord picture,
        ReadOnlySpan<byte> parts,
        ReadOnlySpan<ushort> palette)
    {
        int width = picture.Columns * SnesObjChr.PartSize;
        int height = picture.Rows * SnesObjChr.PartSize;
        byte[] rgba = new byte[width * height * 4];
        for (int column = 0; column < picture.Columns; column++)
        {
            for (int row = 0; row < picture.Rows; row++)
            {
                int cellIndex = column * picture.Rows + row;
                int part = picture.Parts[cellIndex];
                if (part < 0)
                {
                    continue;
                }

                int partOffset = part * SnesObjChr.PartPixels;
                for (int y = 0; y < SnesObjChr.PartSize; y++)
                {
                    for (int x = 0; x < SnesObjChr.PartSize; x++)
                    {
                        byte index = parts[partOffset + y * SnesObjChr.PartSize + x];
                        if (index == 0)
                        {
                            continue;
                        }

                        int dest = ((row * SnesObjChr.PartSize + y) * width + column * SnesObjChr.PartSize + x) * 4;
                        WriteColor(rgba, dest, index, palette);
                    }
                }
            }
        }

        return new ActorImage(width, height, picture.Width, picture.Height, rgba);
    }

    /// <summary>Colours a flat picture of colour indices, such as a pointer.</summary>
    public static byte[] Colour(ReadOnlySpan<byte> indices, ReadOnlySpan<ushort> palette)
    {
        var rgba = new byte[indices.Length * 4];
        for (int pixel = 0; pixel < indices.Length; pixel++)
        {
            if (indices[pixel] != 0)
            {
                WriteColor(rgba, pixel * 4, indices[pixel], palette);
            }
        }

        return rgba;
    }

    /// <summary>Index 0 is transparent and is not stored, so a palette row starts with colour 1.</summary>
    private static void WriteColor(byte[] rgba, int dest, byte index, ReadOnlySpan<ushort> palette)
    {
        ColorRgb color = SnesPalette.ToRgb(palette[index - 1]);
        rgba[dest] = color.R;
        rgba[dest + 1] = color.G;
        rgba[dest + 2] = color.B;
        rgba[dest + 3] = 255;
    }
}
