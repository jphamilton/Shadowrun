using System.Text;
using Shadowrun.Assets.Compression;

namespace Shadowrun.Assets.Text;

public readonly record struct HuffmanLine(int Offset, string Text, int EndOffset);

public sealed class HuffmanSymbolTree
{
    internal const int LeafFlag = 0x8000;
    internal const int CharacterMask = 0x7F;
    internal const int LineTerminator = 0x0A;

    private readonly ushort[] _children;

    internal HuffmanSymbolTree(ushort[] children)
    {
        _children = children;
    }

    internal ushort Child(int nodeOffset, int bit)
    {
        int index = (nodeOffset / 2) + bit;
        if ((uint)nodeOffset >= (uint)_children.Length * 2 || (nodeOffset & 1) != 0 || (uint)index >= (uint)_children.Length)
        {
            throw new InvalidDataException("Huffman tree walk left the node table.");
        }

        return _children[index];
    }
}

public static class HuffmanText
{
    public const int TreeRomOffset = 0xE8000;
    public const int SecondBankRomOffset = 0xF0000;
    public const int KeywordCount = 64;
    public const int DumpLineCount = 1608;
    public const int MappedLineCount = 1606;
    public const int MappedTextEndOffset = 0xF2D79;

    public static HuffmanSymbolTree ReadTree(ReadOnlySpan<byte> rom)
    {
        var children = new List<ushort>();
        var pending = new Queue<int>();
        pending.Enqueue(0);
        var seen = new HashSet<int>();

        while (pending.Count > 0)
        {
            int nodeOffset = pending.Dequeue();
            if (!seen.Add(nodeOffset))
            {
                continue;
            }

            int address = TreeRomOffset + nodeOffset;
            if (address + 4 > rom.Length)
            {
                throw new InvalidDataException("Huffman tree node is outside the ROM.");
            }

            ushort left = ReadUInt16(rom, address);
            ushort right = ReadUInt16(rom, address + 2);
            EnsureChildCapacity(children, nodeOffset);
            children[nodeOffset / 2] = left;
            children[nodeOffset / 2 + 1] = right;
            EnqueueInternal(pending, left);
            EnqueueInternal(pending, right);
        }

        return new HuffmanSymbolTree([.. children]);
    }

    public static HuffmanLine ReadLine(ReadOnlySpan<byte> rom, int startOffset, HuffmanSymbolTree tree)
    {
        var reader = new BitReader(rom, startOffset);
        var text = new StringBuilder();

        while (true)
        {
            int nodeOffset = 0;
            ushort child;
            do
            {
                child = tree.Child(nodeOffset, reader.ReadBit());
                if (child < HuffmanSymbolTree.LeafFlag)
                {
                    nodeOffset = child;
                }
            }
            while (child < HuffmanSymbolTree.LeafFlag);

            int leaf = child & 0x7F7F;
            int first = (leaf >> 8) & HuffmanSymbolTree.CharacterMask;
            int second = leaf & HuffmanSymbolTree.CharacterMask;
            if (first == HuffmanSymbolTree.LineTerminator)
            {
                break;
            }

            text.Append((char)first);
            if (second == 0)
            {
                continue;
            }

            if (second == HuffmanSymbolTree.LineTerminator)
            {
                break;
            }

            text.Append((char)second);
        }

        reader.AlignToByte();
        return new HuffmanLine(startOffset, text.ToString(), reader.ByteOffset);
    }

    public static HuffmanLine ReadLineAtPointer(ReadOnlySpan<byte> rom, ushort textPointer, HuffmanSymbolTree tree) =>
        ReadLine(rom, TreeRomOffset + textPointer, tree);

    public static IReadOnlyList<HuffmanLine> ReadDumpLines(ReadOnlySpan<byte> rom, HuffmanSymbolTree tree, int count = DumpLineCount)
    {
        var lines = new List<HuffmanLine>(count);
        int start = TreeRomOffset + TreeByteLength(rom);
        for (int i = 0; i < count; i++)
        {
            HuffmanLine line = ReadLine(rom, start, tree);
            if (start < SecondBankRomOffset && line.EndOffset >= SecondBankRomOffset)
            {
                line = ReadLine(rom, SecondBankRomOffset, tree);
            }

            lines.Add(line);
            start = line.EndOffset;
        }

        return lines;
    }

    public static IReadOnlyList<string> ReadKeywords(ReadOnlySpan<byte> rom, HuffmanSymbolTree tree) =>
        ReadDumpLines(rom, tree, KeywordCount).Select(line => line.Text).ToArray();

    public static string ToDumpDisplay(string text)
    {
        var display = new StringBuilder(text.Length);
        foreach (char ch in text)
        {
            int value = ch;
            if (value == 0)
            {
                continue;
            }

            if (value < 0x20 || value > 0x7E)
            {
                display.Append($"[{value:X2}]");
            }
            else
            {
                display.Append(ch);
            }
        }

        return display.ToString();
    }

    public static int TreeByteLength(ReadOnlySpan<byte> rom)
    {
        HuffmanSymbolTree tree = ReadTree(rom);
        int maxOffset = 0;
        var pending = new Queue<int>();
        pending.Enqueue(0);
        var seen = new HashSet<int>();
        while (pending.Count > 0)
        {
            int nodeOffset = pending.Dequeue();
            if (!seen.Add(nodeOffset))
            {
                continue;
            }

            maxOffset = Math.Max(maxOffset, nodeOffset);
            EnqueueInternal(pending, tree.Child(nodeOffset, 0));
            EnqueueInternal(pending, tree.Child(nodeOffset, 1));
        }

        return maxOffset + 4;
    }

    private static void EnqueueInternal(Queue<int> pending, ushort child)
    {
        if (child < HuffmanSymbolTree.LeafFlag)
        {
            pending.Enqueue(child);
        }
    }

    private static void EnsureChildCapacity(List<ushort> children, int nodeOffset)
    {
        int needed = nodeOffset / 2 + 2;
        while (children.Count < needed)
        {
            children.Add(0);
        }
    }

    private static ushort ReadUInt16(ReadOnlySpan<byte> rom, int offset) =>
        (ushort)(rom[offset] | (rom[offset + 1] << 8));
}
