using System.Security.Cryptography;
using System.Text;
using Shadowrun.Assets;
using Shadowrun.Assets.Text;

namespace Shadowrun.Tests;

public class ConversationRomTests
{
    private const string StructuralSha256 = "7f7357cded6a3e423d9491f2cac12729e3710752878e2e8a045d91c1b26b9a00";

    [RequiresRomFact]
    public void ConversationTrees_UsaRom_HasOneHundredThirtyNineRecords()
    {
        byte[] rom = LoadUsaRom();
        HuffmanSymbolTree tree = HuffmanText.ReadTree(rom);
        ConversationDump dump = ConversationRom.Read(rom, tree);

        Assert.Equal(ConversationRom.RecordCount, dump.Records.Count);
        Assert.Equal(ConversationRom.RecordCount, dump.DialogPointers.Count);
        Assert.Equal(ConversationRom.RecordRomOffset, dump.Records[0].Offset);
        Assert.Equal(0x692AF, dump.Records[^1].Offset + RecordByteLength(dump.Records[^1]));
        Assert.Equal(731, dump.Records.Sum(record => record.Entries.Count));
        Assert.Equal(76, dump.Records.Sum(record => record.Entries.Count(entry => entry.ScriptId is not null)));
        Assert.Equal(2, dump.Records.Count(record => record.Entries.Count == 0));
        Assert.Equal("Hey you! Yeah you! You gots meat? You gots brains? You low on creds, eh? Why not you wanna try fighting here for the money, eh?",
            dump.Records.Single(record => record.Offset == ConversationRom.PointerToRomOffset(dump.DialogPointers[0]))
                .Entries.Single(entry => entry.Key == (byte)ConversationKey.Greeting).Text);
    }

    [RequiresRomFact]
    public void ConversationTrees_UsaPointerTable_PermutesSequentialRecords()
    {
        byte[] rom = LoadUsaRom();
        HuffmanSymbolTree tree = HuffmanText.ReadTree(rom);
        ConversationDump dump = ConversationRom.Read(rom, tree);

        ushort[] sequential = dump.Records
            .Select(record => (ushort)(0x8000 + (record.Offset - 0x68000)))
            .OrderBy(pointer => pointer)
            .ToArray();
        ushort[] table = dump.DialogPointers.OrderBy(pointer => pointer).ToArray();

        Assert.Equal(sequential, table);
        Assert.Equal(dump.DialogPointers.Count, dump.DialogPointers.Distinct().Count());
        Assert.NotEqual(sequential[0], dump.DialogPointers[0]);
    }

    [RequiresRomFact]
    public void ConversationTrees_UsaDump_MatchesStructuralSha256()
    {
        byte[] rom = LoadUsaRom();
        HuffmanSymbolTree tree = HuffmanText.ReadTree(rom);
        IReadOnlyList<HuffmanLine> lines = HuffmanText.ReadDumpLines(rom, tree);
        ConversationDump dump = ConversationRom.Read(rom, tree);

        Assert.Equal(StructuralSha256, HashStructure(lines, dump));
    }

    [RequiresRomFact]
    public void KeywordNameTable_UsaRom_PointsAtTheFirstSixtyFourLines()
    {
        const int nameTable = 0x68000;
        byte[] rom = LoadUsaRom();
        HuffmanSymbolTree tree = HuffmanText.ReadTree(rom);
        int[] table = Enumerable.Range(0, HuffmanText.KeywordCount)
            .Select(id => HuffmanText.TreeRomOffset + (rom[nameTable + (id * 2)] | (rom[nameTable + (id * 2) + 1] << 8)))
            .ToArray();

        Assert.Equal(0xE8578, table[0]);
        Assert.Equal(
            HuffmanText.ReadDumpLines(rom, tree, HuffmanText.KeywordCount).Select(line => line.Offset),
            table);
    }

    private static int RecordByteLength(ConversationRecord record)
    {
        int length = 5;
        foreach (ConversationEntry entry in record.Entries)
        {
            length += 1 + entry.Length;
        }

        return length;
    }

    private static string HashStructure(IReadOnlyList<HuffmanLine> lines, ConversationDump dump)
    {
        using var stream = new MemoryStream();
        for (int i = 0; i < lines.Count; i++)
        {
            stream.Write(Encoding.ASCII.GetBytes($"L|{i}|{lines[i].Offset:X5}|"));
            stream.Write(Encoding.Latin1.GetBytes(lines[i].Text));
            stream.WriteByte((byte)'\n');
        }

        foreach (ConversationRecord record in dump.Records)
        {
            byte headerFlags = (byte)(record.Music | (record.MirrorPortrait ? ConversationRom.MirrorFlag : 0));
            stream.Write(Encoding.ASCII.GetBytes(
                $"C|{record.Offset:X5}|{record.PortraitPointer:X6}|{headerFlags:X2}|{record.Entries.Count}\n"));
            foreach (ConversationEntry entry in record.Entries)
            {
                string learned = Convert.ToHexString(entry.LearnedKeywords.ToArray());
                string script = entry.ScriptId is ushort id ? $"{id:X4}" : string.Empty;
                int textOffset = HuffmanText.TreeRomOffset + entry.TextPointer;
                stream.Write(Encoding.ASCII.GetBytes(
                    $"E|{entry.Key:X2}|{entry.Length:X2}|{entry.Flags:X2}|{learned}|{script}|{textOffset:X5}|"));
                stream.Write(Encoding.Latin1.GetBytes(entry.Text));
                stream.WriteByte((byte)'\n');
            }
        }

        stream.Write(Encoding.ASCII.GetBytes(
            "P|" + string.Join(',', dump.DialogPointers.Select(pointer => $"{pointer:X4}")) + "\n"));
        return Convert.ToHexString(SHA256.HashData(stream.ToArray())).ToLowerInvariant();
    }

    private static byte[] LoadUsaRom() => UsaRom.LoadLocal();
}
