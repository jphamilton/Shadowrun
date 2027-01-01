namespace Shadowrun.Assets.World;

public static class LocationRom
{
    public const int EntryCount = 498;
    public const int EntryBytes = 9;
    public const int TableBank = 0x8D;
    public const int TableAddress = 0x92AF;
    public const int HeaderBank = 0x99;
    public const int HeaderBankHigh = 0x9A;
    public const int ActorTableBank = 0x8D;
    public const int ActorTableAddress = 0xB031;
    public const int ActorBytes = 7;
    public const int NewGameIndex = 3;
    public const int MagicShopIndex = 79;
    public const int MorgueDoorIndex = 31;
    public const int MagicShopStreetIndex = 78;
    public const int EmptyHeader = 0xFFFF;
    public const int CoordinateMask = 0x7FF;
    public const int FlagShift = 11;
    public const int FlagBits = 5;

    public static LocationCatalog Read(ReadOnlySpan<byte> rom)
    {
        var headers = new List<LocationHeader>();
        var headerIndex = new Dictionary<(int Bank, int Address), int>();
        ReadBank(rom, HeaderBank, headers, headerIndex);
        ReadBank(rom, HeaderBankHigh, headers, headerIndex);

        int tablePc = UsaRom.ToPc(TableBank, TableAddress);
        var entries = new LocationEntry[EntryCount];
        for (int index = 0; index < EntryCount; index++)
        {
            int pc = tablePc + index * EntryBytes;
            ushort word = ReadWord(rom, pc);
            byte facing = rom[pc + 2];
            int x = ReadWord(rom, pc + 3);
            int y = ReadWord(rom, pc + 5);
            int z = ReadWord(rom, pc + 7);
            int? header = null;
            if (word != EmptyHeader)
            {
                int bank = HeaderBank + ((word & 0x8000) != 0 ? 1 : 0);
                int address = word | 0x8000;
                if (!headerIndex.TryGetValue((bank, address), out int found))
                {
                    throw new InvalidDataException($"Location {index} header ${bank:X2}:{address:X4} is not in the header runs.");
                }

                header = found;
            }

            entries[index] = new LocationEntry(index, header, facing, x, y, z);
        }

        return new LocationCatalog(entries, headers);
    }

    public static LocationHeader HeaderFor(LocationCatalog catalog, int locationId)
    {
        if ((uint)locationId >= (uint)catalog.Entries.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(locationId), locationId, "Location index is outside the table.");
        }

        LocationEntry entry = catalog.Entries[locationId];
        if (entry.HeaderIndex is not int headerIndex)
        {
            throw new InvalidDataException($"Location {locationId} has no room header.");
        }

