namespace Shadowrun.Assets.Text;

public static class TextNumberRom
{
    public const int Count = 612;
    public const int Bank = 0x80;
    public const int Address = 0xD980;

    public static string[] ReadAll(ReadOnlySpan<byte> rom, HuffmanSymbolTree tree)
    {
        int table = UsaRom.ToPc(Bank, Address);
        var texts = new string[Count];
        for (int index = 0; index < Count; index++)
        {
            ushort pointer = (ushort)(rom[table + index * 2] | (rom[table + index * 2 + 1] << 8));
            texts[index] = HuffmanText.ReadLineAtPointer(rom, pointer, tree).Text;
        }

        return texts;
    }
}
