using Shadowrun.Core.Inventory;
using Shadowrun.Core.Runners;

namespace Shadowrun.Core.Combat;

public readonly record struct CombatSkills(byte Firearms, byte UnarmedCombat, byte ArmedCombat)
{
    public static CombatSkills FromJake(Jake jake) =>
        new(jake.Firearms, jake.UnarmedCombat, jake.ArmedCombat);

    public static CombatSkills FromRunner(int runner, Jake jake)
    {
        RunnerRecord record = RunnerCatalog.Record(runner, jake);
        return new(record.Firearms, record.UnarmedCombat, record.ArmedCombat);
    }
}

public readonly record struct ShotWeapon(byte Kind, byte Damage, sbyte Range)
{
    public static ShotWeapon FromEquipment(EquipmentRow row) =>
        new(row.WeaponKind, row.WeaponDamage, row.WeaponRange);
}

public readonly record struct ShotRequest(
    CombatSkills Skills,
    ShotWeapon Weapon,
    int ShooterX,
    int ShooterY,
    int ShooterZ,
    int TargetX,
    int TargetY,
    int TargetZ,
    bool SightBlocked,
    bool LowWall);

public readonly record struct ShotResult(bool Hit, byte Damage, bool OutOfReach);

public readonly record struct DamageResult(byte Dealt, byte RemainingHealth, int Draw = 0);

public static class CombatMath
{
    public const int HitRollSides = 8;
    public const int CloseRollOffset = 2;
    public const int UnarmedRollOffset = 3;
    public const int RangedReach = 64;
    public const int LowWallPenalty = 2;
    public const ushort DamageableFlag = 0x2000;
    public const ushort HittableFlag = 0x8000;
    public const int HarmlessWarningHits = 4;
    public const int HarmlessPenaltyHits = 8;
    public const ushort HarmlessKarmaPenalty = 8;

    public static byte ArmedBonus(byte armedCombat) =>
        (byte)((armedCombat >> 1) + (armedCombat & 1));

    public static byte CloseBonus(byte firearms, bool lowWall)
    {
        if (!lowWall)
        {
            return firearms;
        }

        return firearms > LowWallPenalty ? (byte)(firearms - LowWallPenalty) : (byte)0;
    }

    public static byte JakeArmorRating(byte armorRating, bool dermalArmor) =>
        dermalArmor ? (byte)(armorRating + Jake.DermalArmorBonus) : armorRating;

    public static bool IsCloseWeapon(byte kind) => kind < 4 || kind == 6;

    public static bool InReach(int shooterX, int shooterY, int shooterZ, int targetX, int targetY, int targetZ) =>
        Math.Abs(targetX - shooterX) < RangedReach
        && Math.Abs(targetY - shooterY) < RangedReach
        && Math.Abs(targetZ - shooterZ) < RangedReach;

    /// <summary>
    /// A roll already below zero before the range is applied loses one more point,
    /// so a weapon with a negative range hits on one extra draw.
    /// </summary>
    public static bool RollHits(int draw, int offset, int bonus, int rangePenalty)
    {
        int roll = draw + 1 - offset - bonus;
        if (roll < 0)
        {
            roll--;
        }

        return roll - rangePenalty < 0;
    }

    public static byte DamageAfterArmor(int draw, byte armor)
    {
        byte dealt = (byte)(draw + 1 - armor);
        return dealt == 0 || dealt >= 0x80 ? (byte)0 : dealt;
    }

    public static byte RemainingHealth(byte health, byte dealt) =>
        dealt >= health ? (byte)0 : (byte)(health - dealt);

    public static ShotResult ResolveShot(ShotRequest request, GameRandom random)
    {
        if (request.SightBlocked)
        {
            return new ShotResult(false, 0, false);
        }

        byte kind = request.Weapon.Kind;
        byte closeBonus = CloseBonus(request.Skills.Firearms, request.LowWall);
        if (!IsCloseWeapon(kind)
            && !InReach(
                request.ShooterX,
                request.ShooterY,
                request.ShooterZ,
                request.TargetX,
                request.TargetY,
                request.TargetZ))
        {
            return new ShotResult(false, 0, true);
        }

        int offset;
        int bonus;
        byte damage = request.Weapon.Damage;
        if (IsCloseWeapon(kind))
        {
            offset = CloseRollOffset;
            bonus = closeBonus;
        }
        else if (kind == 5)
        {
            offset = UnarmedRollOffset;
            bonus = request.Skills.UnarmedCombat;
        }
        else
        {
            offset = CloseRollOffset;
            bonus = ArmedBonus(request.Skills.ArmedCombat);
        }

        int draw = random.Below(HitRollSides);
        if (!RollHits(draw, offset, bonus, request.Weapon.Range))
        {
            return new ShotResult(false, 0, false);
        }

        if (kind == 5)
        {
            damage = (byte)(damage + (request.Skills.UnarmedCombat >> 1));
        }

        return new ShotResult(true, damage, false);
    }

    public static DamageResult ApplyHit(byte health, byte armor, byte incomingDamage, GameRandom random)
    {
        int draw = incomingDamage == 0 ? 0 : random.Below(incomingDamage);
        byte dealt = DamageAfterArmor(draw, armor);
        return new DamageResult(dealt, RemainingHealth(health, dealt), draw);
    }
}
