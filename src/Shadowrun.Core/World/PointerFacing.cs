namespace Shadowrun.Core.World;

/// <summary>The way Jake faces while a pointer is open.</summary>
public static class PointerFacing
{
    // Quarter pixels, measured from a point on Jake's body.
    public const int BodyBaseX = 0x05EC;
    public const int BodyBaseY = 0x0BAB;

    public static int Toward(PlacedObject jake, ActionPointer pointer, int cameraX, int cameraY)
    {
        int bodyX = BodyBaseX + jake.FineY - jake.FineX - cameraX;
        int bodyY = BodyBaseY - jake.Diagonal - jake.FineZ - cameraY;
        return FromOffset((pointer.PixelX << 2) - bodyX, (pointer.PixelY << 2) - bodyY);
    }

    /// <summary>Screen offset from Jake to the pointer; right and down are positive.</summary>
    public static int FromOffset(int right, int down)
    {
        int across = Math.Abs(right);
        int along = Math.Abs(down);
        if (along >> 1 >= across)
        {
            return down > 0 ? 5 : 1;
        }

        if (across >> 1 >= along)
        {
            return right > 0 ? 7 : 3;
        }

        return right > 0
            ? (down > 0 ? 6 : 0)
            : (down > 0 ? 4 : 2);
    }
}
