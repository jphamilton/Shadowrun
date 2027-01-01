namespace Shadowrun.Core.Spells;

public static class SpellCatalog
{
    public const int SummonSpiritScript = 492;
    public const int DrainNotice = 1;
    public const int DrainNoticeFrames = 60;
    public const int BlastRadius = 96;
    public const int PartyClassBits = 3;
    public const ushort InvisibleFlag = 0x1000;
    public const ushort HaltFlag = 0x0400;

    public static readonly SpellId[] MemberOrder =
    [
        SpellId.Powerball,
        SpellId.Heal,
        SpellId.Invisibility,
        SpellId.Armor,
        SpellId.SummonSpirit,
        SpellId.Freeze
    ];

    public static int JakeScript(SpellId spell) => spell switch
    {
        SpellId.Powerball => 713,
        SpellId.Heal => 499,
        SpellId.Invisibility => 98,
        SpellId.Armor => 482,
        SpellId.SummonSpirit => SummonSpiritScript,
        SpellId.Freeze => 34,
        _ => throw new ArgumentOutOfRangeException(nameof(spell), spell, "Unknown spell.")
    };

    /// <summary>A hired runner's script asks for the target itself, after paying for the spell.</summary>
    public static int HiredScript(SpellId spell) => spell switch
    {
        SpellId.Powerball => 728,
        SpellId.Heal => 524,
        SpellId.Invisibility => 119,
        SpellId.Armor => 508,
        SpellId.SummonSpirit => 517,
        SpellId.Freeze => 55,
        _ => throw new ArgumentOutOfRangeException(nameof(spell), spell, "Unknown spell.")
    };
}
