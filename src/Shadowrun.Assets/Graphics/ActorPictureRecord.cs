using Shadowrun.Core.World;

namespace Shadowrun.Assets.Graphics;

public sealed record ActorPictureRecord(
    ushort Id,
    byte Width,
    byte Height,
    int Rows,
    int Columns,
    sbyte? Shadow,
    IReadOnlyList<byte> Cells,
    IReadOnlyList<int> Parts)
{
    public ObjectPicture Layout => new(Width, Height, Columns, Rows, Cells[0] & PictureRom.ShadowMask, Shadow ?? 0);
}
