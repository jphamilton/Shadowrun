namespace Shadowrun.Core.Frontend;

/// <summary>The fires over the title city: burning fires, fireballs, and small embers.</summary>
internal sealed class TitleFires(TitleFireTable table, Action<int, int> playSound)
{
    private const int Slots = 8;
    private const int None = -1;
    private const int StandingFrame = 30;
    private const int EmberFrame = 20;
    private const int LoopFrame = -2;
    private const int FireballRow = 0x38;
    private const int EmberRow = 0x35;
    private const int FirstSound = 4;

    // Left volume in the high nibble and right volume in the low nibble, by 32-pixel column.
    private static readonly int[] SoundVolumes =
        [0xF2, 0xF4, 0xF6, 0xF8, 0xFA, 0xFF, 0xFF, 0xAF, 0x8F, 0x6F, 0x4F, 0x2F, 0, 0, 0, 0];

    private readonly Slot[] _fires = new Slot[Slots];
    private readonly Slot[] _embers = new Slot[Slots];
    private int _nextFireball;
    private int _nextEmber;

    public int Frame { get; private set; }

    public void Reset()
    {
        Array.Fill(_fires, new Slot(None, 0, 0));
        Array.Fill(_embers, new Slot(None, 0, 0));
        for (int i = 0; i < table.Standing.Count; i++)
        {
            TitleFireSpawn spawn = table.Standing[i];
            _fires[i] = new Slot(StandingFrame + spawn.Start / 2, spawn.X / 2, spawn.Y / 2 + FireballRow);
        }

        Frame = 0;
        _nextFireball = 0;
        _nextEmber = 0;
    }

    public IReadOnlyList<TitleFire> Tick(int pan)
    {
        var shown = new List<TitleFire>();
        Advance(_fires, pan / 4, 3, ember: false, shown);
        Advance(_embers, pan / 8, 7, ember: true, shown);
        for (; Due(table.Fireballs, _nextFireball); _nextFireball++)
        {
            StartFireball(table.Fireballs[_nextFireball], pan / 4);
        }

        for (; Due(table.Embers, _nextEmber); _nextEmber++)
        {
            TitleFireSpawn spawn = table.Embers[_nextEmber];
            int slot = Array.FindLastIndex(_embers, ember => ember.Frame < 0);
            if (slot >= 0)
            {
                _embers[slot] = new Slot(EmberFrame, spawn.X / 2, spawn.Y / 2 + EmberRow);
            }
        }

        Frame++;
        return shown;
    }

    private bool Due(IReadOnlyList<TitleFireSpawn> spawns, int next) =>
        next < spawns.Count && spawns[next].Start == Frame;

    private void Advance(Slot[] slots, int scroll, int frameMask, bool ember, List<TitleFire> shown)
    {
        for (int i = slots.Length - 1; i >= 0; i--)
        {
            Slot slot = slots[i];
            if (slot.Frame < 0)
            {
                continue;
            }

            shown.Add(new TitleFire(table.Frames[slot.Frame], slot.X - scroll, slot.Y, ember));
            if ((Frame & frameMask) != 0)
            {
                continue;
            }

            int next = slot.Frame + 1;
            int cell = table.Frames[next];
            slots[i] = slot with { Frame = cell >= 0 ? next : cell == LoopFrame ? StandingFrame : None };
        }
    }

    private void StartFireball(TitleFireSpawn spawn, int scroll)
    {
        int slot = Array.FindLastIndex(_fires, fire => fire.Frame < 0);
        if (slot < 0)
        {
            return;
        }

        int x = spawn.X / 2;
        _fires[slot] = new Slot(0, x, spawn.Y / 2 + FireballRow);
        playSound(BurstSound(slot), BurstVolumes(x - scroll));
    }

    public static int BurstSound(int slot) => FirstSound + (slot & 3);

    public static int BurstVolumes(int screenX) => SoundVolumes[((screenX + 0x40) >> 5) & 0x0F];

    private readonly record struct Slot(int Frame, int X, int Y);
}
