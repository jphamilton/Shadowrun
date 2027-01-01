namespace Shadowrun.Core.Combat;

public sealed class GameRandom
{
    private readonly Func<ushort> _nextWord;

    public GameRandom(Func<ushort> nextWord)
    {
        _nextWord = nextWord ?? throw new ArgumentNullException(nameof(nextWord));
    }

    public static GameRandom FromSeed(int seed)
    {
        var random = new Random(seed);
        return new GameRandom(() => (ushort)random.Next(ushort.MaxValue + 1));
    }

    /// <summary>A source that differs each time the game is run.</summary>
    public static GameRandom Unseeded()
    {
        var random = new Random();
        return new GameRandom(() => (ushort)random.Next(ushort.MaxValue + 1));
    }

    public ushort Word() => _nextWord();

    public int Below(int range)
    {
        if (range < 0 || range > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(range), range, "Random range must fit in 16 bits.");
        }

        if (range == 0)
        {
            return 0;
        }

        int mask = MaskFor(range);
        int value;
        do
        {
            value = _nextWord() & mask;
        }
        while (value >= range);

        return value;
    }

    public static int MaskFor(int range)
    {
        if (range <= 0 || range > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(range), range, "Mask range must be 1 through 65535.");
        }

        int value = range;
        int shifts = 0;
        do
        {
            bool carry = (value & 0x8000) != 0;
            value = (value << 1) & 0xFFFF;
            shifts++;
            if (carry)
            {
                break;
            }
        }
        while (shifts < 16);

        return (1 << (17 - shifts)) - 1;
    }
}
