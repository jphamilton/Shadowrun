using Shadowrun.Core.Spells;

namespace Shadowrun.Core.Runners;

public sealed class Jake
{
    public const byte NewGameAttribute = 3;
    public const byte NewGameMaxHealth = 30;
    public const byte NewGameSkill = 1;
    public const byte BodyCap = 20;
    public const byte MagicCap = 20;
    public const byte StrengthCap = 6;
    public const byte CharismaCap = 6;
    public const byte FirearmCap = 16;
    public const byte SkillCap = 6;
    public const byte SpellLevelCap = 6;
    public const byte HealthPerBody = 10;
    public const byte MagicPointsPerMagic = 10;
    public const byte DermalArmorBonus = 2;

    public byte Body { get; set; }
    public byte Magic { get; set; }
    public byte Strength { get; set; }
    public byte Charisma { get; set; }
    public byte MaxHealth { get; set; }
    public byte Firearms { get; set; }
    public byte UnarmedCombat { get; set; }
    public byte ArmedCombat { get; set; }
    public byte Computer { get; set; }
    public byte Leadership { get; set; }
    public byte Negotiation { get; set; }
    public byte PowerballLevel { get; set; }
    public byte HealLevel { get; set; }
    public byte InvisibilityLevel { get; set; }
    public byte ArmorLevel { get; set; }
    public byte SummonSpiritLevel { get; set; }
    public byte FreezeLevel { get; set; }
    public bool AlternatePortrait { get; set; }
    public bool DermalArmor { get; set; }
    public bool WiredReflexes { get; set; }

    public bool HasSkillsoft => Leadership != 0;

    public byte MagicPointMaximum => (byte)(Magic * MagicPointsPerMagic);

    public void SetSpellLevel(SpellId spell, byte level)
    {
        switch (spell)
        {
            case SpellId.Powerball:
                PowerballLevel = level;
                break;
            case SpellId.Heal:
                HealLevel = level;
                break;
            case SpellId.Invisibility:
                InvisibilityLevel = level;
                break;
            case SpellId.Armor:
                ArmorLevel = level;
                break;
            case SpellId.SummonSpirit:
                SummonSpiritLevel = level;
                break;
            case SpellId.Freeze:
                FreezeLevel = level;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(spell), spell, "Unknown spell.");
        }
    }

    public byte SpellLevel(SpellId spell) => spell switch
    {
        SpellId.Powerball => PowerballLevel,
        SpellId.Heal => HealLevel,
        SpellId.Invisibility => InvisibilityLevel,
        SpellId.Armor => ArmorLevel,
        SpellId.SummonSpirit => SummonSpiritLevel,
        SpellId.Freeze => FreezeLevel,
        _ => throw new ArgumentOutOfRangeException(nameof(spell), spell, "Unknown spell.")
    };

    public byte[] ToRecordBytes() =>
    [
        Body,
        Magic,
        Strength,
        0,
        Charisma,
        MaxHealth,
        Firearms,
        UnarmedCombat,
        ArmedCombat,
        Computer,
        Leadership,
        Negotiation,
        PowerballLevel,
        HealLevel,
        InvisibilityLevel,
        ArmorLevel,
        SummonSpiritLevel,
        FreezeLevel
    ];

    public static Jake FromRecordBytes(ReadOnlySpan<byte> record)
    {
        if (record.Length < 18)
        {
            throw new ArgumentException("Jake record needs 18 bytes.", nameof(record));
        }

        return new Jake
        {
            Body = record[0],
            Magic = record[1],
            Strength = record[2],
            Charisma = record[4],
            MaxHealth = record[5],
            Firearms = record[6],
            UnarmedCombat = record[7],
            ArmedCombat = record[8],
            Computer = record[9],
            Leadership = record[10],
            Negotiation = record[11],
            PowerballLevel = record[12],
            HealLevel = record[13],
            InvisibilityLevel = record[14],
            ArmorLevel = record[15],
            SummonSpiritLevel = record[16],
            FreezeLevel = record[17]
        };
    }

    public static Jake CreateNewGame() => new()
    {
        Body = NewGameAttribute,
        Magic = 0,
        Strength = NewGameAttribute,
        Charisma = NewGameAttribute,
        MaxHealth = NewGameMaxHealth,
        Firearms = NewGameSkill,
        UnarmedCombat = 0,
        ArmedCombat = 0,
        Computer = NewGameSkill,
        Leadership = 0,
        Negotiation = 0
    };
}
