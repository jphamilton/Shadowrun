using Shadowrun.Core.World;

namespace Shadowrun.Core.Runners;

public sealed class HiredMember
{
    private const int ActorBytes = 7;

    public HiredMember(ushort objectNumber, int kind, byte fightsLeft)
    {
        ObjectNumber = objectNumber;
        Kind = kind;
        FightsLeft = fightsLeft;
    }

    public ushort ObjectNumber { get; }
    public int Actor => ObjectNumber / ActorBytes;

    /// <summary>The body the hire script asked for. Two runners have another kind in the actor table.</summary>
    public int Kind { get; }
    /// <summary>Fights this runner stays for. The runner leaves at zero.</summary>
    public byte FightsLeft { get; set; }
    public int Slot { get; set; } = -1;

    /// <summary>The order this member entered the room in, last hired first. Null after a hire in this room.</summary>
    internal int? ArrivalPlace { get; set; }
}

public sealed class HiredParty
{
    public const int SlotCount = 4;
    public const ushort EmptyTail = 0xFFFE;
    public const ushort JakeObjectNumber = 0x08B2;

    private readonly List<HiredMember> _members = [];

    // Removing a member closes the gap but leaves a copy of the last one behind it.
    private readonly Leftover?[] _leftovers = new Leftover?[SlotCount];
    private ushort[] _arrivals = [];

    public IReadOnlyList<HiredMember> Members => _members;
    public ushort Tail => _members.Count == 0 ? EmptyTail : (ushort)((_members.Count - 1) * 2);
    public bool IsFull => _members.Count >= SlotCount;

    /// <summary>A new game has no party until the opening places Jake.</summary>
    public void Clear()
    {
        _members.Clear();
        Array.Clear(_leftovers);
    }

    public void ResetToJake()
    {
        Clear();
        _members.Add(new HiredMember(JakeObjectNumber, ObjectPlacement.JakeKind, 30));
    }

    public bool Contains(ushort objectNumber) =>
        _members.Exists(member => member.ObjectNumber == objectNumber);

    public bool TryHire(HiredMember member)
    {
        if (IsFull || Contains(member.ObjectNumber))
        {
            return false;
        }

        _leftovers[_members.Count] = null;
        _members.Add(member);
        return true;
    }

    public bool Remove(ushort objectNumber)
    {
        int index = _members.FindIndex(member => member.ObjectNumber == objectNumber);
        if (index <= 0)
        {
            return false;
        }

        int last = _members.Count - 1;
        if (index < last)
        {
            _leftovers[last] = new Leftover(_members[last].ObjectNumber, _members[last].ArrivalPlace);
        }
        else
        {
            _leftovers[last] = last + 1 < SlotCount ? _leftovers[last + 1] : null;
        }

        _members.RemoveAt(index);
        return true;
    }

    /// <summary>The party enters a room, the last member first.</summary>
    public void Arrive()
    {
        for (int i = 0; i < _members.Count; i++)
        {
            _members[i].ArrivalPlace = _members.Count - 1 - i;
        }

        _arrivals = _members.Select(member => member.ObjectNumber).Reverse().ToArray();
    }

    /// <summary>
    /// The member whose health a decker takes into the Matrix. The search goes down from the runner's own number,
    /// so it can miss a decker, or stop at a leftover that now stands for someone else.
    /// </summary>
    public ushort? FindMatrixBody(ushort decker, int runner)
    {
        for (int i = Math.Min(runner, SlotCount - 1); i >= 0; i--)
        {
            if (i < _members.Count)
            {
                if (_members[i].ObjectNumber == decker)
                {
                    return decker;
                }
            }
            else if (_leftovers[i] is Leftover leftover && leftover.ObjectNumber == decker)
            {
                // Stand-in for a decker hired in this room: see docs/behavior.md Matrix, Not verified (Leftover decker).
                return leftover.ArrivalPlace is not int place ? decker
                    : place < _arrivals.Length ? _arrivals[place]
                    : null;
            }
        }

        return null;
    }

    public void Replace(IEnumerable<HiredMember> members)
    {
        Clear();
        _members.AddRange(members.Take(SlotCount));
        if (_members.Count == 0)
        {
            ResetToJake();
        }
    }

    public static byte HireFights(byte fights, byte leadership) =>
        (byte)Math.Min(255, fights + leadership * (fights >> 3));

    private readonly record struct Leftover(ushort ObjectNumber, int? ArrivalPlace);
}
