namespace Shadowrun.Assets.World;

public sealed record ActorRecord(
    int Index,
    byte Flags,
    int? Record,
    int Kind,
    int Script);
