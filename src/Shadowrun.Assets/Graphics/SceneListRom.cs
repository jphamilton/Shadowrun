using Shadowrun.Assets.Compression;

namespace Shadowrun.Assets.Graphics;

public sealed record SceneListStreamRecord(int Bank, int Address, byte[] Data);

public sealed record SceneListCommandRecord(
    byte Opcode,
    int StreamIndex,
    int VramWord = 0,
    int PaletteStart = 0,
    IReadOnlyList<ushort>? Palette = null,
    int Register = 0,
    int Value = 0);

public sealed record SceneListRecord(
    int Bank,
    int Address,
    IReadOnlyList<SceneListCommandRecord> Commands);

public static class SceneListRom
{
    public static SceneListRecord Read(
        ReadOnlySpan<byte> rom,
        int bank,
        int address,
        List<SceneListStreamRecord> streams,
        Dictionary<(int Bank, int Address), int> streamIndex)
    {
        int pc = UsaRom.ToPc(bank, address);
        var commands = new List<SceneListCommandRecord>();
        while (pc < rom.Length)
        {
            byte opcode = rom[pc++];
            switch (opcode)
            {
                case 0x00:
                    commands.Add(new SceneListCommandRecord(opcode, -1));
                    return new SceneListRecord(bank, address, commands);
                case 0x01:
                case 0x06:
                case 0x07:
                case 0x08:
                    commands.Add(new SceneListCommandRecord(opcode, -1));
                    break;
                case 0x02:
                    commands.Add(new SceneListCommandRecord(opcode, -1));
                    pc += 4;
                    break;
                case 0x03:
                    {
                        int vram = SnesPalette.ReadWord(rom, pc);
                        int offset = SnesPalette.ReadWord(rom, pc + 2);
                        int streamBank = rom[pc + 4];
                        int index = EnsureStream(rom, streamBank, offset, streams, streamIndex);
                        commands.Add(new SceneListCommandRecord(opcode, index, vram));
                        pc += 8;
                        break;
                    }
                case 0x04:
                    commands.Add(new SceneListCommandRecord(
                        opcode,
                        -1,
                        PaletteStart: rom[pc + 1],
                        Palette: ReadPalette(
                            rom,
                            rom[pc + 2],
                            SnesPalette.ReadWord(rom, pc + 4),
                            rom[pc])));
                    pc += 6;
                    break;
                case 0x05:
                    commands.Add(new SceneListCommandRecord(
                        opcode,
                        -1,
                        Register: SnesPalette.ReadWord(rom, pc),
                        Value: rom[pc + 2]));
                    pc += 3;
                    break;
                default:
                    throw new InvalidDataException(
                        $"Scene list ${bank:X2}:{address:X4} has unknown command ${opcode:X2}.");
            }
        }

        throw new InvalidDataException($"Scene list ${bank:X2}:{address:X4} is missing an end command.");
    }

    private static ushort[] ReadPalette(ReadOnlySpan<byte> rom, int bank, int address, int count)
    {
        int pc = UsaRom.ToPc(bank, address);
        var colors = new ushort[count];
        for (int i = 0; i < count; i++)
        {
            colors[i] = SnesPalette.ReadWord(rom, pc + i * 2);
        }

        return colors;
    }

    public static int EnsureStream(
        ReadOnlySpan<byte> rom,
        int bank,
        int address,
        List<SceneListStreamRecord> streams,
        Dictionary<(int Bank, int Address), int> streamIndex)
    {
        var key = (bank, address);
        if (streamIndex.TryGetValue(key, out int existing))
        {
            return existing;
        }

        byte[] data = GolombLz.Decompress(rom, UsaRom.ToPc(bank, address));
        int index = streams.Count;
        streams.Add(new SceneListStreamRecord(bank, address, data));
        streamIndex[key] = index;
        return index;
    }
}
