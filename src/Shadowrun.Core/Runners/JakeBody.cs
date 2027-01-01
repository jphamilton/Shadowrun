using Shadowrun.Core.World;

namespace Shadowrun.Core.Runners;

public static class JakeBody
{
    public const int Kind = 11;
    public const int IdleAction = 0;
    public const int WalkAction = 2;
    public const int SpellAimAction = 3;
    public const int LightAimAction = 4;
    public const int CastAction = 6;
    public const int HeavyAimAction = 7;
    public const int HeavyWeaponDamage = 7;
    public const int LowX = -2;
    public const int HighX = 4;
    public const int LowY = -2;
    public const int HighY = 4;
    public const int Height = 24;

    private const ushort KindFlags = 0xA368;

    /// <summary>Jake by himself, for a room that has no placed objects.</summary>
    public static PlacedObject CreateAlone() =>
        new(
            ObjectPlacement.JakeSlot,
            ObjectPlacement.JakeActor,
            Kind,
            name: null,
            fineX: 0,
            fineY: 0,
            fineZ: 0,
            new HitBox(LowX, HighX, LowY, HighY, Height),
            flags: KindFlags);

    public static WalkerBody At(int x, int y, int z) =>
        new(x, y, z, LowX, HighX, LowY, HighY, Height);
}
