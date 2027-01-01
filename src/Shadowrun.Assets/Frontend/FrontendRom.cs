using Shadowrun.Assets.Compression;
using Shadowrun.Assets.Graphics;
using Shadowrun.Core.Frontend;

namespace Shadowrun.Assets.Frontend;

public sealed record FrontendMenuTexts(
    string Copyright,
    string StartNewGame,
    string StartSavedGame,
    string Options,
    string ResumeGame1,
    string ResumeGame2,
    string Exit,
    string Stereophonic,
    string Monophonic,
    string ControlTypeA,
    string ControlTypeB,
    string OptionsExit,
    string MusicFull,
    string MusicEvent,
    string MusicOff);

public sealed record FrontendNamedList(string Name, SceneListRecord List);

/// <summary>Stream indices of the pictures the title and start menu unpack outside their scene lists.</summary>
public sealed record FrontendPictureStreams(
    IReadOnlyList<int> CityMaps,
    int LogoTiles,
    int GlowTall,
    int GlowFlat);

public sealed record FrontendCatalogRecord(
    IReadOnlyList<FrontendNamedList> Lists,
    IReadOnlyList<SceneListStreamRecord> Streams,
    IReadOnlyList<string> IntroLines,
    IReadOnlyList<IReadOnlyList<string>> CreditsPages,
    FrontendMenuTexts MenuTexts,
    IReadOnlyList<ushort> IntroMap,
    IReadOnlyList<ushort> CreditsMap,
    FrontendPictureStreams Pictures,
    TitleFireTable Fires);

public static class FrontendRom
{
    public const int Bank = 0x81;
    public const int IntroTextAddress = 0xF58F;
    public const int IntroTextSize = 351;
    public const int IntroTextPackedEnd = 0xF6A0;
    public const int IntroLineCount = 28;
    public const int IntroMapAddress = 0xF776;
    public const int IntroMapWords = 128;
    public const int CreditsAddress = 0xF27E;
    public const int CreditsSize = 638;
    public const int CreditsPackedEnd = 0xF44E;
    public const int CreditsPageCount = 14;
    public const int CreditsMapBank = 0x86;
    public const int CreditsMapAddress = 0xFC24;
    public const int CreditsMapWords = 160;
    public const int MenuBank = 0x81;
    public const int FireCellCount = 49;
    private const int FireTileAddress = 0xE952;
    private const int FireWidthAddress = 0xE9B4;
    private const int FireHeightAddress = 0xEA16;
    private const int FireOffsetXAddress = 0xEA78;
    private const int FireOffsetYAddress = 0xEADA;
    private const int FireFramesAddress = 0xDA9A;
    private const int FireballAddress = 0xDB48;
    private const int EmberAddress = 0xDB9E;
    private const int StandingFireAddress = 0xDC35;

    private static readonly int[] CityMapAddresses = [0xFB76, 0xFC52, 0xFC68, 0xFCB7, 0xFCF9, 0xFE7C];

    public static readonly (string Name, int Bank, int Address)[] Lists =
    [
        ("bootLogo", 0x8A, 0x8000),
        ("bootSecond", 0x89, 0xECA7),
        ("title", 0x81, 0xF6B0),
        ("titlePan", 0x81, 0xF6A0),
        ("titleScroll", 0x81, 0xF6A6),
        ("prologue", 0x81, 0xF729),
        ("intro", 0x81, 0xF760),
        ("startMenu", 0x80, 0xFF62)
    ];

