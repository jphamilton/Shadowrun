using System.Numerics;

namespace Shadowrun.Assets.Compression;

public readonly record struct GolombLzBlock(byte[] Data, int EndOffset);

public static class GolombLz
{
    private const int HeaderSize = 4;
    private const int MinimumMatchLength = 3;

    public static byte[] Decompress(ReadOnlySpan<byte> source, int startOffset = 0) =>
        DecompressBlock(source, startOffset).Data;

    public static GolombLzBlock DecompressBlock(ReadOnlySpan<byte> source, int startOffset = 0)
    {
        var reader = new BitReader(source, startOffset);
        int decompressedSize = reader.ReadUInt16LittleEndian();
        return DecompressBody(source, startOffset, decompressedSize);
    }

    public static GolombLzBlock DecompressFixed(ReadOnlySpan<byte> source, int startOffset, int decompressedSize)
    {
        if (decompressedSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(decompressedSize));
        }

        return DecompressBody(source, startOffset, decompressedSize);
    }

    private static GolombLzBlock DecompressBody(ReadOnlySpan<byte> source, int startOffset, int decompressedSize)
    {
        var reader = new BitReader(source, startOffset + 2);
        int controlOffset = reader.ReadUInt16LittleEndian();
        if (controlOffset < 2)
        {
            throw new InvalidDataException("Golomb-LZ control offset is shorter than the header remainder.");
        }

        int dataSize = controlOffset - 2;
        ReadOnlySpan<byte> literals = reader.ReadBytes(dataSize);
        int controlStart = startOffset + 2 + controlOffset;
        var control = new BitReader(source, controlStart);

        byte[] output = new byte[decompressedSize];
        int outputPos = 0;
        int literalPos = 0;
        bool nextIsLiteral = true;

        while (outputPos < decompressedSize)
        {
            if (nextIsLiteral)
            {
                int copyAmount = control.ReadGolomb();
                copyAmount = TruncateCopy(copyAmount, outputPos, decompressedSize);
                if (literalPos + copyAmount > literals.Length)
                {
                    throw new InvalidDataException("Golomb-LZ literal copy ran past the data section.");
                }

                literals.Slice(literalPos, copyAmount).CopyTo(output.AsSpan(outputPos));
                outputPos += copyAmount;
                literalPos += copyAmount;
                nextIsLiteral = false;
            }
            else
            {
                int sourcePos = control.ReadBits(BitWidth(outputPos));
                int copyAmount = control.ReadGolomb() + 2;
                copyAmount = TruncateCopy(copyAmount, outputPos, decompressedSize);
                if ((uint)sourcePos >= (uint)outputPos)
                {
                    throw new InvalidDataException("Golomb-LZ pastcopy source is outside the bytes written so far.");
                }

                for (int i = 0; i < copyAmount; i++)
                {
                    output[outputPos++] = output[sourcePos++];
                }

                if (outputPos < decompressedSize)
                {
                    nextIsLiteral = control.ReadBit() == 0;
                }
            }
        }

        control.AlignToByte();
        return new GolombLzBlock(output, control.ByteOffset);
    }

    public static byte[] Compress(ReadOnlySpan<byte> source)
    {
        if (source.Length > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(source), "Golomb-LZ output size must fit in 16 bits.");
        }

        var literals = new List<byte>();
        var control = new BitWriter();
        int index = 0;
        int queuedLiterals = 0;
        bool wroteCommand = false;

        while (index < source.Length)
        {
            FindBestMatch(source, index, out int matchIndex, out int matchLength);
            if (matchLength >= MinimumMatchLength)
            {
                if (queuedLiterals > 0)
                {
                    WriteLiteralCommand(control, queuedLiterals);
                    wroteCommand = true;
                    queuedLiterals = 0;
                }
                else if (wroteCommand)
                {
                    control.WriteBit(1);
                }

                control.WriteBits(matchIndex, BitWidth(index));
                control.WriteGolomb(matchLength - 2);
                wroteCommand = true;
                index += matchLength;
            }
            else
            {
                literals.Add(source[index]);
                queuedLiterals++;
                index++;
            }
        }

        if (queuedLiterals > 0)
        {
            WriteLiteralCommand(control, queuedLiterals);
        }

        byte[] controlBytes = control.ToArray(skipBits: control.BitCount == 0 ? 0 : 1);
        int controlOffset = literals.Count + 2;
        if (controlOffset > ushort.MaxValue)
        {
            throw new InvalidDataException("Golomb-LZ control offset does not fit in 16 bits.");
        }

        byte[] packed = new byte[HeaderSize + literals.Count + controlBytes.Length];
        packed[0] = (byte)source.Length;
        packed[1] = (byte)(source.Length >> 8);
        packed[2] = (byte)controlOffset;
        packed[3] = (byte)(controlOffset >> 8);
        literals.CopyTo(packed, HeaderSize);
        controlBytes.CopyTo(packed, HeaderSize + literals.Count);
        return packed;
    }

    private static void WriteLiteralCommand(BitWriter control, int literalCount)
    {
        control.WriteBit(0);
        control.WriteGolomb(literalCount);
    }

    private static void FindBestMatch(ReadOnlySpan<byte> source, int index, out int matchIndex, out int matchLength)
    {
        matchIndex = 0;
        matchLength = 0;
        int compareLimit = source.Length - index;

        for (int candidate = 0; candidate < index; candidate++)
        {
            int length = 0;
            while (length < compareLimit && source[candidate + length] == source[index + length])
            {
                length++;
            }

            if (length > matchLength)
            {
                matchIndex = candidate;
                matchLength = length;
            }
        }
    }

    private static int TruncateCopy(int copyAmount, int outputPos, int decompressedSize)
    {
        int remaining = decompressedSize - outputPos;
        return copyAmount > remaining ? remaining : copyAmount;
    }

    private static int BitWidth(int value) =>
        value <= 0 ? 0 : 32 - BitOperations.LeadingZeroCount((uint)value);
}
