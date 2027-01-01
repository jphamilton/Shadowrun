using Shadowrun.Core.Spells;

namespace Shadowrun.Core.Runners;

/// <summary>Attributes, skills, and spell levels of one runner.</summary>
public sealed record RunnerRecord(
    byte Body,
    byte Magic,
    byte Strength,
    byte Charisma,
    byte MaxHealth,
    byte Firearms,
    byte UnarmedCombat,
    byte ArmedCombat,
    byte Computer,
    byte Leadership,
    byte Negotiation,
    IReadOnlyList<byte> SpellLevels)
{
    private const int FirstSpell = 12;

    public byte SpellLevel(SpellId spell) => SpellLevels[(int)spell];

    public static RunnerRecord FromJake(Jake jake) => new(
        jake.Body,
        jake.Magic,
        jake.Strength,
        jake.Charisma,
        jake.MaxHealth,
        jake.Firearms,
        jake.UnarmedCombat,
        jake.ArmedCombat,
        jake.Computer,
        jake.Leadership,
        jake.Negotiation,
        Enum.GetValues<SpellId>().Select(jake.SpellLevel).ToArray());

    /// <summary>Reads the stored order. Nothing reads the byte after Strength.</summary>
    public static RunnerRecord FromBytes(byte[] stored) => new(
        stored[0],
        stored[1],
        stored[2],
        stored[4],
        stored[5],
        stored[6],
        stored[7],
        stored[8],
        stored[9],
        stored[10],
        stored[11],
        stored[FirstSpell..]);
}
