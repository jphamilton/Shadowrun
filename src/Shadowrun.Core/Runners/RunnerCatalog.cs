namespace Shadowrun.Core.Runners;

public static class RunnerCatalog
{
    public const int Count = 13;

    public static readonly ushort[] ObjectNumbers =
    [
        0x08B2, 0x0A4F, 0x0D2E, 0x1458, 0x079A, 0x089D, 0x1B6D,
        0x0B52, 0x15D2, 0x0BA6, 0x078C, 0x0B3D, 0x098B
    ];

    /// <summary>Portrait of each runner's status sheet, by conversation dialog.</summary>
    public static readonly int[] PortraitDialogs =
        [0x4B, 0x79, 0x70, 0x75, 0x6A, 0x66, 0x64, 0x72, 0x7B, 0x6D, 0x6B, 0x76, 0x67];

    /// <summary>Text line of each runner's personal name.</summary>
    public static readonly int[] NameLines =
        [997, 1329, 1327, 36, 1324, 1, 0, 27, 55, 1326, 1325, 1328, 999];

    public static readonly bool[] HasDatajack =
        [true, false, true, false, false, false, false, false, true, false, true, false, false];

    // Index 0 is Jake, whose record grows in play and lives on his own object.
    private static readonly RunnerRecord[] Records =
    [
        RunnerRecord.FromBytes([0, 0, 0, 0, 0, 30, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]),
        RunnerRecord.FromBytes([6, 8, 4, 5, 1, 60, 4, 0, 0, 0, 0, 2, 5, 3, 0, 4, 0, 0]),
        RunnerRecord.FromBytes([3, 0, 3, 2, 1, 30, 2, 0, 1, 3, 0, 0, 0, 0, 0, 0, 0, 0]),
        RunnerRecord.FromBytes([6, 0, 5, 2, 2, 60, 8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]),
        RunnerRecord.FromBytes([7, 0, 5, 1, 1, 70, 8, 0, 5, 0, 0, 0, 0, 0, 0, 0, 0, 0]),
        RunnerRecord.FromBytes([5, 0, 5, 4, 1, 50, 10, 6, 6, 0, 0, 0, 0, 0, 0, 0, 0, 0]),
        RunnerRecord.FromBytes([7, 20, 1, 1, 6, 70, 0, 0, 0, 0, 4, 3, 5, 4, 5, 2, 4, 3]),
        RunnerRecord.FromBytes([5, 17, 1, 7, 7, 50, 0, 0, 0, 0, 1, 3, 4, 6, 2, 0, 5, 0]),
        RunnerRecord.FromBytes([10, 0, 4, 4, 2, 100, 4, 0, 0, 6, 0, 0, 0, 0, 0, 0, 0, 0]),
        RunnerRecord.FromBytes([3, 4, 3, 2, 3, 30, 1, 0, 1, 0, 1, 2, 2, 2, 0, 1, 0, 0]),
        RunnerRecord.FromBytes([3, 0, 4, 2, 4, 30, 1, 0, 1, 3, 0, 0, 0, 0, 0, 0, 0, 0]),
        RunnerRecord.FromBytes([4, 0, 4, 1, 1, 40, 4, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0]),
        RunnerRecord.FromBytes([3, 5, 4, 1, 1, 30, 0, 0, 0, 0, 3, 1, 3, 1, 5, 1, 3, 0])
    ];

    public static RunnerRecord Record(int runner, Jake jake) =>
        runner == 0 ? RunnerRecord.FromJake(jake) : Records[runner];

    public static int IndexOf(ushort objectNumber)
    {
        for (int i = 0; i < ObjectNumbers.Length; i++)
        {
            if (ObjectNumbers[i] == objectNumber)
            {
                return i;
            }
        }

        return -1;
    }

    public static byte MaxHealth(int runner) => Records[runner].MaxHealth;

    public static byte MagicPointMaximum(int runner, byte jakeMagic) =>
        (byte)((runner == 0 ? jakeMagic : Records[runner].Magic) * Jake.MagicPointsPerMagic);
}
