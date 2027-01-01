namespace Shadowrun.Core.Combat;

public sealed class FightList
{
    private readonly List<int> _slots = [];

    public IReadOnlyList<int> Slots => _slots;

    public bool IsEmpty => _slots.Count == 0;

    public void Append(int slot) => _slots.Add(slot);

    public bool Remove(int slot)
    {
        int index = _slots.LastIndexOf(slot);
        if (index < 0)
        {
            return false;
        }

        _slots.RemoveAt(index);
        return true;
    }

    public bool Contains(int slot) => _slots.Contains(slot);

    public int LastOrNone() => _slots.Count == 0 ? 0xFFFF : _slots[^1];

    public int Previous(int slot)
    {
        int index = _slots.LastIndexOf(slot);
        return index <= 0 ? 0xFFFF : _slots[index - 1];
    }
}
