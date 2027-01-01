namespace Shadowrun.Core.World;

public static class ObjectPool
{
    public const int RecordBytes = 5;
    public const int RecordCount = 703;
    public const ushort Unheld = 0xFFFF;

    public static bool IsUnheld(ReadOnlySpan<byte> pool, int? record)
    {
        if (record is not int index)
        {
            return true;
        }

        if ((uint)index >= RecordCount || pool.Length < RecordCount * RecordBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(record), record, "State record is outside the object pool.");
        }

        int offset = index * RecordBytes;
        ushort holder = (ushort)(pool[offset + 3] | (pool[offset + 4] << 8));
        return holder == Unheld;
    }

    public static byte GetFlags(ReadOnlySpan<byte> pool, int record) => pool[Offset(pool, record) + 1];

    public static void SetFlags(Span<byte> pool, int record, byte flags) =>
        pool[Offset(pool, record) + 1] = flags;

    public static byte GetHealth(ReadOnlySpan<byte> pool, int record) => pool[Offset(pool, record) + 2];

    public static byte GetCount(ReadOnlySpan<byte> pool, int record) => pool[Offset(pool, record) + 2];

    public static ushort GetHolder(ReadOnlySpan<byte> pool, int record)
    {
        int offset = Offset(pool, record);
        return (ushort)(pool[offset + 3] | (pool[offset + 4] << 8));
    }

    public static void SetHolder(Span<byte> pool, int record, ushort holder)
    {
        int offset = Offset(pool, record);
        pool[offset + 3] = (byte)holder;
        pool[offset + 4] = (byte)(holder >> 8);
    }

    public static void SetHealth(Span<byte> pool, int record, byte health) =>
        pool[Offset(pool, record) + 2] = health;

    public static void SetCount(Span<byte> pool, int record, byte count) =>
        SetHealth(pool, record, count);

    public static bool IsHeld(ReadOnlySpan<byte> pool, int record) =>
        (GetHolder(pool, record) & 0x8000) == 0;

    public static void OrFlags(Span<byte> pool, int record, byte bits) =>
        pool[Offset(pool, record) + 1] |= bits;

    public static void AndFlags(Span<byte> pool, int record, byte bits) =>
        pool[Offset(pool, record) + 1] &= bits;

    private static int Offset(ReadOnlySpan<byte> pool, int record)
    {
        if ((uint)record >= RecordCount || pool.Length < RecordCount * RecordBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(record), record, "State record is outside the object pool.");
        }

        return record * RecordBytes;
    }
}
