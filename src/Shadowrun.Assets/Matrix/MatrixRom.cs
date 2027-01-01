using System.Text;
using Shadowrun.Assets.Compression;
using Shadowrun.Assets.Graphics;
using Shadowrun.Core.Matrix;

namespace Shadowrun.Assets.Matrix;

public sealed record MatrixMapRecord(int System, int StartColumn, int StartRow, ushort[] Tiles, byte[] Palettes);

public sealed record MatrixCatalogRecord(
    IReadOnlyList<MatrixMapRecord> Systems,
    IReadOnlyList<string> Texts,
    IReadOnlyList<int> LoginTexts,
    ushort[] CharacterMap,
    ushort[] FarMap,
    SceneListRecord Scene,
    IReadOnlyList<SceneListStreamRecord> SceneStreams)
{
    public MatrixCatalog ToCatalog() => new(
        Systems.Select(map => new MatrixSystemMap(
            map.System,
            map.StartColumn,
            map.StartRow,
            map.Tiles,
            map.Palettes)).ToArray(),
        Texts,
        LoginTexts);
}

public static class MatrixRom
{
    public const int SystemCount = MatrixCatalog.SystemCount;

    /// <summary>The systems packed together. The last system, the AI computer, has a stream of its own.</summary>
    public const int PackedSystemCount = SystemCount - 1;
    public const int MapSize = 32;
    public const int MapBytes = MapSize * MapSize * 2;
    public const int MapsSize = PackedSystemCount * MapBytes;
    public const int TextCount = 22;
    public const int LoginCount = 6;
    public const int TileMask = 0x3FF;
    private const byte WaitCommand = 5;
    public const int StartTile = 0x59;
    public const int MapsBank = 0x89;
    public const int MapsAddress = 0xE1CF;
    public const int MapsPc = 0x4E1CF;
    public const string MapsSha256 = "9cf6b77cd305ec853a5a5b79cf881160f24797cf73b2c6706d094469a41fa031";
    public const int TextsBank = 0x81;
    public const int TextsAddress = 0xC4F6;
    public const int TextsEndAddress = 0xCD6F;
    public const int LoginPointersAddress = 0xC4D2;
    public const int CharacterMapBank = 0x86;
    public const int CharacterMapAddress = 0xFC24;
    public const int CharacterMapWords = 160;
    public const int FarMapAddress = 0xEC9C;
    public const int LastMapAddress = 0xEBCC;
    public const int SceneBank = 0x81;
    public const int SceneAddress = 0xCD6F;
    public const int FarMapWords = MapSize * MapSize;

    public static MatrixCatalogRecord Read(ReadOnlySpan<byte> rom)
    {
        int mapsPc = UsaRom.ToPc(MapsBank, MapsAddress);
        if (mapsPc != MapsPc)
        {
            throw new InvalidDataException($"Matrix maps are at PC 0x{mapsPc:X}, expected 0x{MapsPc:X}.");
        }

        GolombLzBlock maps = GolombLz.DecompressBlock(rom, mapsPc);
        if (maps.Data.Length != MapsSize)
        {
            throw new InvalidDataException($"Matrix maps decompressed to {maps.Data.Length} bytes, expected {MapsSize}.");
        }

        var systems = new MatrixMapRecord[SystemCount];
        for (int system = 0; system < PackedSystemCount; system++)
        {
            systems[system] = ReadMap(maps.Data.AsSpan(system * MapBytes, MapBytes), system);
        }

        byte[] lastMap = GolombLz.Decompress(rom, UsaRom.ToPc(MapsBank, LastMapAddress));
        if (lastMap.Length != MapBytes)
        {
            throw new InvalidDataException($"The last Matrix map unpacked to {lastMap.Length} bytes, expected {MapBytes}.");
        }

        systems[PackedSystemCount] = ReadMap(lastMap, PackedSystemCount);

        var streams = new List<SceneListStreamRecord>();
        var streamIndex = new Dictionary<(int Bank, int Address), int>();
        SceneListRecord scene = SceneListRom.Read(rom, SceneBank, SceneAddress, streams, streamIndex);

        return new MatrixCatalogRecord(
            systems,
            ReadTexts(rom),
            ReadLogins(rom),
            ReadWords(rom, CharacterMapBank, CharacterMapAddress, CharacterMapWords, "Matrix character map"),
            ReadWords(rom, MapsBank, FarMapAddress, FarMapWords, "Matrix far map"),
            scene,
            streams);
    }