        return catalog.Headers[headerIndex];
    }

    private static void ReadBank(
        ReadOnlySpan<byte> rom,
        int bank,
        List<LocationHeader> headers,
        Dictionary<(int Bank, int Address), int> headerIndex)
    {
        int address = 0x8000;
        int bankEnd = 0x8000 + (bank == HeaderBank ? 0x45D8 : 0x2D64);
        while (address < bankEnd)
        {
            int start = address;
            LocationHeader header = ReadHeader(rom, bank, ref address, headers.Count);
            headerIndex[(bank, start)] = header.Index;
            headers.Add(header);
        }

        if (address != bankEnd)
        {
            throw new InvalidDataException($"Location headers in bank ${bank:X2} ended at ${address:X4}, expected ${bankEnd:X4}.");
        }
    }

    private static LocationHeader ReadHeader(ReadOnlySpan<byte> rom, int bank, ref int address, int index)
    {
        int pc = UsaRom.ToPc(bank, address);
        byte drawing = rom[pc];
        byte music = rom[pc + 1];
        ushort cameraPointer = ReadWord(rom, pc + 2);
        int actorCount = rom[pc + 4];
        int cursor = pc + 5;
        var actors = new LocationActor[actorCount];
        for (int i = 0; i < actorCount; i++)
        {
            ushort xWord = ReadWord(rom, cursor);
            ushort yWord = ReadWord(rom, cursor + 2);
            ushort actorOffset = ReadWord(rom, cursor + 4);
            if (actorOffset % ActorBytes != 0)
            {
                throw new InvalidDataException($"Actor offset {actorOffset} is not a multiple of {ActorBytes}.");
            }

            int flags = (xWord >> FlagShift) | ((yWord >> FlagShift) << FlagBits);
            actors[i] = new LocationActor(xWord & CoordinateMask, yWord & CoordinateMask, flags, actorOffset / ActorBytes);
            cursor += 6;
        }

        LocationBox[] collision = ReadBoxes(rom, ref cursor);
        LocationScript[] scripts = ReadScripts(rom, ref cursor);
        LocationExit[] exits = ReadExits(rom, ref cursor);
        LocationPoint[] points = ReadPoints(rom, ref cursor);
        LocationSight[] sight = ReadSight(rom, ref cursor);

        int afterLists = 0x8000 + (cursor - UsaRom.ToPc(bank, 0x8000));
        if (afterLists != cameraPointer)
        {
            throw new InvalidDataException(
                $"Location header ${bank:X2}:{address:X4} camera pointer ${cameraPointer:X4} does not follow the lists.");
        }

        LocationCamera? camera = null;
        ushort firstCamera = ReadWord(rom, cursor);
        if (firstCamera != EmptyHeader)
        {
            camera = new LocationCamera(
                firstCamera,
                ReadWord(rom, cursor + 2),
                ReadWord(rom, cursor + 4),
                ReadWord(rom, cursor + 6));
            cursor += 8;
        }

        if (ReadWord(rom, cursor) != EmptyHeader)
        {
            throw new InvalidDataException($"Location header ${bank:X2}:{address:X4} is missing its terminator.");
        }

        cursor += 2;
        address = 0x8000 + (cursor - UsaRom.ToPc(bank, 0x8000));
        return new LocationHeader(index, drawing, music, actors, collision, scripts, exits, points, sight, camera);
    }

    private static LocationBox[] ReadBoxes(ReadOnlySpan<byte> rom, ref int cursor)
    {
        int count = rom[cursor++];
        var boxes = new LocationBox[count];
        for (int i = 0; i < count; i++)
        {
            boxes[i] = ReadBox(rom, ref cursor);
        }

        return boxes;
    }

    private static LocationScript[] ReadScripts(ReadOnlySpan<byte> rom, ref int cursor)
    {
        int count = rom[cursor++];
        var scripts = new LocationScript[count];
        for (int i = 0; i < count; i++)
        {
            LocationBox box = ReadBox(rom, ref cursor);
            scripts[i] = new LocationScript(box, ReadWord(rom, cursor));
            cursor += 2;
        }

        return scripts;
    }

    private static LocationExit[] ReadExits(ReadOnlySpan<byte> rom, ref int cursor)
    {
        int count = rom[cursor++];
        var exits = new LocationExit[count];
        for (int i = 0; i < count; i++)
        {
            LocationBox box = ReadBox(rom, ref cursor);
            exits[i] = new LocationExit(box, ReadWord(rom, cursor));
            cursor += 2;
        }

        return exits;
    }

    private static LocationPoint[] ReadPoints(ReadOnlySpan<byte> rom, ref int cursor)
    {
        int count = rom[cursor++];
        var points = new LocationPoint[count];
        for (int i = 0; i < count; i++)
        {
            points[i] = new LocationPoint(ReadWord(rom, cursor), ReadWord(rom, cursor + 2), ReadWord(rom, cursor + 4));
            cursor += 6;
        }

        return points;
    }

    private static LocationSight[] ReadSight(ReadOnlySpan<byte> rom, ref int cursor)
    {
        int count = rom[cursor++];
        var sight = new LocationSight[count];
        for (int i = 0; i < count; i++)
        {
            sight[i] = new LocationSight(
                ReadWord(rom, cursor),
                ReadWord(rom, cursor + 2),
                ReadWord(rom, cursor + 4),
                ReadWord(rom, cursor + 6),
                ReadWord(rom, cursor + 8),
                ReadWord(rom, cursor + 10));
            cursor += 12;
        }

        return sight;
    }

    private static LocationBox ReadBox(ReadOnlySpan<byte> rom, ref int cursor)
    {
        var box = new LocationBox(
            ReadWord(rom, cursor),
            ReadWord(rom, cursor + 2),
            ReadWord(rom, cursor + 4),
            ReadWord(rom, cursor + 6),
            ReadWord(rom, cursor + 8),
            ReadWord(rom, cursor + 10));
        cursor += 12;
        return box;
    }

    private static ushort ReadWord(ReadOnlySpan<byte> rom, int offset) =>
        (ushort)(rom[offset] | (rom[offset + 1] << 8));
}
