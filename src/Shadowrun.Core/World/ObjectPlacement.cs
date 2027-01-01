using Shadowrun.Core.Runners;

namespace Shadowrun.Core.World;

public readonly record struct HeaderActor(int X, int Y, int Flags, int Actor);

public static class ObjectPlacement
{
    public const int JakeSlot = 0;
    public const int JakeKind = 11;
    public const int JakeActor = 318;
    public const int JakeRecord = 300;
    public const int FineShift = 2;
    public const int SlotCount = 44;

    public static IReadOnlyList<PlacedObject> Place(
        IReadOnlyList<HeaderActor> headerActors,
        IReadOnlyList<ActorDefinition> actors,
        IReadOnlyList<KindDefinition> kinds,
        ReadOnlySpan<byte> pool,
        ushort progress,
        int jakeX,
        int jakeY,
        int jakeZ)
    {
        var placed = new List<PlacedObject>
        {
            Create(0, JakeActor, kinds[JakeKind], jakeX, jakeY, jakeZ, JakeRecord, script: 0xFFFF)
        };

        foreach (HeaderActor header in headerActors)
        {
            ActorDefinition actor = actors[header.Actor];
            if ((actor.Flags | progress) == 0 || !ObjectPool.IsUnheld(pool, actor.Record))
            {
                continue;
            }

            KindDefinition kind = kinds[actor.Kind];
            placed.Add(Create(placed.Count, actor.Index, kind, header.X, header.Y, header.Flags, actor.Record, actor.Script));
            placed[^1].DepthMode = ObjectDepth.ModeFor(actor.Flags);
        }

        return placed;
    }

    public static void PlaceHired(
        List<PlacedObject> placed,
        HiredParty party,
        IReadOnlyList<ActorDefinition> actors,
        IReadOnlyList<KindDefinition> kinds,
        int jakeX,
        int jakeY,
        int jakeZ,
        int facing)
    {
        party.Arrive();
        if (party.Members.Count > 0)
        {
            party.Members[0].Slot = 0;
        }

        for (int i = 1; i < party.Members.Count; i++)
        {
            HiredMember member = party.Members[i];
            if ((uint)member.Actor >= (uint)actors.Count || (uint)member.Kind >= (uint)kinds.Count)
            {
                continue;
            }

            ActorDefinition actor = actors[member.Actor];
            KindDefinition kind = kinds[member.Kind];
            int slot = placed.Count;
            PlacedObject created = Create(
                slot,
                actor.Index,
                kind,
                jakeX,
                jakeY,
                jakeZ,
                actor.Record,
                actor.Script);
            created.Facing = facing;
            created.Flags |= SolidObject.RunnerClass;
            created.DepthMode = ObjectDepth.ModeFor(actor.Flags);
            placed.Add(created);
            member.Slot = slot;
        }
    }

    private static PlacedObject Create(
        int slot,
        int actor,
        KindDefinition kind,
        int x,
        int y,
        int z,
        int? record,
        int script) =>
        new(
            slot,
            actor,
            kind.Index,
            kind.Name,
            x << FineShift,
            y << FineShift,
            z << FineShift,
            // Jake's stand-in walks before he starts an action. Every other object has no box until then.
            slot == JakeSlot ? kind.IdleBox : default,
            record,
            script,
            kind.Flags);
}
