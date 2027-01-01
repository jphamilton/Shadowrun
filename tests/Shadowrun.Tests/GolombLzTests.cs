using System.Security.Cryptography;
using Shadowrun.Assets;
using Shadowrun.Assets.Compression;

namespace Shadowrun.Tests;

public class GolombLzTests
{
    private const int MagicShopOffset = 0x5F163;
    private const int MagicShopDecompressedSize = 0x8D;
    private const int MagicShopEndOffset = 0x5F1E2;
    private const string MagicShopSha256 = "05321e8c1d7322b65da8106c23e2114eedbbab4504b67347e61bdca5cd698d7d";

    public static TheoryData<byte[]> SyntheticPayloads =>
    [
        "A"u8.ToArray(),
        "AA"u8.ToArray(),
        "AAA"u8.ToArray(),
        "AAAA"u8.ToArray(),
        "ABC"u8.ToArray(),
        Enumerable.Range(0, 16).Select(i => (byte)i).ToArray(),
        "abcabcabcabc"u8.ToArray(),
        Enumerable.Repeat((byte)0, 20).ToArray(),
        "hello world hello world"u8.ToArray(),
        Enumerable.Range(0, 300).Select(i => (byte)(i * 17)).ToArray()
    ];

    [Theory]
    [MemberData(nameof(SyntheticPayloads))]
    public void GolombLz_RoundTrip_SyntheticPayloads(byte[] payload)
    {
        byte[] packed = GolombLz.Compress(payload);
        GolombLzBlock unpacked = GolombLz.DecompressBlock(packed);

        Assert.Equal(payload, unpacked.Data);
        Assert.Equal(packed.Length, unpacked.EndOffset);
    }

    [RequiresRomFact]
    public void GolombLz_MagicShopDrawing_MatchesUsaRom()
    {
        byte[] rom = UsaRom.LoadLocal();
        GolombLzBlock drawing = GolombLz.DecompressBlock(rom, MagicShopOffset);

        Assert.Equal(MagicShopDecompressedSize, drawing.Data.Length);
        Assert.Equal(MagicShopEndOffset, drawing.EndOffset);
        Assert.Equal(MagicShopSha256, Convert.ToHexString(SHA256.HashData(drawing.Data)).ToLowerInvariant());

        byte[] recompressed = GolombLz.Compress(drawing.Data);
        GolombLzBlock roundTrip = GolombLz.DecompressBlock(recompressed);
        Assert.Equal(drawing.Data, roundTrip.Data);

        byte[] identityPacked = GolombLz.Compress(GolombLz.Decompress(recompressed));
        Assert.Equal(drawing.Data, GolombLz.Decompress(identityPacked));
    }

    [Fact]
    public void GolombLz_FixedLength_SkipsUnusedLeadingWord()
    {
        byte[] payload = Enumerable.Range(0, 128).Select(i => (byte)i).ToArray();
        byte[] packed = GolombLz.Compress(payload);
        byte[] withDummyHeader = new byte[packed.Length];
        packed.CopyTo(withDummyHeader, 0);
        withDummyHeader[0] = 0x01;
        withDummyHeader[1] = 0x56;

        GolombLzBlock unpacked = GolombLz.DecompressFixed(withDummyHeader, 0, 128);
        Assert.Equal(payload, unpacked.Data);
    }
}
