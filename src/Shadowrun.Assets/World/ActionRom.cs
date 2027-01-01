namespace Shadowrun.Assets.World;

public static class ActionRom
{
    public const int KindCount = KindRom.Count;
    public const int DrawnKindCount = KindCount - 1;
    public const int Bank = KindRom.Bank;
    public const int TableAddress = KindRom.ActionTableAddress;
    public const int DirectionCount = 8;
    public const int RecordHeaderBytes = 8;
    public const int FrameCountMask = 0x7F;
    public const int LoopBit = 0x80;
    public const int ExpectedRecordCount = 673;

    public static KindActions[] ReadAll(ReadOnlySpan<byte> rom)
    {
        int tablePc = UsaRom.ToPc(Bank, TableAddress);
        var kinds = new KindActions[KindCount];
        var seenRecords = new HashSet<ushort>();
        for (int kind = 0; kind < KindCount; kind++)
        {
            ushort listAddress = ReadWord(rom, tablePc + kind * 2);
            if (listAddress == TableAddress)
            {
                kinds[kind] = new KindActions(kind, []);
                continue;
            }

            if (listAddress < 0x8000)
            {
                throw new InvalidDataException($"Kind {kind} action list ${listAddress:X4} is outside ROM.");
            }

            ushort firstRecord = ReadWord(rom, UsaRom.ToPc(Bank, listAddress));
            if (firstRecord < listAddress || ((firstRecord - listAddress) & 1) != 0)
            {
                throw new InvalidDataException($"Kind {kind} action list ${listAddress:X4} does not end at its first record.");
            }

            int actionCount = (firstRecord - listAddress) / 2;
            var actions = new ActionRecord[actionCount];
            for (int action = 0; action < actionCount; action++)
            {
                ushort recordAddress = ReadWord(rom, UsaRom.ToPc(Bank, listAddress) + action * 2);
                actions[action] = ReadRecord(rom, recordAddress);
                seenRecords.Add(recordAddress);
            }

            kinds[kind] = new KindActions(kind, actions);
        }

        if (seenRecords.Count != ExpectedRecordCount)
        {
            throw new InvalidDataException(
                $"Expected {ExpectedRecordCount} action records, found {seenRecords.Count}.");
        }

        return kinds;
    }

    public static IEnumerable<ushort> PictureWords(IEnumerable<KindActions> kinds) =>
        kinds.SelectMany(kind => kind.Actions)
            .SelectMany(action => action.Directions)
            .Where(direction => direction is not null)
            .SelectMany(direction => direction!.Frames)
            .Distinct();

    private static ActionRecord ReadRecord(ReadOnlySpan<byte> rom, ushort address)
    {
        if (address < 0x8000)
        {
            throw new InvalidDataException($"Action record ${address:X4} is outside ROM.");
        }

        int pc = UsaRom.ToPc(Bank, address);
        byte countByte = (byte)(rom[pc + 1] ^ LoopBit);
        int frameCount = countByte & FrameCountMask;
        var directions = new ActionDirection?[DirectionCount];
        for (int direction = 0; direction < DirectionCount; direction++)
        {
            byte offset = rom[pc + RecordHeaderBytes + direction];
            if (offset == 0)
            {
                continue;
            }

            var frames = new ushort[frameCount];
            int framePc = UsaRom.ToPc(Bank, address + RecordHeaderBytes + offset);
            for (int frame = 0; frame < frameCount; frame++)
            {
                frames[frame] = ReadWord(rom, framePc + frame * 2);
            }

            directions[direction] = new ActionDirection(frames);
        }

        return new ActionRecord(
            rom[pc],
            (byte)frameCount,
            (countByte & LoopBit) != 0,
            rom[pc + 2],
            unchecked((sbyte)rom[pc + 3]),
            unchecked((sbyte)rom[pc + 4]),
            unchecked((sbyte)rom[pc + 5]),
            unchecked((sbyte)rom[pc + 6]),
            rom[pc + 7],
            directions);
    }

    private static ushort ReadWord(ReadOnlySpan<byte> rom, int offset) =>
        (ushort)(rom[offset] | (rom[offset + 1] << 8));
}
