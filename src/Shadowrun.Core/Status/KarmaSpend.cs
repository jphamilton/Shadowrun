using Shadowrun.Core.Runners;
using Shadowrun.Core.Spells;
using Shadowrun.Core.Ui;

namespace Shadowrun.Core.Status;

public enum KarmaPage
{
    Category,
    Attribute,
    Skills,
    Magic
}

public enum KarmaTarget
{
    Body,
    Magic,
    Strength,
    Charisma,
    Firearm,
    Computer,
    Leadership,
    Negotiation,
    Powerball,
    Invisibility,
    SummonSpirit,
    Freeze,
    Heal,
    Armor
}

public readonly record struct KarmaRaiseRow(string Label, byte Value, KarmaTarget Target);

public sealed class KarmaUi
{
    public KarmaPage Page { get; set; }
    public int ShownKarma { get; set; }
    public required string BalanceLabel { get; init; }
    public required IReadOnlyList<string> CategoryChoices { get; init; }
    public int CategorySelection { get; set; }
    public string? ListTitle { get; set; }
    public IReadOnlyList<string> ListChoices { get; set; } = [];
    public IReadOnlyList<KarmaRaiseRow> ListRows { get; set; } = [];
    public int ListSelection { get; set; }
    public string? Notice { get; set; }
}

public static class KarmaSpend
{
    public const int CostPerValue = 8;

    public static ushort Cost(byte current) => (ushort)(current * CostPerValue);

    public static int Shown(ushort karma) => karma >> 3;

    public static IReadOnlyList<string> CategoryChoices(IReadOnlyList<string> lines) =>
    [
        StatusText.Line(lines, StatusText.Exit, "Exit"),
        StatusText.Line(lines, 990, "Attribute"),
        StatusText.Line(lines, StatusText.Skills, "Skills"),
        StatusText.Line(lines, StatusText.Magic, "Magic")
    ];

    public static IReadOnlyList<KarmaRaiseRow> BuildList(KarmaPage page, Jake jake, IReadOnlyList<string> lines) =>
        page switch
        {
            KarmaPage.Attribute => Attributes(jake, lines),
            KarmaPage.Skills => Skills(jake, lines),
            KarmaPage.Magic => Spells(jake, lines),
            _ => []
        };

    public static string ListTitle(KarmaPage page, IReadOnlyList<string> lines) => page switch
    {
        KarmaPage.Attribute => StatusText.Line(lines, 990, "Attribute"),
        KarmaPage.Skills => StatusText.Line(lines, StatusText.Skills, "Skills"),
        KarmaPage.Magic => StatusText.Line(lines, StatusText.Magic, "Magic"),
        _ => string.Empty
    };

    public static IReadOnlyList<string> ListChoices(IReadOnlyList<KarmaRaiseRow> rows, IReadOnlyList<string> lines)
    {
        var choices = new List<string> { StatusText.Line(lines, StatusText.Exit, "Exit") };
        foreach (KarmaRaiseRow row in rows)
        {
            choices.Add(TextLayout.Join(row.Label, " ", row.Value.ToString()));
        }

        return choices;
    }

    public static byte Value(Jake jake, KarmaTarget target) => target switch
    {
        KarmaTarget.Body => jake.Body,
        KarmaTarget.Magic => jake.Magic,
        KarmaTarget.Strength => jake.Strength,
        KarmaTarget.Charisma => jake.Charisma,
        KarmaTarget.Firearm => jake.Firearms,
        KarmaTarget.Computer => jake.Computer,
        KarmaTarget.Leadership => jake.Leadership,
        KarmaTarget.Negotiation => jake.Negotiation,
        KarmaTarget.Powerball => jake.PowerballLevel,
        KarmaTarget.Invisibility => jake.InvisibilityLevel,
        KarmaTarget.SummonSpirit => jake.SummonSpiritLevel,
        KarmaTarget.Freeze => jake.FreezeLevel,
        KarmaTarget.Heal => jake.HealLevel,
        KarmaTarget.Armor => jake.ArmorLevel,
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Unknown karma target.")
    };

    public static byte Cap(KarmaTarget target) => target switch
    {
        KarmaTarget.Body => Jake.BodyCap,
        KarmaTarget.Magic => Jake.MagicCap,
        KarmaTarget.Strength => Jake.StrengthCap,
        KarmaTarget.Charisma => Jake.CharismaCap,
        KarmaTarget.Firearm => Jake.FirearmCap,
        KarmaTarget.Computer or KarmaTarget.Leadership or KarmaTarget.Negotiation => Jake.SkillCap,
        _ => Jake.SpellLevelCap
    };

