namespace Shadowrun.Assets.Text;

public enum ConversationKey : byte
{
    Default = 0xFD,
    Talk = 0xFE,
    Greeting = 0xFF
}

public sealed record ConversationEntry(
    byte Key,
    byte Length,
    byte Flags,
    IReadOnlyList<byte> LearnedKeywords,
    ushort? ScriptId,
    ushort TextPointer,
    string Text);

public sealed record ConversationRecord(
    int Offset,
    int PortraitPointer,
    bool MirrorPortrait,
    byte Music,
    IReadOnlyList<ConversationEntry> Entries);

public sealed record ConversationDump(
    IReadOnlyList<ConversationRecord> Records,
    IReadOnlyList<ushort> DialogPointers);

public static class ConversationRom
{
    public const int RecordRomOffset = 0x680C0;
    public const int PointerTableRomOffset = 0x147A;
    public const int RecordCount = 139;
    public const int RecordBankBase = 0x60000;
    public const byte RecordEnd = 0xF8;
    public const byte LearnCountMask = 0x0F;
    public const byte ScriptFlag = 0x80;
    public const byte MirrorFlag = 0x80;
    public const byte MusicMask = 0x7F;

    public static ConversationDump Read(ReadOnlySpan<byte> rom, HuffmanSymbolTree tree)
    {
        var records = new List<ConversationRecord>(RecordCount);
        int offset = RecordRomOffset;
        for (int i = 0; i < RecordCount; i++)
        {
            records.Add(ReadRecord(rom, offset, tree, out offset));
        }

        var pointers = new ushort[RecordCount];
        for (int i = 0; i < RecordCount; i++)
        {
            int address = PointerTableRomOffset + (i * 2);
            pointers[i] = (ushort)(rom[address] | (rom[address + 1] << 8));
        }

        return new ConversationDump(records, pointers);
    }

    public static int PointerToRomOffset(ushort bankAddress) => RecordBankBase + bankAddress;

    private static ConversationRecord ReadRecord(
        ReadOnlySpan<byte> rom,
        int startOffset,
        HuffmanSymbolTree tree,
        out int endOffset)
    {
        if (startOffset + 4 > rom.Length)
        {
            throw new InvalidDataException("Conversation record header is outside the ROM.");
        }

        int portrait = rom[startOffset] | (rom[startOffset + 1] << 8) | (rom[startOffset + 2] << 16);
        byte headerFlags = rom[startOffset + 3];
        int offset = startOffset + 4;
        var entries = new List<ConversationEntry>();

        while (true)
        {
            if (offset >= rom.Length)
            {
                throw new InvalidDataException("Conversation record ended before the terminator.");
            }

            byte key = rom[offset];
            if (key == RecordEnd)
            {
                offset++;
                break;
            }

            entries.Add(ReadEntry(rom, offset, tree, out offset));
        }

        endOffset = offset;
        return new ConversationRecord(
            startOffset,
            portrait,
            (headerFlags & MirrorFlag) != 0,
            (byte)(headerFlags & MusicMask),
            entries);
    }

    private static ConversationEntry ReadEntry(
        ReadOnlySpan<byte> rom,
        int startOffset,
        HuffmanSymbolTree tree,
        out int endOffset)
    {
        if (startOffset + 3 > rom.Length)
        {
            throw new InvalidDataException("Conversation entry header is outside the ROM.");
        }

        byte key = rom[startOffset];
        byte length = rom[startOffset + 1];
        byte flags = rom[startOffset + 2];
        int learnCount = flags & LearnCountMask;
        bool hasScript = (flags & ScriptFlag) != 0;
        int expectedLength = 2 + learnCount + (hasScript ? 2 : 0) + 2;
        if (length != expectedLength)
        {
            throw new InvalidDataException("Conversation entry length does not match its flag byte.");
        }

        int offset = startOffset + 3;
        if (offset + learnCount + (hasScript ? 2 : 0) + 2 > rom.Length)
        {
            throw new InvalidDataException("Conversation entry body is outside the ROM.");
        }

        byte[] learned = rom.Slice(offset, learnCount).ToArray();
        offset += learnCount;
        ushort? scriptId = null;
        if (hasScript)
        {
            scriptId = (ushort)(rom[offset] | (rom[offset + 1] << 8));
            offset += 2;
        }

        ushort textPointer = (ushort)(rom[offset] | (rom[offset + 1] << 8));
        offset += 2;
        if (offset != startOffset + 1 + length)
        {
            throw new InvalidDataException("Conversation entry cursor does not match the length byte.");
        }

        string text = HuffmanText.ReadLineAtPointer(rom, textPointer, tree).Text;
        endOffset = offset;
        return new ConversationEntry(key, length, flags, learned, scriptId, textPointer, text);
    }
}
