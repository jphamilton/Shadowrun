using Shadowrun.Core.World;

namespace Shadowrun.Core.Combat;

public static class ShotEffects
{
    public const int MissKind = 0xE6;
    public const int ImpactKind = 0xE7;
    public const int HitSparkKind = 0xA1;
    public const int MissScript = 128;
    public const int HitSparkScript = 271;
    public const int MissHeightRaise = 10;
    public const int MissSpotCount = 8;
    public const int HitSparkRaise = 4;
    public const int MaxLiveEffects = 12;
    public const ushort EffectCountAddress = 0x1FEC;

    private static readonly sbyte[] MissFacing = [4, 4, 4, 4, 6, 6, 6, 6];
    private static readonly sbyte[] MissDeltaX = [4, 5, 6, 7, -5, -6, -7, -8];
    private static readonly sbyte[] MissDeltaY = [-5, -6, -7, -8, 4, 5, 6, 7];
    private static readonly sbyte[] ImpactFacing = [4, 5, 6, 7, 0, 1, 2, 3];
    private static readonly sbyte[] ImpactOffset = [-1, -1, -1, -1, 1, 1, 1, 1];

    public static (int X, int Y, int Z, ushort Armour) MissPlacement(
        PlacedObject target,
        int heightDraw,
        int spot)
    {
        int index = spot & 7;
        int coarseX = (target.FineX >> 2) + MissDeltaX[index];
        int coarseY = (target.FineY >> 2) + MissDeltaY[index];
        int coarseZ = (heightDraw + target.FineZ) >> 2;
        return (coarseX, coarseY, coarseZ, (ushort)MissFacing[index]);
    }

    public static int MissHeightRange(PlacedObject target) =>
        (target.Box.Height + MissHeightRaise) << 2;

    public static (int X, int Y, int Z, ushort Armour) HitSparkPlacement(
        PlacedObject target,
        int draw,
        byte dealt) =>
        (
            target.FineX >> 2,
            target.FineY >> 2,
            (target.FineZ >> 2) + target.Box.Height + HitSparkRaise,
            (ushort)(((draw & 0xFF00) | dealt) - 1));

    public static (int X, int Y, int Z, ushort Armour) ImpactPlacement(
        PlacedObject target,
        int shooterFacing)
    {
        int facing = shooterFacing & 7;
        int offset = ImpactOffset[facing];
        int half = (target.FineZ + target.Box.Height) >> 1;
        int height = (half + target.Box.Height) >> 1;
        return (
            (target.FineX >> 2) + offset,
            (target.FineY >> 2) + offset,
            height,
            (ushort)ImpactFacing[facing]);
    }

    public static PlacedObject Create(
        int slot,
        int kind,
        int script,
        int coarseX,
        int coarseY,
        int coarseZ,
        ushort armour) =>
        new(
            slot,
            actor: -1,
            kind,
            name: null,
            coarseX << 2,
            coarseY << 2,
            coarseZ << 2,
            new HitBox(0, 0, 0, 0, 0),
            record: null,
            script)
        {
            Armour = armour,
            Action = 0
        };
}
