namespace Shadowrun.Core.World;

/// <summary>The layout of the picture an object shows. Columns and rows count 16-pixel parts.</summary>
public readonly record struct ObjectPicture(
    int Width,
    int Height,
    int Columns,
    int Rows,
    int OrderSide = 0,
    int OrderOffset = 0)
{
    public const int PartPixels = 16;
    private const int BaseX = 0x0600;
    private const int BaseY = 0x0C00;

    /// <summary>The top left of the picture, in room pixels.</summary>
    public (int X, int Y) Origin(PlacedObject obj) =>
        ((BaseX + obj.FineY - obj.FineX - 2 * Width) >> 2,
            (BaseY - obj.Diagonal - obj.FineZ - 2 * Height) >> 2);
}

public delegate ObjectPicture? ObjectPictureSource(PlacedObject obj);
