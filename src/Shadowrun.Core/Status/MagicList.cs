using Shadowrun.Core.Runners;
using Shadowrun.Core.Spells;

namespace Shadowrun.Core.Status;

public sealed record MagicChoice(SpellId? Spell, string Label);

public static class MagicList
{
    public static IReadOnlyList<MagicChoice> Build(RunnerRecord runner, IReadOnlyList<string> lines)
    {
        var choices = new List<MagicChoice>
        {
            new(null, StatusText.Line(lines, StatusText.Exit, "Exit"))
        };

        foreach (SpellId spell in SpellCatalog.MemberOrder)
        {
            byte level = runner.SpellLevel(spell);
            if (level == 0)
            {
                continue;
            }

            choices.Add(new MagicChoice(spell, StatusText.SpellLevelName(lines, spell, level)));
        }

        return choices;
    }
}
