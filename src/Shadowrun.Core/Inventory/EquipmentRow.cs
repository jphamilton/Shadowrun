namespace Shadowrun.Core.Inventory;

public readonly record struct EquipmentRow(
    ushort? ArmorObject,
    byte ArmorRating,
    ushort? WeaponObject,
    byte WeaponKind,
    byte WeaponDamage,
    sbyte WeaponRange)
{
    public const ushort NoObject = 0xFFFF;

    public static EquipmentRow FromSaved(
        ushort armorObject,
        byte armorRating,
        ushort weaponObject,
        byte weaponKind,
        byte weaponDamage,
        sbyte weaponRange) =>
        new(
            armorObject == NoObject ? null : armorObject,
            armorRating,
            weaponObject == NoObject ? null : weaponObject,
            weaponKind,
            weaponDamage,
            weaponRange);
}