    public static byte[] DecompressMaps(ReadOnlySpan<byte> rom) =>
        GolombLz.Decompress(rom, UsaRom.ToPc(MapsBank, MapsAddress));

    private static MatrixMapRecord ReadMap(ReadOnlySpan<byte> map, int system)
    {
        var tiles = new ushort[MapSize * MapSize];
        var palettes = new byte[tiles.Length];
        int startColumn = -1;
        int startRow = -1;
        for (int index = 0; index < tiles.Length; index++)
        {
            ushort word = SnesPalette.ReadWord(map, index * 2);
            ushort tile = (ushort)(word & TileMask);
            palettes[index] = (byte)(word >> 10 & 7);
            tiles[index] = tile;
            if (tile == StartTile && startColumn < 0)
            {
                startColumn = index % MapSize;
                startRow = index / MapSize;
            }
        }

        if (startColumn < 0)
        {
            throw new InvalidDataException($"Matrix system {system} has no persona start tile.");
        }

        return new MatrixMapRecord(system, startColumn, startRow, tiles, palettes);
    }

    private static ushort[] ReadWords(
        ReadOnlySpan<byte> rom,
        int bank,
        int address,
        int words,
        string name)
    {
        byte[] data = GolombLz.Decompress(rom, UsaRom.ToPc(bank, address));
        if (data.Length != words * 2)
        {
            throw new InvalidDataException($"{name} unpacked to {data.Length} bytes, expected {words * 2}.");
        }

        var tiles = new ushort[words];
        for (int i = 0; i < words; i++)
        {
            tiles[i] = SnesPalette.ReadWord(data, i * 2);
        }

        return tiles;
    }

    private static string[] ReadTexts(ReadOnlySpan<byte> rom)
    {
        int at = UsaRom.ToPc(TextsBank, TextsAddress);
        int end = UsaRom.ToPc(TextsBank, TextsEndAddress);
        var texts = new List<string>(TextCount);
        while (at < end)
        {
            texts.Add(ReadText(rom, ref at, end));
        }

        if (texts.Count != TextCount || at != end)
        {
            throw new InvalidDataException($"Expected {TextCount} Matrix texts ending at 0x{end:X}, found {texts.Count} ending at 0x{at:X}.");
        }

        return [.. texts];
    }

    private static string ReadText(ReadOnlySpan<byte> rom, ref int at, int end)
    {
        var text = new StringBuilder();
        while (at < end && rom[at] != 0)
        {
            byte code = rom[at++];
            if (code is > 6 and < 0x20)
            {
                throw new InvalidDataException($"Unsupported Matrix text command ${code:X2}.");
            }

            text.Append((char)code);
            if (code == WaitCommand)
            {
                text.Append((char)rom[at++]);
            }
        }

        if (at >= end || rom[at] != 0)
        {
            throw new InvalidDataException("Matrix text is missing its terminator.");
        }

        at++;
        return text.ToString();
    }

    private static int[] ReadLogins(ReadOnlySpan<byte> rom)
    {
        var logins = new int[LoginCount];
        int textsPc = UsaRom.ToPc(TextsBank, TextsAddress);
        int endPc = UsaRom.ToPc(TextsBank, TextsEndAddress);
        var starts = new List<int>();
        int at = textsPc;
        while (at < endPc)
        {
            starts.Add(at);
            while (at < endPc && rom[at] != 0)
            {
                at += rom[at] == 5 ? 2 : 1;
            }

            at++;
        }

        for (int list = 0; list < LoginCount; list++)
        {
            ushort pointer = SnesPalette.ReadWord(rom, UsaRom.ToPc(TextsBank, LoginPointersAddress) + list * 2);
            int listPc = UsaRom.ToPc(TextsBank, pointer);
            if (rom[listPc] != 1)
            {
                throw new InvalidDataException($"Matrix login list {list} does not hold one text.");
            }

            ushort textAddress = SnesPalette.ReadWord(rom, listPc + 1);
            int textPc = UsaRom.ToPc(rom[listPc + 3], textAddress);
            int index = starts.IndexOf(textPc);
            if (index < 0)
            {
                throw new InvalidDataException($"Matrix login list {list} does not name a Matrix text.");
            }

            logins[list] = index;
        }

        return logins;
    }
}
