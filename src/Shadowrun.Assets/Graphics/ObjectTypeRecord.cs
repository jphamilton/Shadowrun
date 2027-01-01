namespace Shadowrun.Assets.Graphics;

public sealed record ObjectTypeRecord(
    int Index,
    short Hotspot,
    short HotspotFlipped,
    short DepthBias,
    IReadOnlyList<ObjectPart> Parts,
    IReadOnlyList<ObjectBox> Boxes);

public sealed record ObjectPart(int Graphic, bool FlipHorizontal, byte Column, byte Row, byte Depth);

public sealed record ObjectBox(int X, int XSize, int Y, int YSize, int Z, int ZSize);
