namespace Shadowrun.Core.World;

/// <summary>Decides whether an object stands in front of the scenery or behind it.</summary>
public static class ObjectDepth
{
    /// <summary>The object was last drawn in front of scenery only.</summary>
    public const ushort FrontFlag = 0x0200;

    /// <summary>The object was last drawn with scenery behind it, or was off the screen.</summary>
    public const ushort SceneryBehindFlag = 0x0800;

    public const ushort AlwaysBehind = 0x0001;
    public const ushort AlwaysInFront = 0x8001;

    private const ushort FrontBit = 0x8000;
    private const ushort KeptBits = 0x7FFE;

    /// <summary>On the same scale as furniture depth. Lower is nearer the front.</summary>
    public static int Of(PlacedObject obj) => obj.Diagonal >> 2;

    public static bool IsAlwaysInFront(PlacedObject obj) => (obj.DepthMode & FrontBit) != 0;

    public static ushort ModeFor(byte actorFlags) =>
        (ushort)(((actorFlags & 0x40) << 9) | (actorFlags >> 7));

    /// <summary>Keeps the object where it was last drawn, such as a body on the floor.</summary>
    public static void Fix(PlacedObject obj)
    {
        if ((obj.Flags & SceneryBehindFlag) != 0)
        {
            return;
        }

        ushort mode = (obj.Flags & FrontFlag) != 0 ? AlwaysInFront : AlwaysBehind;
        obj.DepthMode = (ushort)((obj.DepthMode & KeptBits) | mode);
    }

    /// <summary>Records how the object is drawn this frame.</summary>
    public static void UpdateFlags(PlacedObject obj, ObjectPicture picture, SceneryCover cover, int cameraX, int cameraY)
    {
        obj.OnScreen = OnScreen.Contains(obj, picture, cameraX, cameraY);
        ushort drawn = obj.OnScreen ? DrawnFlags(obj, picture, cover) : SceneryBehindFlag;
        obj.Flags = (ushort)((obj.Flags & ~(FrontFlag | SceneryBehindFlag)) | drawn);
    }

    private static ushort DrawnFlags(PlacedObject obj, ObjectPicture picture, SceneryCover cover)
    {
        if (obj.DepthMode != 0)
        {
            return IsAlwaysInFront(obj) ? FrontFlag : (ushort)0;
        }

        (int left, int top) = picture.Origin(obj);
        int width = picture.Columns * ObjectPicture.PartPixels;
        int height = picture.Rows * ObjectPicture.PartPixels;
        int depth = Of(obj);
        bool sceneryBehind = false;
        bool inFrontOfCell = false;
        bool behindCell = false;
        for (int row = top >> 3; row <= (top + height - 1) >> 3; row++)
        {
            for (int column = left >> 3; column <= (left + width - 1) >> 3; column++)
            {
                ReadOnlySpan<CoverTile> tiles = cover.TilesAt(column, row);
                if (tiles.IsEmpty)
                {
                    continue;
                }

                // The deepest tile comes first and the nearest one last.
                sceneryBehind |= tiles[0].Depth >= depth;
                inFrontOfCell |= tiles[^1].Depth >= depth;
                behindCell |= tiles[0].Depth < depth;
            }
        }

        return (ushort)((sceneryBehind ? SceneryBehindFlag : 0)
            | (inFrontOfCell && !behindCell ? FrontFlag : 0));
    }
}