    public static void Raise(Jake jake, KarmaTarget target)
    {
        byte next = (byte)(Value(jake, target) + 1);
        switch (target)
        {
            case KarmaTarget.Body:
                jake.Body = next;
                jake.MaxHealth = (byte)(jake.MaxHealth + Jake.HealthPerBody);
                break;
            case KarmaTarget.Magic:
                jake.Magic = next;
                break;
            case KarmaTarget.Strength:
                jake.Strength = next;
                break;
            case KarmaTarget.Charisma:
                jake.Charisma = next;
                break;
            case KarmaTarget.Firearm:
                jake.Firearms = next;
                break;
            case KarmaTarget.Computer:
                jake.Computer = next;
                break;
            case KarmaTarget.Leadership:
                jake.Leadership = next;
                break;
            case KarmaTarget.Negotiation:
                jake.Negotiation = next;
                break;
            case KarmaTarget.Powerball:
                jake.SetSpellLevel(SpellId.Powerball, next);
                break;
            case KarmaTarget.Invisibility:
                jake.SetSpellLevel(SpellId.Invisibility, next);
                break;
            case KarmaTarget.SummonSpirit:
                jake.SetSpellLevel(SpellId.SummonSpirit, next);
                break;
            case KarmaTarget.Freeze:
                jake.SetSpellLevel(SpellId.Freeze, next);
                break;
            case KarmaTarget.Heal:
                jake.SetSpellLevel(SpellId.Heal, next);
                break;
            case KarmaTarget.Armor:
                jake.SetSpellLevel(SpellId.Armor, next);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(target), target, "Unknown karma target.");
        }
    }

    private static List<KarmaRaiseRow> Attributes(Jake jake, IReadOnlyList<string> lines)
    {
        var rows = new List<KarmaRaiseRow>();
        Add(rows, jake.Body, Jake.BodyCap, StatusText.Line(lines, StatusText.Body, "Body"), KarmaTarget.Body);
        Add(rows, jake.Magic, Jake.MagicCap, StatusText.Line(lines, StatusText.Magic, "Magic"), KarmaTarget.Magic);
        Add(rows, jake.Strength, Jake.StrengthCap, StatusText.Line(lines, StatusText.Strength, "Strength"), KarmaTarget.Strength);
        Add(rows, jake.Charisma, Jake.CharismaCap, StatusText.Line(lines, StatusText.Charisma, "Charisma"), KarmaTarget.Charisma);
        return rows;
    }

    private static List<KarmaRaiseRow> Skills(Jake jake, IReadOnlyList<string> lines)
    {
        var rows = new List<KarmaRaiseRow>();
        Add(rows, jake.Firearms, Jake.FirearmCap, StatusText.Line(lines, 984, "Firearm"), KarmaTarget.Firearm);
        Add(rows, jake.Computer, Jake.SkillCap, StatusText.Line(lines, StatusText.Computer, "Computer"), KarmaTarget.Computer);
        Add(rows, jake.Leadership, Jake.SkillCap, StatusText.Line(lines, StatusText.Leadership, "Leadership"), KarmaTarget.Leadership);
        Add(rows, jake.Negotiation, Jake.SkillCap, StatusText.Line(lines, StatusText.Negotiation, "Negotiation"), KarmaTarget.Negotiation);
        return rows;
    }

    private static List<KarmaRaiseRow> Spells(Jake jake, IReadOnlyList<string> lines)
    {
        var rows = new List<KarmaRaiseRow>();
        AddSpell(rows, jake, SpellId.Powerball, StatusText.Line(lines, 985, "Powerball"), KarmaTarget.Powerball);
        AddSpell(rows, jake, SpellId.Invisibility, StatusText.Line(lines, 986, "Invisibility"), KarmaTarget.Invisibility);
        AddSpell(rows, jake, SpellId.SummonSpirit, StatusText.Line(lines, 976, "Summon spirit"), KarmaTarget.SummonSpirit);
        AddSpell(rows, jake, SpellId.Freeze, StatusText.Line(lines, 987, "Freeze"), KarmaTarget.Freeze);
        AddSpell(rows, jake, SpellId.Heal, StatusText.Line(lines, 21, "Heal"), KarmaTarget.Heal);
        AddSpell(rows, jake, SpellId.Armor, StatusText.Line(lines, StatusText.Armor, "Armor"), KarmaTarget.Armor);
        return rows;
    }

    private static void AddSpell(List<KarmaRaiseRow> rows, Jake jake, SpellId spell, string name, KarmaTarget target) =>
        Add(rows, jake.SpellLevel(spell), Jake.SpellLevelCap, name, target);

    private static void Add(List<KarmaRaiseRow> rows, byte value, byte cap, string name, KarmaTarget target)
    {
        if (value != 0 && value < cap)
        {
            rows.Add(new KarmaRaiseRow(name, value, target));
        }
    }
}
