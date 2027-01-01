using Shadowrun.Core.Inventory;
using Shadowrun.Core.Runners;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;

namespace Shadowrun.Core.Status;

public enum StatusPage
{
    Menu,
    Magic,
    Inventory,
    Skills,
    Cyber
}

public sealed class StatusUi
{
    public StatusPage Page { get; set; }
    public bool ItemsOnly { get; init; }
    public int Selection { get; set; }
    public IReadOnlyList<SheetRow> Sheet { get; set; } = [];
    public IReadOnlyList<string> Menu { get; set; } = [];
    public IReadOnlyList<string> Rows { get; set; } = [];

    /// <summary>The value beside each row of the Skills page.</summary>
    public IReadOnlyList<byte> SkillValues { get; set; } = [];
    public InventoryClass InventoryClass { get; set; }

    /// <summary>The chosen item's script is at work. Its list stays open without a cursor.</summary>
    public bool ItemRunning { get; set; }

    /// <summary>The window of the open list or page. The status menu stays open behind it.</summary>
    public WindowCells PageWindow => Page switch
    {
        StatusPage.Inventory => WindowLayout.InventoryList,
        StatusPage.Magic => WindowLayout.MagicList(Rows.Count),
        StatusPage.Skills => WindowLayout.SkillPage(Rows.Count),
        StatusPage.Cyber => WindowLayout.CyberPage(Rows.Count),
        _ => MenuWindow
    };

    public WindowCells SheetWindow { get; init; } = WindowLayout.StatusSheet;
    public WindowCells MenuWindow { get; init; } = WindowLayout.StatusMenu;
    public int PortraitDialog { get; init; }

    /// <summary>The menu and its lists open once the portrait is there.</summary>
    public required PortraitWipe Portrait { get; init; }

    /// <summary>Whose sheet this is, by runner catalog index. Jake is 0.</summary>
    public int Runner { get; init; }
    public required StatusFigures Figures { get; set; }
}

public sealed record StatusFigures(RunnerRecord Record, byte Health, byte MagicPoints, byte MagicPointMaximum);

/// <summary>One line of the sheet: its row, its label, and its value with the column it starts in.</summary>
public readonly record struct SheetRow(int Row, string Label, int ValueColumn, string Value);

public readonly record struct SkillRow(string Name, byte Value);

public static class StatusScreen
{
    public const int JakeSheetRows = 11;

    public static IReadOnlyList<SheetRow> BuildSheet(
        GameState state,
        int runner,
        StatusFigures figures,
        IReadOnlyList<ActorDefinition> actors,
        IReadOnlyList<KindDefinition> kinds,
        IReadOnlyList<string> lines)
    {
        RunnerRecord record = figures.Record;
        EquipmentRow row = state.Inventory.Rows[runner];
        byte armour = runner == 0
            ? Combat.CombatMath.JakeArmorRating(row.ArmorRating, state.Jake.DermalArmor)
            : row.ArmorRating;
        string spell = state.SelectedSpell is ushort id
            ? StatusText.Line(lines, SpellNameIndex((Spells.SpellId)id), ((Spells.SpellId)id).ToString())
            : StatusText.Line(lines, StatusText.None, "none");
        string slash = StatusText.Line(lines, StatusText.Slash, "/");

        var sheet = new List<SheetRow>
        {
            Row(WindowLayout.StatusBodyRow, StatusText.Line(lines, StatusText.Body, "Body"), record.Body.ToString()),
            Row(WindowLayout.StatusMagicRow, StatusText.Line(lines, StatusText.Magic, "Magic"), record.Magic.ToString()),
            Row(WindowLayout.StatusStrengthRow, StatusText.Line(lines, StatusText.Strength, "Strength"), record.Strength.ToString()),
            Row(WindowLayout.StatusCharismaRow, StatusText.Line(lines, StatusText.Charisma, "Charisma"), record.Charisma.ToString()),
            Count(WindowLayout.StatusHealthRow, figures.Health, record.MaxHealth),
            Count(WindowLayout.StatusMagicPointsRow, figures.MagicPoints, figures.MagicPointMaximum)
        };
        if (runner == 0)
        {
            sheet.Add(Row(WindowLayout.StatusKarmaRow, StatusText.Line(lines, StatusText.Karma, "Karma"), (state.Inventory.Karma >> 3).ToString()));
            sheet.Add(Row(WindowLayout.StatusMoneyRow, StatusText.Line(lines, StatusText.Money, "Money"), StatusText.Nuyen(state.Inventory.Nuyen)));
            sheet.Add(Row(WindowLayout.StatusSpellRow, StatusText.PaddedLine(lines, StatusText.SpellArmed, "Spell (X)"), spell));
        }

        sheet.Add(Row(
            WindowLayout.StatusWeaponRow,
            StatusText.Line(lines, StatusText.WeaponArmed, "Weapon (A)"),
            InventoryList.ObjectName(row.WeaponObject, actors, kinds, lines)));
        sheet.Add(Row(
            WindowLayout.StatusArmorRow,
            StatusText.Line(lines, StatusText.Armor, "Armor"),
            TextLayout.Join(armour.ToString(), InventoryList.ObjectName(row.ArmorObject, actors, kinds, lines))));
        return sheet;

        static SheetRow Row(int row, string label, string value) =>
            new(row, label, WindowLayout.StatusValueColumn, value);

        SheetRow Count(int row, byte current, byte maximum) =>
            new(row, string.Empty, WindowLayout.StatusCountColumn, TextLayout.Join(current.ToString(), slash, maximum.ToString()));
    }

