namespace Shadowrun.Core.World;

public enum ActionId : ushort
{
    Exit = 0,
    Talk = 0x0002,
    Pickup = 0x0010,
    Buy = 0x0020,
    Give = 0x0040,
    Examine = 0x0080,
    Use = 0x0100,
    Open = 0x0200,
    Close = 0x0400,
    CastSpell = 0x0600,
    Target = 0x2000,
    MoveTo = 0x4000
}

public sealed record ActionChoice(ActionId Action, string Label);

public static class ActionMenu
{
    public const ushort GloveMask = 0x67F2;
    public const ushort DistantMask = 0x6002;
    public const ushort DistantListMask = 0x6682;
    public const ushort HandleMask = 0x0610;
    public const int ReachXy = 0xA1;
    public const int ReachZ = 0x81;

    public static IReadOnlyList<ActionChoice> Build(ushort waitMask, IReadOnlyList<string> lines)
    {
        var choices = new List<ActionChoice> { new(ActionId.Exit, Line(lines, 903, "Exit")) };
        Add(choices, waitMask, ActionId.Examine, Line(lines, 918, "Examine"));
        Add(choices, waitMask, ActionId.Pickup, Line(lines, 915, "Pickup"));
        Add(choices, waitMask, ActionId.Talk, Line(lines, 904, "Talk"));
        Add(choices, waitMask, ActionId.Buy, Line(lines, 916, "Buy"));
        Add(choices, waitMask, ActionId.Give, Line(lines, 917, "Give"));
        Add(choices, waitMask, ActionId.Use, Line(lines, 919, "Use"));
        if ((waitMask & (ushort)ActionId.CastSpell) == (ushort)ActionId.CastSpell)
        {
            choices.Add(new ActionChoice(ActionId.CastSpell, Line(lines, 924, "Cast spell")));
        }
        else
        {
            Add(choices, waitMask, ActionId.Open, Line(lines, 920, "Open"));
            Add(choices, waitMask, ActionId.Close, Line(lines, 921, "Close"));
        }

        Add(choices, waitMask, ActionId.Target, Line(lines, 922, "Target"));
        Add(choices, waitMask, ActionId.MoveTo, Line(lines, 923, "Move to"));
        return choices;
    }

    /// <summary>What a quick button does with an object that accepts these actions. 0 is nothing.</summary>
    public static ushort Quick(GloveButton button, ushort waitMask)
    {
        if (button == GloveButton.Examine)
        {
            return (ushort)(waitMask & (ushort)ActionId.Examine);
        }

        ushort bits = (ushort)(waitMask & HandleMask);
        return bits == (ushort)ActionId.CastSpell ? (ushort)0 : bits;
    }

    /// <summary>The button that chooses this row in the action list: -1 for L, 1 for R, 0 for none.</summary>
    public static int Shortcut(ActionChoice choice) => choice.Action switch
    {
        ActionId.Examine => -1,
        ActionId.Pickup or ActionId.Open or ActionId.Close => 1,
        _ => 0
    };

    public static bool InReach(int jakeX, int jakeY, int jakeZ, int objectX, int objectY, int objectZ)
    {
        int dx = Math.Abs(jakeX - objectX);
        int dy = Math.Abs(jakeY - objectY);
        int dz = Math.Abs(jakeZ - objectZ);
        return dx + dy < ReachXy && dz < ReachZ;
    }

    private static void Add(List<ActionChoice> choices, ushort waitMask, ActionId action, string label)
    {
        if ((waitMask & (ushort)action) != 0)
        {
            choices.Add(new ActionChoice(action, StripMarks(label)));
        }
    }

    private static string Line(IReadOnlyList<string> lines, int index, string fallback) =>
        (uint)index < (uint)lines.Count ? StripMarks(lines[index]) : fallback;

    private static string StripMarks(string text)
    {
        var chars = text.Where(ch => ch >= ' ').ToArray();
        return new string(chars).Trim();
    }
}
