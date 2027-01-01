namespace Shadowrun.Core.Audio;

public static class BrrDecoder
{
    public const int BlockBytes = 9;
    public const int BlockSamples = 16;

    public static short[] Decode(ReadOnlySpan<byte> brr)
    {
        int p1 = 0;
        int p2 = 0;
        return Decode(brr, ref p1, ref p2);
    }

    /// <summary>Decodes a sample and its repeating part, which continues from the sample's last values.</summary>
    internal static SampleWave DecodeLooping(ReadOnlySpan<byte> brr, int loopBlock)
    {
        int p1 = 0;
        int p2 = 0;
        short[] start = Decode(brr, ref p1, ref p2);
        return new SampleWave(start, Decode(brr[(loopBlock * BlockBytes)..], ref p1, ref p2));
    }

    private static short[] Decode(ReadOnlySpan<byte> brr, ref int p1, ref int p2)
    {
        if (brr.Length == 0 || brr.Length % BlockBytes != 0)
        {
            throw new InvalidDataException("BRR sample length is not a multiple of 9.");
        }

        var pcm = new short[brr.Length / BlockBytes * BlockSamples];
        int outIndex = 0;
        for (int block = 0; block < brr.Length; block += BlockBytes)
        {
            byte header = brr[block];
            int shift = header >> 4;
            int filter = header & 0x0C;
            for (int i = 0; i < BlockSamples; i++)
            {
                byte packed = brr[block + 1 + (i >> 1)];
                int nibble = (i & 1) == 0 ? packed >> 4 : packed & 0x0F;
                pcm[outIndex++] = DecodeNibble(nibble, shift, filter, ref p1, ref p2);
            }
        }

        return pcm;
    }

    private static short DecodeNibble(int nibble, int shift, int filter, ref int p1, ref int p2)
    {
        int sample = (nibble << 28) >> 28;
        sample = (sample << shift) >> 1;
        if (shift >= 13)
        {
            sample = (sample >> 25) << 11;
        }

        int older = p2 >> 1;
        if (filter >= 8)
        {
            sample += p1 - older;
            if (filter == 8)
            {
                sample += older >> 4;
                sample += (p1 * -3) >> 6;
            }
            else
            {
                sample += (p1 * -13) >> 7;
                sample += (older * 3) >> 4;
            }
        }
        else if (filter != 0)
        {
            sample += p1 >> 1;
            sample += (-p1) >> 5;
        }

        sample = Math.Clamp(sample, short.MinValue, short.MaxValue);
        sample = (short)(sample * 2);
        p2 = p1;
        p1 = sample;
        return (short)sample;
    }
}
