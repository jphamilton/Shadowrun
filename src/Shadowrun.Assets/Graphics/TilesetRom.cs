namespace Shadowrun.Assets.Graphics;

public static class TilesetRom
{
    public const int Count = 6;
    public const int BlockBytes = 16;
    public const int WordsPerBlock = 8;
    public const int BlockPointerBank = 0x8D;
    public const int BlockPointerAddress = 0xF1B2;
    public const int AttributePointerAddress = 0xF1BE;
    public static readonly int[] ExpectedBlockCounts = [104, 80, 80, 80, 128, 24];

    public static TilesetRecord[] ReadAll(ReadOnlySpan<byte> rom)
    {
        var tilesets = new TilesetRecord[Count];
        int blockTable = UsaRom.ToPc(BlockPointerBank, BlockPointerAddress);
        int attributeTable = UsaRom.ToPc(BlockPointerBank, AttributePointerAddress);
        for (int index = 0; index < Count; index++)
        {
            ushort blocksAddress = SnesPalette.ReadWord(rom, blockTable + index * 2);
            ushort attributesAddress = SnesPalette.ReadWord(rom, attributeTable + index * 2);
            int blockCount = (attributesAddress - blocksAddress) / BlockBytes;
            if (blockCount != ExpectedBlockCounts[index])
            {
                throw new InvalidDataException(
                    $"Tileset {index} has {blockCount} blocks, expected {ExpectedBlockCounts[index]}.");
            }

            int blocksPc = UsaRom.ToPc(BlockPointerBank, blocksAddress);
            int attributesPc = UsaRom.ToPc(BlockPointerBank, attributesAddress);
            var blocks = new TilesetBlock[blockCount];
            for (int block = 0; block < blockCount; block++)
            {
                var words = new ushort[WordsPerBlock];
                for (int word = 0; word < WordsPerBlock; word++)
                {
                    words[word] = SnesPalette.ReadWord(rom, blocksPc + block * BlockBytes + word * 2);
                }

                blocks[block] = new TilesetBlock(rom[attributesPc + block], words);
            }

            tilesets[index] = new TilesetRecord(index, blocks);
        }

        return tilesets;
    }
}

public sealed record TilesetRecord(int Index, IReadOnlyList<TilesetBlock> Blocks);

public sealed record TilesetBlock(byte Palette, IReadOnlyList<ushort> TileWords);