    public static FrontendCatalogRecord Read(ReadOnlySpan<byte> rom)
    {
        var streams = new List<SceneListStreamRecord>();
        var streamIndex = new Dictionary<(int Bank, int Address), int>();
        var lists = new FrontendNamedList[Lists.Length];
        for (int i = 0; i < Lists.Length; i++)
        {
            (string name, int bank, int address) = Lists[i];
            lists[i] = new FrontendNamedList(name, SceneListRom.Read(rom, bank, address, streams, streamIndex));
        }

        SceneListRom.EnsureStream(rom, Bank, IntroMapAddress, streams, streamIndex);
        SceneListRom.EnsureStream(rom, CreditsMapBank, CreditsMapAddress, streams, streamIndex);
        int logoTiles = SceneListRom.EnsureStream(rom, 0x84, 0xDA6A, streams, streamIndex);
        var cityMaps = new int[CityMapAddresses.Length];
        for (int i = 0; i < cityMaps.Length; i++)
        {
            cityMaps[i] = SceneListRom.EnsureStream(rom, Bank, CityMapAddresses[i], streams, streamIndex);
        }

        var pictures = new FrontendPictureStreams(
            cityMaps,
            logoTiles,
            SceneListRom.EnsureStream(rom, 0x87, 0xD715, streams, streamIndex),
            SceneListRom.EnsureStream(rom, 0x84, 0xF7DF, streams, streamIndex));

        byte[] intro = DecompressExact(rom, Bank, IntroTextAddress, IntroTextSize, IntroTextPackedEnd, "prologue text");
        byte[] credits = DecompressExact(rom, Bank, CreditsAddress, CreditsSize, CreditsPackedEnd, "credits");
        IReadOnlyList<string> introLines = ReadIntroLines(intro);
        if (introLines.Count != IntroLineCount)
        {
            throw new InvalidDataException($"Expected {IntroLineCount} prologue lines, found {introLines.Count}.");
        }

        IReadOnlyList<IReadOnlyList<string>> creditsPages = ReadCreditsPages(credits);
        if (creditsPages.Count != CreditsPageCount)
        {
            throw new InvalidDataException($"Expected {CreditsPageCount} credits pages, found {creditsPages.Count}.");
        }

        return new FrontendCatalogRecord(
            lists,
            streams,
            introLines,
            creditsPages,
            ReadMenuTexts(rom),
            ReadMap(rom, Bank, IntroMapAddress, IntroMapWords, "prologue character map"),
            ReadMap(rom, CreditsMapBank, CreditsMapAddress, CreditsMapWords, "credits character map"),
            pictures,
            ReadFires(rom));
    }

    private static TitleFireTable ReadFires(ReadOnlySpan<byte> rom)
    {
        var cells = new TitleFireCell[FireCellCount];
        for (int i = 0; i < cells.Length; i++)
        {
            cells[i] = new TitleFireCell(
                ReadSigned(rom, FireTileAddress + i * 2),
                ReadSigned(rom, FireWidthAddress + i * 2),
                ReadSigned(rom, FireHeightAddress + i * 2),
                ReadSigned(rom, FireOffsetXAddress + i * 2),
                ReadSigned(rom, FireOffsetYAddress + i * 2));
        }

        var frames = new int[(FireballAddress - FireFramesAddress) / 2];
        for (int i = 0; i < frames.Length; i++)
        {
            frames[i] = ReadSigned(rom, FireFramesAddress + i * 2);
        }

        return new TitleFireTable(
            cells,
            frames,
            ReadFireSpawns(rom, StandingFireAddress),
            ReadFireSpawns(rom, FireballAddress),
            ReadFireSpawns(rom, EmberAddress));
    }

    private static TitleFireSpawn[] ReadFireSpawns(ReadOnlySpan<byte> rom, int address)
    {
        var spawns = new List<TitleFireSpawn>();
        while (ReadSigned(rom, address) >= 0)
        {
            spawns.Add(new TitleFireSpawn(
                ReadSigned(rom, address),
                ReadSigned(rom, address + 2),
                ReadSigned(rom, address + 4)));
            address += 6;
        }

        return [.. spawns];
    }

    private static int ReadSigned(ReadOnlySpan<byte> rom, int address) =>
        (short)SnesPalette.ReadWord(rom, UsaRom.ToPc(Bank, address));

    private static byte[] DecompressExact(
        ReadOnlySpan<byte> rom,
        int bank,
        int address,
        int expectedSize,
        int expectedEnd,
        string name)
    {
        GolombLzBlock block = GolombLz.DecompressBlock(rom, UsaRom.ToPc(bank, address));
        int packedEnd = 0x8000 + ((block.EndOffset - UsaRom.ToPc(bank, 0x8000)) & 0x7FFF);
        if (block.Data.Length != expectedSize || packedEnd != expectedEnd)
        {
            throw new InvalidDataException(
                $"{name} unpacked to {block.Data.Length} bytes ending at ${packedEnd:X4}, expected {expectedSize} bytes ending at ${expectedEnd:X4}.");
        }

        return block.Data;
    }

