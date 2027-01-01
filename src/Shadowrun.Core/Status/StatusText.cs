namespace Shadowrun.Core.Status;

public static class StatusText
{
    /// <summary>The glyph of the nuyen sign.</summary>
    public const char NuyenSign = '\r';

    public const int Exit = 903;
    public const int Body = 906;
    public const int Magic = 907;
    public const int Strength = 908;
    public const int Charisma = 909;
    public const int Items = 910;
    public const int Weapon = 911;
    public const int Armor = 912;
    public const int Skills = 913;
    public const int Cyber = 914;
    public const int Slash = 925;
    public const int Money = 926;
    public const int Karma = 927;
    public const int WeaponArmed = 929;
    public const int None = 930;
    public const int Firearms = 16;
    public const int UnarmedCombat = 931;
    public const int ArmedCombat = 932;
    public const int Computer = 833;
    public const int Leadership = 933;
    public const int Negotiation = 34;
    public const int SpellArmed = 989;
    public const int Datajack = 10;
    public const int DermalArmor = 991;
    public const int HeadComputer = 992;
    public const int Skillsoft = 993;
    public const int WiredReflexes = 994;
    public const int PowerballLevel1 = 936;
    public const int PartyHeading = 998;

    public static string Line(IReadOnlyList<string> lines, int index, string fallback) =>
        (uint)index < (uint)lines.Count ? StripMarks(lines[index]) : fallback;

    /// <summary>A line with its spacing characters kept: they set the gaps inside it.</summary>
    public static string PaddedLine(IReadOnlyList<string> lines, int index, string fallback) =>
        (uint)index < (uint)lines.Count ? lines[index] : fallback;

    /// <summary>An amount with commas and the nuyen sign.</summary>
    public static string Nuyen(uint amount) =>
        amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + NuyenSign;

    public static string StripMarks(string text)
    {
        var chars = text.Select(ch => ch >= ' ' ? ch : ' ').ToArray();
        return string.Join(' ', new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    public static string SpellLevelName(IReadOnlyList<string> lines, Spells.SpellId spell, byte level)
    {
        int index = PowerballLevel1 + ((int)spell * 6) + (level - 1);
        return Line(lines, index, $"{spell} lv{level}");
    }
}
