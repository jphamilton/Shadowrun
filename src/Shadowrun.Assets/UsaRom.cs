namespace Shadowrun.Assets;

public static class UsaRom
{
    public const string FileName = "Shadowrun (USA).sfc";
    public const int ExpectedSize = 1_048_576;

    public static string FindPath(string? startDirectory = null)
    {
        if (TryFindPath(out string path, startDirectory))
        {
            return path;
        }

        throw new FileNotFoundException(
            $"Local USA ROM is required for extraction: rom/{FileName}");
    }

    public static bool TryFindPath(out string path, string? startDirectory = null)
    {
        DirectoryInfo? directory = new(startDirectory ?? AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "rom", FileName);
            if (File.Exists(candidate))
            {
                path = candidate;
                return true;
            }

            directory = directory.Parent;
        }

        path = string.Empty;
        return false;
    }

    public static byte[] Load(string path)
    {
        byte[] rom = File.ReadAllBytes(path);
        if (rom.Length != ExpectedSize)
        {
            throw new InvalidDataException(
                $"USA ROM must be {ExpectedSize} bytes, found {rom.Length}.");
        }

        return rom;
    }

    public static byte[] LoadLocal(string? startDirectory = null) => Load(FindPath(startDirectory));

    public static int ToPc(int bank, int address)
    {
        if (address < 0x8000)
        {
            throw new ArgumentOutOfRangeException(nameof(address), address, "LoROM data addresses start at $8000.");
        }

        return ((bank & 0x7F) * 0x8000) + (address & 0x7FFF);
    }
}
