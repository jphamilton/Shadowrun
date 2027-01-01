namespace Shadowrun.Core.World;

public static class OnScreen
{
    public const ushort Flag = 0x0004;
    public const int Right = 248;
    public const int Bottom = 216;
    public const int Margin = 8;

    /// <summary>
    /// Tests the edges of the picture. The far edges count whole 16-pixel parts and may be a margin past the screen.
    /// </summary>
    public static bool Contains(PlacedObject obj, ObjectPicture picture, int cameraX, int cameraY)
    {
        (int x, int y) = picture.Origin(obj);
        int left = x - (cameraX >> RoomCamera.PixelShift);
        int top = y - (cameraY >> RoomCamera.PixelShift);
        return left < Right
            && top < Bottom
            && left + (picture.Columns * ObjectPicture.PartPixels) + Margin >= 0
            && top + (picture.Rows * ObjectPicture.PartPixels) + Margin >= 0;
    }
}
