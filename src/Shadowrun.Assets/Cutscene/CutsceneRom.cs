using Shadowrun.Assets.Compression;

namespace Shadowrun.Assets.Cutscene;

public sealed record CutsceneStreamRecord(int Bank, int Address, byte[] Data);

public sealed record CutsceneCommandRecord(
    byte Opcode,
    int StreamIndex,
    int VramWord,
    int PaletteStart,
    IReadOnlyList<ushort> Palette);

public sealed record CutsceneSceneRecord(
    int Index,
    int ListAddress,
    int HoldFrames,
    int EndFrames,
    IReadOnlyList<CutsceneCommandRecord> Commands);

public sealed record CutsceneCatalogRecord(
    IReadOnlyList<CutsceneSceneRecord> Scenes,
    IReadOnlyList<CutsceneStreamRecord> Streams);

public static class CutsceneRom
{
    public const int Bank = 0x81;
    public const int TableAddress = 0xF44E;
    public const int SceneCount = 6;
    public const int FirstListAddress = 0xF45A;
    public const int HoldFramesAddress = 0xD3B8;
    public const int EndFramesAddress = 0xD3C4;

    public static CutsceneCatalogRecord Read(ReadOnlySpan<byte> rom)
    {
        int table = UsaRom.ToPc(Bank, TableAddress);
        var scenes = new CutsceneSceneRecord[SceneCount];
        var streams = new List<CutsceneStreamRecord>();
        var streamIndex = new Dictionary<(int Bank, int Address), int>();

        for (int scene = 0; scene < SceneCount; scene++)
        {
            int listAddress = rom[table + scene * 2] | (rom[table + scene * 2 + 1] << 8);
            scenes[scene] = ReadList(rom, scene, listAddress, streams, streamIndex);
        }

        if (scenes[0].ListAddress != FirstListAddress)
        {
            throw new InvalidDataException(
                $"USA cutscene table must start at ${FirstListAddress:X4}, found ${scenes[0].ListAddress:X4}.");
        }

        return new CutsceneCatalogRecord(scenes, streams);
    }

    private static CutsceneSceneRecord ReadList(
        ReadOnlySpan<byte> rom,
        int scene,
        int listAddress,
        List<CutsceneStreamRecord> streams,
        Dictionary<(int Bank, int Address), int> streamIndex)
    {
        int pc = UsaRom.ToPc(Bank, listAddress);
        var commands = new List<CutsceneCommandRecord>();
        while (pc < rom.Length)
        {
            byte opcode = rom[pc++];
            switch (opcode)
            {
                case 0x00:
                    commands.Add(Empty(opcode));
                    return new CutsceneSceneRecord(
                        scene,
                        listAddress,
                        ReadWord(rom, HoldFramesAddress, scene),
                        ReadWord(rom, EndFramesAddress, scene),
                        commands);
                case 0x01:
                case 0x06:
                case 0x07:
                case 0x08:
                    commands.Add(Empty(opcode));
                    break;
                case 0x02:
                    commands.Add(Empty(opcode));
                    pc += 4;
                    break;
                case 0x03:
                    {
                        int vram = rom[pc] | (rom[pc + 1] << 8);
                        int offset = rom[pc + 2] | (rom[pc + 3] << 8);
                        int bank = rom[pc + 4];
                        int index = EnsureStream(rom, bank, offset, streams, streamIndex);
                        commands.Add(new CutsceneCommandRecord(opcode, index, vram, 0, []));
                        pc += 8;
                        break;
                    }
                case 0x04:
                    {
                        int packed = rom[pc] | (rom[pc + 1] << 8);
                        int count = packed & 0xFF;
                        int start = packed >> 8;
                        int bank = rom[pc + 2] | (rom[pc + 3] << 8);
                        int offset = rom[pc + 4] | (rom[pc + 5] << 8);
                        commands.Add(new CutsceneCommandRecord(
                            opcode,
                            -1,
                            0,
                            start,
                            ReadPalette(rom, bank & 0xFF, offset, count)));
                        pc += 6;
                        break;
                    }
                case 0x05:
                    commands.Add(Empty(opcode));
                    pc += 3;
                    break;
                default:
                    throw new InvalidDataException($"Cutscene {scene} has unknown command ${opcode:X2}.");
            }
        }

        throw new InvalidDataException($"Cutscene {scene} list is missing an end command.");
    }

    private static CutsceneCommandRecord Empty(byte opcode) =>
        new(opcode, -1, 0, 0, []);

    private static int ReadWord(ReadOnlySpan<byte> rom, int address, int scene)
    {
        int pc = UsaRom.ToPc(Bank, address) + scene * 2;
        return rom[pc] | (rom[pc + 1] << 8);
    }

    private static ushort[] ReadPalette(ReadOnlySpan<byte> rom, int bank, int address, int count)
    {
        int pc = UsaRom.ToPc(bank, address);
        var colors = new ushort[count];
        for (int i = 0; i < count; i++)
        {
            colors[i] = (ushort)(rom[pc + i * 2] | (rom[pc + i * 2 + 1] << 8));
        }

        return colors;
    }

    private static int EnsureStream(
        ReadOnlySpan<byte> rom,
        int bank,
        int address,
        List<CutsceneStreamRecord> streams,
        Dictionary<(int Bank, int Address), int> streamIndex)
    {
        var key = (bank, address);
        if (streamIndex.TryGetValue(key, out int existing))
        {
            return existing;
        }

        byte[] data = GolombLz.Decompress(rom, UsaRom.ToPc(bank, address));
        int index = streams.Count;
        streams.Add(new CutsceneStreamRecord(bank, address, data));
        streamIndex[key] = index;
        return index;
    }
}
