namespace Shadowrun.Assets.Audio;

internal sealed class LoRomCursor
{
    private readonly byte[] _rom;

    public LoRomCursor(byte[] rom, int cpu)
    {
        _rom = rom;
        Cpu = cpu;
    }

    public int Cpu { get; private set; }

    public byte ReadByte()
    {
        byte value = _rom[Pc(Cpu)];
        Cpu = Add(Cpu, 1);
        return value;
    }

    public ushort ReadWord()
    {
        byte low = ReadByte();
        byte high = ReadByte();
        return (ushort)(low | (high << 8));
    }

    public int ReadLong()
    {
        byte low = ReadByte();
        byte high = ReadByte();
        byte bank = ReadByte();
        return low | (high << 8) | (bank << 16);
    }

    public byte[] ReadBytes(int length)
    {
        var data = new byte[length];
        for (int i = 0; i < length; i++)
        {
            data[i] = ReadByte();
        }

        return data;
    }

    public void Seek(int cpu) => Cpu = cpu;

    public static int Add(int cpu, int count)
    {
        int bank = (cpu >> 16) & 0xFF;
        int address = (cpu & 0xFFFF) + count;
        while (address >= 0x10000)
        {
            address = 0x8000 + (address - 0x10000);
            bank++;
        }

        return (bank << 16) | address;
    }

    public static int Pc(int cpu)
    {
        int bank = (cpu >> 16) & 0x7F;
        int address = cpu & 0xFFFF;
        if (address < 0x8000)
        {
            throw new InvalidDataException($"Sound data address ${cpu:X6} is below $8000.");
        }

        return (bank * 0x8000) + (address & 0x7FFF);
    }
}
