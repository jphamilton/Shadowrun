namespace Shadowrun.Core.Spells;

public static class SpellDrain
{
    public const byte BaseCost = 4;
    public const byte SummonSpiritBaseCost = 8;

    public static byte Cost(SpellId spell, byte level)
    {
        if (level == 0 || level > 6)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "Spell level must be 1 through 6.");
        }

        return spell == SpellId.SummonSpirit
            ? (byte)(SummonSpiritBaseCost + (level << 1))
            : (byte)(BaseCost + level);
    }
}
