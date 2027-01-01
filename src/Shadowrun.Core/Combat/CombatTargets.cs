using Shadowrun.Core.World;

namespace Shadowrun.Core.Combat;

public static class CombatTargets
{
    public const ushort NoTarget = 0xFFFF;

    public static ushort ChoosePartyTarget(
        PlacedObject enemy,
        IReadOnlyList<PlacedObject> partyMembers,
        CollisionWorld collision,
        ushort encounterLock,
        GameRandom random)
    {
        if (!enemy.OnScreen || partyMembers.Count == 0)
        {
            return NoTarget;
        }

        PlacedObject member = partyMembers[encounterLock == 0 ? random.Below(partyMembers.Count) : 0];

        if (member.Removed || member.NoTarget)
        {
            return NoTarget;
        }

        return LineOfSight.Trace(collision, enemy.Body, member.Body).Blocked
            ? NoTarget
            : (ushort)member.Slot;
    }

    /// <summary>A hired runner picks any fighter at random and gives up when it cannot be attacked.</summary>
    public static ushort ChooseFighter(
        PlacedObject caller,
        IReadOnlyList<PlacedObject> fighters,
        CollisionWorld collision,
        GameRandom random)
    {
        if (!caller.OnScreen || fighters.Count == 0)
        {
            return NoTarget;
        }

        PlacedObject target = fighters[random.Below(fighters.Count)];
        if (target.Removed || target.NoTarget || !target.OnScreen)
        {
            return NoTarget;
        }

        return LineOfSight.Trace(collision, caller.Body, target.Body).Blocked
            ? NoTarget
            : (ushort)target.Slot;
    }

    public static bool CanAttack(
        PlacedObject attacker,
        PlacedObject target,
        CollisionWorld collision,
        FightList fight)
    {
        if (!attacker.OnScreen || target.Removed || target.NoTarget || !target.OnScreen)
        {
            return false;
        }

        return fight.Contains(target.Slot)
            && !LineOfSight.Trace(collision, attacker.Body, target.Body).Blocked;
    }

    public static ushort ChooseNearestPartyMember(
        PlacedObject caller,
        IReadOnlyList<PlacedObject> partyMembers,
        CollisionWorld collision,
        ushort encounterLock)
    {
        if (!caller.OnScreen)
        {
            return NoTarget;
        }

        int start = encounterLock != 0 ? 0 : partyMembers.Count - 1;
        ushort bestSlot = NoTarget;
        int bestDistance = 0xFFFF;
        for (int index = start; index >= 0; index--)
        {
            PlacedObject member = partyMembers[index];
            if (member.Removed || member.NoTarget)
            {
                continue;
            }

            int distance = Math.Abs(member.FineX - caller.FineX)
                + Math.Abs(member.FineY - caller.FineY)
                + Math.Abs(member.FineZ - caller.FineZ);
            if (distance >= bestDistance)
            {
                continue;
            }

            if (LineOfSight.Trace(collision, caller.Body, member.Body).Blocked)
            {
                continue;
            }

            bestDistance = distance;
            bestSlot = (ushort)member.Slot;
        }

        return bestSlot;
    }
}