    private static IReadOnlyList<string> ReadIntroLines(ReadOnlySpan<byte> data)
    {
        var lines = new List<string>();
        int at = 0;
        while (at < data.Length)
        {
            if (data[at] == 0)
            {
                return lines;
            }

            int end = at;
            while (end < data.Length && data[end] != 0)
            {
                end++;
            }

            if (end >= data.Length)
            {
                throw new InvalidDataException("Prologue text is missing a line terminator.");
            }

            lines.Add(ReadAscii(data[at..end]));
            at = end + 1;
        }

        throw new InvalidDataException("Prologue text is missing its end marker.");
    }

    private static IReadOnlyList<IReadOnlyList<string>> ReadCreditsPages(ReadOnlySpan<byte> data)
    {
        var pages = new List<IReadOnlyList<string>>();
        int at = 0;
        while (at < data.Length)
        {
            int count = data[at++];
            if (count == 0)
            {
                return pages;
            }

            var page = new string[count];
            for (int line = 0; line < count; line++)
            {
                int end = at;
                while (end < data.Length && data[end] != 0)
                {
                    end++;
                }

                if (end >= data.Length)
                {
                    throw new InvalidDataException("Credits text is missing a line terminator.");
                }

                page[line] = ReadAscii(data[at..end]);
                at = end + 1;
            }

            pages.Add(page);
        }

        throw new InvalidDataException("Credits text is missing its end marker.");
    }

    private static FrontendMenuTexts ReadMenuTexts(ReadOnlySpan<byte> rom) =>
        new(
            ReadMenuText(rom, 0xD53F),
            ReadMenuText(rom, 0xE373),
            ReadMenuText(rom, 0xE382),
            ReadMenuText(rom, 0xE393),
            ReadMenuText(rom, 0xE3E6),
            ReadMenuText(rom, 0xE3F4),
            ReadMenuText(rom, 0xE402),
            ReadMenuText(rom, 0xE462),
            ReadMenuText(rom, 0xE46F),
            ReadMenuText(rom, 0xE47A),
            ReadMenuText(rom, 0xE489),
            ReadMenuText(rom, 0xE498),
            ReadMenuText(rom, 0xE49D),
            ReadMenuText(rom, 0xE4AD),
            ReadMenuText(rom, 0xE4BE));

    private static string ReadMenuText(ReadOnlySpan<byte> rom, int address)
    {
        int pc = UsaRom.ToPc(MenuBank, address);
        int end = pc;
        while (end < rom.Length && rom[end] != 0)
        {
            end++;
        }

        if (end >= rom.Length)
        {
            throw new InvalidDataException($"Menu text ${MenuBank:X2}:{address:X4} is missing its terminator.");
        }

        return ReadAscii(rom[pc..end]);
    }

    private static ushort[] ReadMap(ReadOnlySpan<byte> rom, int bank, int address, int words, string name)
    {
        byte[] data = GolombLz.Decompress(rom, UsaRom.ToPc(bank, address));
        if (data.Length != words * 2)
        {
            throw new InvalidDataException($"{name} unpacked to {data.Length} bytes, expected {words * 2}.");
        }

        var map = new ushort[words];
        for (int i = 0; i < words; i++)
        {
            map[i] = SnesPalette.ReadWord(data, i * 2);
        }

        return map;
    }

    private static string ReadAscii(ReadOnlySpan<byte> data)
    {
        var chars = new char[data.Length];
        for (int i = 0; i < data.Length; i++)
        {
            if (data[i] < 0x20 || data[i] > 0x7E)
            {
                throw new InvalidDataException($"Frontend text contains non-ASCII byte ${data[i]:X2}.");
            }

            chars[i] = (char)data[i];
        }

        return new string(chars);
    }
}