    public static IReadOnlyList<string> BuildMenu(IReadOnlyList<string> lines) =>
    [
        StatusText.Line(lines, StatusText.Exit, "Exit"),
        StatusText.Line(lines, StatusText.Items, "Items"),
        StatusText.Line(lines, StatusText.Magic, "Magic"),
        StatusText.Line(lines, StatusText.Weapon, "Weapon"),
        StatusText.Line(lines, StatusText.Armor, "Armor"),
        StatusText.Line(lines, StatusText.Skills, "Skills"),
        StatusText.Line(lines, StatusText.Cyber, "Cyber")
    ];

    public static IReadOnlyList<SkillRow> BuildSkills(RunnerRecord runner, IReadOnlyList<string> lines)
    {
        var rows = new List<SkillRow>();
        AddSkill(rows, runner.Firearms, StatusText.Line(lines, StatusText.Firearms, "Firearms"));
        AddSkill(rows, runner.UnarmedCombat, StatusText.Line(lines, StatusText.UnarmedCombat, "Unarmed combat"));
        AddSkill(rows, runner.ArmedCombat, StatusText.Line(lines, StatusText.ArmedCombat, "Armed combat"));
        AddSkill(rows, runner.Computer, StatusText.Line(lines, StatusText.Computer, "Computer"));
        AddSkill(rows, runner.Leadership, StatusText.Line(lines, StatusText.Leadership, "Leadership"));
        AddSkill(rows, runner.Negotiation, StatusText.Line(lines, StatusText.Negotiation, "Negotiation"));
        return rows;
    }

    /// <summary>Only Jake has a head computer. A hired runner's page is empty without a datajack.</summary>
    public static IReadOnlyList<string> BuildCyber(int runner, Jake jake, IReadOnlyList<string> lines)
    {
        var rows = new List<string>();
        if (runner != 0)
        {
            if (RunnerCatalog.HasDatajack[runner])
            {
                rows.Add(StatusText.Line(lines, StatusText.Datajack, "Datajack"));
            }

            return rows;
        }

        rows.Add(StatusText.Line(lines, StatusText.HeadComputer, "Head computer"));
        rows.Add(StatusText.Line(lines, StatusText.Datajack, "Datajack"));
        if (jake.DermalArmor)
        {
            rows.Add(StatusText.Line(lines, StatusText.DermalArmor, "Dermal armor"));
        }

        if (jake.HasSkillsoft)
        {
            rows.Add(StatusText.Line(lines, StatusText.Skillsoft, "Skillsoft"));
        }

        if (jake.WiredReflexes)
        {
            rows.Add(StatusText.Line(lines, StatusText.WiredReflexes, "Wired reflexes"));
        }

        return rows;
    }

    private static int SpellNameIndex(Spells.SpellId spell) => spell switch
    {
        Spells.SpellId.Powerball => 972,
        Spells.SpellId.Heal => 973,
        Spells.SpellId.Armor => 974,
        Spells.SpellId.Invisibility => 975,
        Spells.SpellId.SummonSpirit => 976,
        Spells.SpellId.Freeze => 977,
        _ => StatusText.None
    };

    private static void AddSkill(List<SkillRow> rows, byte value, string name)
    {
        if (value != 0)
        {
            rows.Add(new SkillRow(name, value));
        }
    }
}
