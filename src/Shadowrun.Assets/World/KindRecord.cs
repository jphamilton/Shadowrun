namespace Shadowrun.Assets.World;

public sealed record KindRecord(
    int Index,
    string? Name,
    ushort Value,
    ushort Flags,
    sbyte BoxX0,
    sbyte BoxX1,
    sbyte BoxY0,
    sbyte BoxY1,
    byte BoxHeight);
