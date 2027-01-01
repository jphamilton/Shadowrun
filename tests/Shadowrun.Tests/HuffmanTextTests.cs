using System.Security.Cryptography;
using System.Text;
using Shadowrun.Assets;
using Shadowrun.Assets.Text;

namespace Shadowrun.Tests;

public class HuffmanTextTests
{
    private const string KeywordSha256 = "2d1419dea092eb132d7116eeb642d003ef2e3f19fc1ab651d7b521d443f55951";
    private const string LineSha256 = "48abc378190987813e9adf50f6dcef1e36dfd03a232f993627c468acf859a919";
    private const string DisplaySha256 = "0252dc376ed1c2f9e1ae9479653b38324dcb34587a595ea795d82fbb25a6f902";

    [RequiresRomFact]
    public void HuffmanText_UsaKeywords_AreSixtyFourNamedLines()
    {
        byte[] rom = LoadUsaRom();
        HuffmanSymbolTree tree = HuffmanText.ReadTree(rom);
        IReadOnlyList<HuffmanLine> keywords = HuffmanText.ReadDumpLines(rom, tree, HuffmanText.KeywordCount);

        Assert.Equal(HuffmanText.KeywordCount, keywords.Count);
        Assert.Equal(0xE8578, keywords[0].Offset);
        Assert.Equal("Akimi", keywords[0].Text);
        Assert.Equal("Volcano", keywords[63].Text);
        Assert.Equal(KeywordSha256, HashKeywordBytes(keywords));
    }

    [RequiresRomFact]
    public void HuffmanText_UsaDump_HasSixteenHundredEightLines()
    {
        byte[] rom = LoadUsaRom();
        HuffmanSymbolTree tree = HuffmanText.ReadTree(rom);
        IReadOnlyList<HuffmanLine> lines = HuffmanText.ReadDumpLines(rom, tree);

        Assert.Equal(HuffmanText.DumpLineCount, lines.Count);
        Assert.Equal(HuffmanText.MappedLineCount, lines.Count(line => line.Offset < HuffmanText.MappedTextEndOffset));
        Assert.Equal(0xE8765, lines[65].Offset);
        Assert.Equal(string.Empty, lines[65].Text);
        Assert.Equal(0xEFFF9, HuffmanText.ReadLine(rom, 0xEFFEB, tree).EndOffset);
        Assert.Equal(0xF0000, lines[1158].Offset);
        Assert.Equal("Lone Star Agent Number 8492BT", lines[1158].Text);
        Assert.Equal(HuffmanText.MappedTextEndOffset, lines[HuffmanText.MappedLineCount].Offset);
        Assert.Equal(LineSha256, HashLines(lines));
        Assert.Equal(DisplaySha256, HashDisplayLines(lines));
    }

    [RequiresRomFact]
    public void HuffmanText_UsaTree_EndsWherePackedLinesBegin()
    {
        byte[] rom = LoadUsaRom();

        Assert.Equal(0x578, HuffmanText.TreeByteLength(rom));
        Assert.Equal(0xE8578, HuffmanText.TreeRomOffset + HuffmanText.TreeByteLength(rom));
    }

    private static byte[] LoadUsaRom() => UsaRom.LoadLocal();

    private static string HashKeywordBytes(IReadOnlyList<HuffmanLine> keywords)
    {
        using var stream = new MemoryStream();
        foreach (HuffmanLine keyword in keywords)
        {
            stream.Write(Encoding.Latin1.GetBytes(keyword.Text));
            stream.WriteByte((byte)'\n');
        }

        return Convert.ToHexString(SHA256.HashData(stream.ToArray())).ToLowerInvariant();
    }

    private static string HashLines(IReadOnlyList<HuffmanLine> lines)
    {
        using var stream = new MemoryStream();
        for (int i = 0; i < lines.Count; i++)
        {
            stream.Write(Encoding.ASCII.GetBytes($"{i}|{lines[i].Offset:X5}|"));
            stream.Write(Encoding.Latin1.GetBytes(lines[i].Text));
            stream.WriteByte((byte)'\n');
        }

        return Convert.ToHexString(SHA256.HashData(stream.ToArray())).ToLowerInvariant();
    }

    private static string HashDisplayLines(IReadOnlyList<HuffmanLine> lines)
    {
        using var stream = new MemoryStream();
        for (int i = 0; i < lines.Count; i++)
        {
            string row = $"{i,4}    {lines[i].Offset:X5}    {HuffmanText.ToDumpDisplay(lines[i].Text)}\n";
            stream.Write(Encoding.ASCII.GetBytes(row));
        }

        return Convert.ToHexString(SHA256.HashData(stream.ToArray())).ToLowerInvariant();
    }
}
