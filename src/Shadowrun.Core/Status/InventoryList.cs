using Shadowrun.Core.Ui;
using Shadowrun.Core.World;

namespace Shadowrun.Core.Status;

public enum InventoryClass : byte
{
    Items = 0,
    Weapon = 1,
    Armor = 2
}

public sealed record InventoryChoice(int Actor, string Label);

public static class InventoryList
{
    public const ushort JakeObjectNumber = 0x08B2;
    public const int ActorOffsetStride = 7;
    public const int LastActorOffset = 0x208A;

    public static IReadOnlyList<InventoryChoice> Build(
        InventoryClass itemClass,
        IReadOnlyList<ActorDefinition> actors,
        IReadOnlyList<KindDefinition> kinds,
        ReadOnlySpan<byte> pool,
        ushort progress,
        ushort holder,
        IReadOnlyList<string> lines)
    {
        var choices = new List<InventoryChoice>
        {
            new(-1, StatusText.Line(lines, StatusText.Exit, "Exit"))
        };

        for (int offset = LastActorOffset; offset >= 0; offset -= ActorOffsetStride)
        {
            int index = offset / ActorOffsetStride;
            if ((uint)index >= (uint)actors.Count)
            {
                continue;
            }

            ActorDefinition actor = actors[index];
            if (((actor.Flags & progress) & 0x7F) == 0 || actor.Record is not int record)
            {
                continue;
            }

            if ((uint)actor.Kind >= (uint)kinds.Count)
            {
                continue;
            }

            KindDefinition kind = kinds[actor.Kind];
            if ((kind.Flags & 3) != (ushort)itemClass || ObjectPool.GetHolder(pool, record) != holder)
            {
                continue;
            }

            string name = kind.Name ?? string.Empty;
            byte count = ObjectPool.GetCount(pool, record);
            string label = count > 1 ? TextLayout.Join(name, " ", count.ToString()) : name;
            choices.Add(new InventoryChoice(actor.Index, label));
        }

        return choices;
    }

    public static string ObjectName(
        ushort? objectOffset,
        IReadOnlyList<ActorDefinition> actors,
        IReadOnlyList<KindDefinition> kinds,
        IReadOnlyList<string> lines)
    {
        if (objectOffset is not ushort offset)
        {
            return StatusText.Line(lines, StatusText.None, "none");
        }

        int index = offset / ActorOffsetStride;
        if ((uint)index >= (uint)actors.Count)
        {
            return StatusText.Line(lines, StatusText.None, "none");
        }

        ActorDefinition actor = actors[index];
        if ((uint)actor.Kind >= (uint)kinds.Count)
        {
            return StatusText.Line(lines, StatusText.None, "none");
        }

        return kinds[actor.Kind].Name ?? StatusText.Line(lines, StatusText.None, "none");
    }
}
