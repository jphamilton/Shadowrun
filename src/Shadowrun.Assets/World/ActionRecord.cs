namespace Shadowrun.Assets.World;

public sealed record ActionDirection(IReadOnlyList<ushort> Frames);

public sealed record ActionRecord(
    byte Speed,
    byte FrameCount,
    bool Loop,
    byte Palette,
    sbyte BoxX0,
    sbyte BoxX1,
    sbyte BoxY0,
    sbyte BoxY1,
    byte Height,
    IReadOnlyList<ActionDirection?> Directions);

public sealed record KindActions(int Kind, IReadOnlyList<ActionRecord> Actions);
