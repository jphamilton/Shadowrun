namespace Shadowrun.Assets.Audio;

public static class SoundRom
{
    public const int GameSet = 0;
    public const int TitleSet = 3;
    public const int DirectoryPointerBank = 0x8B;
    public const int DirectoryPointerAddress = 0xFFFA;
    public const int EffectTableBank = 0x80;
    public const int EffectTableAddress = 0xC483;
    public const int EffectCount = 54;
    public const int DialogMusicBank = 0x80;
    public const int DialogMusicAddress = 0x946D;
    public const int MorgueMusic = 7;
    public const int FightMusic = 6;
    public const int MatrixMusic = 8;
    public const int FightStartEffectOffset = 0x32;
    public const int BrrBlockBytes = 9;
    public const int SoundBytes = 16;
    public const int VibratoBytes = 6;
    public const int NoteTableBytes = 24;
    public const int EchoBytes = 14;
    public const int SongHeaderSounds = 0x2B;

    public static SoundCatalogRecord Read(byte[] rom)
    {
        var samples = new List<SoundSampleRecord>();
        var sets = new[]
        {
            ReadSet(rom, GameSet, samples),
            ReadSet(rom, TitleSet, samples)
        };
        return new SoundCatalogRecord(samples, sets, ReadEffects(rom), ReadDialogMusic(rom));
    }

    public static byte[] PackSamples(IReadOnlyList<SoundSampleRecord> samples)
    {
        int length = samples.Sum(sample => sample.Brr.Length);
        var packed = new byte[length];
        int offset = 0;
        foreach (SoundSampleRecord sample in samples)
        {
            Buffer.BlockCopy(sample.Brr, 0, packed, offset, sample.Brr.Length);
            offset += sample.Brr.Length;
        }

        return packed;
    }

    private static SoundSetRecord ReadSet(byte[] rom, int set, List<SoundSampleRecord> samples)
    {
        int directory = ReadDirectoryPointer(rom, set);
        var reader = new LoRomCursor(rom, directory);
        ushort length = reader.ReadWord();
        int baseList = reader.ReadLong();
        var items = new List<(byte Id, int List)>();
        while (true)
        {
            byte id = reader.ReadByte();
            if (id == 0xFF)
            {
                break;
            }

            items.Add((id, reader.ReadLong()));
        }

        int consumed = 5 + (items.Count * 4) + 1;
        if (length != consumed)
        {
            throw new InvalidDataException($"Sound set {set} directory length {length} does not match {consumed}.");
        }

        var modes = new List<SoundModeRecord>();
        reader.Seek(LoRomCursor.Add(directory, length));
        while (true)
        {
            byte mode = reader.ReadByte();
            if (mode == 0)
            {
                break;
            }

            modes.Add(new SoundModeRecord(mode, reader.ReadByte()));
        }

        var aram = new byte[0x10000];
        BlockList baseBlock = ReadBlockList(rom, baseList);
        Lay(rom, aram, baseBlock);
        BaseSections sections = ReadSections(aram, baseBlock.Destination);

        var slotAddresses = new HashSet<int>();
        var instruments = new List<SoundInstrumentRecord>();
        var sampleByStart = new Dictionary<int, int>();
        for (int i = 0; i < sections.DirectoryCount; i++)
        {
            int entry = sections.Directory + (i * 4);
            int start = Word(aram, entry);
            int loop = Word(aram, entry + 2);
            sampleByStart.TryAdd(start, -1);
            instruments.Add(new SoundInstrumentRecord(-1, start, (loop - start) / BrrBlockBytes));
        }

        var sampleSets = new List<SoundSampleSetRecord>();
        var songs = new List<SongRecord>();
        foreach ((byte id, int listAddress) in items)
        {
            BlockList item = ReadBlockList(rom, listAddress);
            if (id >= 0xF0)
            {
                if (set == GameSet)
                {
                    Lay(rom, aram, item);
                    songs.Add(ReadSong(aram, item.Destination, id));
                }

                continue;
            }

            byte[] brr = ReadRawItem(rom, item);
            bool loops = (brr[^BrrBlockBytes] & 0x02) != 0;
            int sample = AddSample(samples, brr, loops);
            sampleSets.Add(new SoundSampleSetRecord(id, item.Destination, sample));
            slotAddresses.Add(item.Destination);
        }

        if (set == TitleSet)
        {
            BlockList titleSong = ReadBlockList(rom, items.Single(item => item.Id == 0xFC).List);
            Lay(rom, aram, titleSong);
            BlockList titleSetItem = ReadBlockList(rom, items.Single(item => item.Id == 0x0A).List);
            Lay(rom, aram, titleSetItem);
        }

        var slots = new List<SoundSlotRecord>();
        for (int i = 0; i < instruments.Count; i++)
        {
            SoundInstrumentRecord instrument = instruments[i];
            int start = instrument.Slot ?? 0;
            if (slotAddresses.Contains(start))
            {
                int slotSample = sampleSets.First(setItem => setItem.SlotAddress == start).Sample;
                instruments[i] = instrument with { Sample = slotSample, Slot = start };
                if (slots.All(slot => slot.Address != start))
                {
                    slots.Add(new SoundSlotRecord(start, slotSample));
                }

                continue;
            }

            if (sampleByStart[start] < 0)
            {
                sampleByStart[start] = AddSampleFromAram(samples, aram, start);
            }

            instruments[i] = instrument with { Sample = sampleByStart[start], Slot = null };
        }

        SoundEchoRecord echo = ReadEcho(aram, sections.Header);
        SoundVibratoRecord[] vibratos = ReadVibratos(aram, sections.VibratoPitch, sections.VibratoCount);
        ushort[][] noteTables = ReadNoteTables(
            aram,
            sections.VibratoPitch + (sections.VibratoCount * VibratoBytes),
            sections.VibratoPitchBytes - (sections.VibratoCount * VibratoBytes));
        int noteTableBase = sections.VibratoPitch + (sections.VibratoCount * VibratoBytes);
        SoundPatchRecord[] sounds = ReadSounds(aram, sections.Sounds, sections.SoundCount, noteTableBase, noteTables.Length);

        if (set == TitleSet)
        {
            ushort[] songPointers = Words(aram, sections.SequenceTable, sections.SequenceTableCount);
            for (int i = 0; i < songPointers.Length; i++)
            {
                songs.Add(ReadSong(aram, songPointers[i], i));
            }
        }

        return new SoundSetRecord(
            set,
            instruments,
            slots,
            echo,
            sounds,
            vibratos,
            noteTables,
            songs,
            sampleSets,
            modes);
    }

    private static SongRecord ReadSong(byte[] aram, int header, int id)
    {
        byte tempo = aram[header];
        var trackPointers = new int[8];
        for (int track = 0; track < 8; track++)
        {
            trackPointers[track] = Word(aram, header + 1 + (track * 2));
        }

        int tempoList = Word(aram, header + 0x11);
        byte[] voices = aram[(header + 0x13)..(header + 0x1B)];
        byte[] left = aram[(header + 0x1B)..(header + 0x23)];
        byte[] right = aram[(header + 0x23)..(header + 0x2B)];
        int instrumentEnd = header + SongHeaderSounds;
        while (instrumentEnd < aram.Length && instrumentEnd < header + 0x4B)
        {
            instrumentEnd++;
        }

        var patternIndex = new Dictionary<int, int>();
        var patterns = new List<IReadOnlyList<SongEvent>>();
        var tracks = new List<IReadOnlyList<int>>();
        foreach (int trackPointer in trackPointers)
        {
            if (trackPointer == 0)
            {
                tracks.Add([]);
                continue;
            }

            var patternIds = new List<int>();
            int cursor = trackPointer;
            while (true)
            {
                int pattern = Word(aram, cursor);
                cursor += 2;
                if (pattern == 0)
                {
                    break;
                }

                if (!patternIndex.TryGetValue(pattern, out int index))
                {
                    index = patterns.Count;
                    patternIndex[pattern] = index;
                    patterns.Add(ReadPattern(aram, pattern));
                }

                patternIds.Add(index);
            }

            tracks.Add(patternIds);
        }

        byte[] instruments = ReadSongInstruments(aram, header, trackPointers, tempoList, patternIndex.Keys);
        return new SongRecord(
            id,
            tempo,
            tracks,
            patterns,
            ReadTempoList(aram, tempoList),
            voices,
            left,
            right,
            instruments);
    }

    private static byte[] ReadSongInstruments(
        byte[] aram,
        int header,
        int[] trackPointers,
        int tempoList,
        IEnumerable<int> patterns)
    {
        int start = header + SongHeaderSounds;
        int end = trackPointers.Where(pointer => pointer != 0).DefaultIfEmpty(tempoList).Min();
        end = Math.Min(end, tempoList);
        foreach (int pattern in patterns)
        {
            if (pattern > header && pattern < end)
            {
                end = pattern;
            }
        }

        if (end < start)
        {
            end = start;
        }

        return aram[start..end];
    }

    private static IReadOnlyList<SongEvent> ReadPattern(byte[] aram, int address)
    {
        var events = new List<SongEvent>();
        int cursor = address;
        while (true)
        {
            byte op = aram[cursor++];
            if (op == 0xFF)
            {
                return events;
            }

            if (op < 0x80)
            {
                events.Add(new SongEvent(SongEventKind.Wait, op, 0, 0, 0));
            }
            else if (op <= 0x8F)
            {
                events.Add(new SongEvent(SongEventKind.Note, aram[cursor++], aram[cursor++], (byte)(op & 0x0F), 0));
            }
            else if (op is >= 0xA0 and < 0xC0)
            {
                events.Add(new SongEvent(SongEventKind.Release, aram[cursor++], (byte)(op & 0x1F), 0, 0));
            }
            else
            {
                throw new InvalidDataException($"Song pattern at ${address:X4} has unknown event ${op:X2}.");
            }
        }
    }

    private static IReadOnlyList<SongEvent> ReadTempoList(byte[] aram, int address)
    {
        var events = new List<SongEvent>();
        int cursor = address;
        while (true)
        {
            byte op = aram[cursor++];
            if (op == 0xFF)
            {
                return events;
            }

            if (op < 0x80)
            {
                events.Add(new SongEvent(SongEventKind.Wait, op, 0, 0, 0));
            }
            else if (op == 0xF8)
            {
                events.Add(new SongEvent(SongEventKind.Tempo, aram[cursor++], 0, 0, 0));
            }
            else
            {
                byte ramp = (byte)((op >> 3) & 0x0F);
                byte track = (byte)(op & 7);
                byte left = aram[cursor++];
                byte right = aram[cursor++];
                events.Add(ramp == 0
                    ? new SongEvent(SongEventKind.Volume, track, left, right, 0)
                    : new SongEvent(SongEventKind.Ramp, track, left, right, ramp));
            }
        }
    }

    private static int AddSampleFromAram(List<SoundSampleRecord> samples, byte[] aram, int start)
    {
        int length = MeasureBrr(aram, start);
        var brr = new byte[length];
        Buffer.BlockCopy(aram, start, brr, 0, length);
        bool loops = (brr[^BrrBlockBytes] & 0x02) != 0;
        return AddSample(samples, brr, loops);
    }

    private static int AddSample(List<SoundSampleRecord> samples, byte[] brr, bool loops)
    {
        if (brr.Length == 0 || brr.Length % BrrBlockBytes != 0)
        {
            throw new InvalidDataException("BRR sample length is not a multiple of 9.");
        }

        if ((brr[^BrrBlockBytes] & 0x01) == 0)
        {
            throw new InvalidDataException("BRR sample does not end on its last block.");
        }

        for (int i = 0; i < samples.Count; i++)
        {
            if (samples[i].Brr.AsSpan().SequenceEqual(brr))
            {
                return i;
            }
        }

        int index = samples.Count;
        samples.Add(new SoundSampleRecord(index, 0, loops, brr));
        return index;
    }

    private static int MeasureBrr(byte[] data, int start)
    {
        int cursor = start;
        int length = 0;
        while (cursor + BrrBlockBytes <= data.Length)
        {
            byte header = data[cursor];
            length += BrrBlockBytes;
            cursor += BrrBlockBytes;
            if ((header & 0x01) != 0)
            {
                return length;
            }
        }

        throw new InvalidDataException($"BRR sample at ${start:X4} has no end block.");
    }

    private static byte[] ReadRawItem(byte[] rom, BlockList list)
    {
        if (list.Chunks.Count != 1 || list.Chunks[0].Fill)
        {
            throw new InvalidDataException("Sample-set item is not one raw chunk.");
        }

        var reader = new LoRomCursor(rom, list.Chunks[0].Source);
        return reader.ReadBytes(list.Chunks[0].Length);
    }

    private static SoundEchoRecord ReadEcho(byte[] aram, int address) =>
        new(
            aram[address],
            aram[address + 1],
            aram[address + 2],
            aram[address + 3],
            aram[address + 4],
            aram[(address + 5)..(address + 13)],
            aram[address + 13]);

    private static SoundPatchRecord[] ReadSounds(
        byte[] aram,
        int address,
        int count,
        int noteTableBase,
        int noteTableCount)
    {
        var sounds = new SoundPatchRecord[count];
        for (int i = 0; i < count; i++)
        {
            int at = address + (i * SoundBytes);
            ushort noteWord = Word(aram, at + 14);
            ushort noteIndex = 0xFFFF;
            if (noteWord != 0)
            {
                int offset = noteWord - noteTableBase;
                if (offset < 0 || offset % NoteTableBytes != 0 || offset / NoteTableBytes >= noteTableCount)
                {
                    throw new InvalidDataException($"Sound {i} note table ${noteWord:X4} is outside the note-table section.");
                }

                noteIndex = (ushort)(offset / NoteTableBytes);
            }

            sounds[i] = new SoundPatchRecord(
                aram[at],
                aram[at + 1],
                Word(aram, at + 2),
                aram[at + 4],
                aram[at + 5],
                aram[at + 6],
                aram[at + 7],
                aram[at + 8],
                Word(aram, at + 9),
                aram[at + 11],
                aram[at + 12],
                noteIndex);
        }

        return sounds;
    }

    private static SoundVibratoRecord[] ReadVibratos(byte[] aram, int address, int count)
    {
        var vibratos = new SoundVibratoRecord[count];
        for (int i = 0; i < count; i++)
        {
            int at = address + (i * VibratoBytes);
            vibratos[i] = new SoundVibratoRecord(Word(aram, at), Word(aram, at + 2), aram[at + 4]);
        }

        return vibratos;
    }

    private static ushort[][] ReadNoteTables(byte[] aram, int address, int bytes)
    {
        if (bytes % NoteTableBytes != 0)
        {
            throw new InvalidDataException("Note-table section length is not a multiple of 24.");
        }

        int count = bytes / NoteTableBytes;
        var tables = new ushort[count][];
        for (int i = 0; i < count; i++)
        {
            tables[i] = Words(aram, address + (i * NoteTableBytes), 12);
        }

        return tables;
    }

    private static BaseSections ReadSections(byte[] aram, int destination)
    {
        int cursor = destination;
        int directoryCount = Word(aram, cursor);
        cursor += 2;
        int directory = cursor;
        cursor += directoryCount * 4;
        int sampleBlocks = Word(aram, cursor);
        cursor += 2 + (sampleBlocks * BrrBlockBytes);
        int headerCount = Word(aram, cursor);
        cursor += 2;
        int header = cursor;
        cursor += headerCount;
        int soundCount = Word(aram, cursor);
        cursor += 2;
        int sounds = cursor;
        cursor += soundCount * SoundBytes;
        int vibratoCount = Word(aram, cursor);
        cursor += 2;
        int vibratoTable = cursor;
        cursor += vibratoCount * 2;
        int vibratoPitchBytes = Word(aram, cursor);
        cursor += 2;
        int vibratoPitch = cursor;
        cursor += vibratoPitchBytes;
        int sequenceTableCount = Word(aram, cursor);
        cursor += 2;
        int sequenceTable = cursor;
        cursor += sequenceTableCount * 2;
        int sequenceBytes = Word(aram, cursor);
        cursor += 2 + sequenceBytes;
        int songTableCount = Word(aram, cursor);
        cursor += 2;
        int songTable = cursor;
        return new BaseSections(
            directoryCount,
            directory,
            header,
            soundCount,
            sounds,
            vibratoCount,
            vibratoPitch,
            vibratoPitchBytes,
            sequenceTableCount,
            sequenceTable,
            songTableCount,
            songTable);
    }

    private static BlockList ReadBlockList(byte[] rom, int address)
    {
        var reader = new LoRomCursor(rom, address);
        int remaining = reader.ReadWord() - 2;
        ushort destination = reader.ReadWord();
        var chunks = new List<BlockChunk>();
        while (remaining != 0)
        {
            if (remaining < 0)
            {
                throw new InvalidDataException($"Sound block list ${address:X6} length underflow.");
            }

            ushort head = reader.ReadWord();
            if ((head & 0x8000) != 0)
            {
                int count = head & 0x7FFF;
                ushort word = reader.ReadWord();
                chunks.Add(new BlockChunk(true, 0, count * 2, count, word));
                remaining -= count * 2;
            }
            else
            {
                int source = reader.ReadLong();
                chunks.Add(new BlockChunk(false, source, head, 0, 0));
                remaining -= head;
            }
        }

        return new BlockList(destination, chunks);
    }

    private static void Lay(byte[] rom, byte[] aram, BlockList list)
    {
        int cursor = list.Destination;
        foreach (BlockChunk chunk in list.Chunks)
        {
            if (chunk.Fill)
            {
                for (int i = 0; i < chunk.Count; i++)
                {
                    aram[cursor++] = (byte)(chunk.Word & 0xFF);
                    aram[cursor++] = (byte)(chunk.Word >> 8);
                }
            }
            else
            {
                var reader = new LoRomCursor(rom, chunk.Source);
                byte[] data = reader.ReadBytes(chunk.Length);
                Buffer.BlockCopy(data, 0, aram, cursor, data.Length);
                cursor += data.Length;
            }
        }
    }

    private static int ReadDirectoryPointer(byte[] rom, int set)
    {
        var reader = new LoRomCursor(rom, LoRomCursor.Add(
            ((DirectoryPointerBank & 0x7F) << 16) | DirectoryPointerAddress,
            set));
        return reader.ReadLong();
    }

    private static SoundEffectRecord[] ReadEffects(byte[] rom)
    {
        var reader = new LoRomCursor(rom, ((EffectTableBank & 0x7F) << 16) | EffectTableAddress);
        var effects = new SoundEffectRecord[EffectCount];
        for (int i = 0; i < EffectCount; i++)
        {
            ushort word = reader.ReadWord();
            effects[i] = new SoundEffectRecord(
                i,
                (byte)(word & 0xFF),
                (word & 0x8000) != 0 ? (byte)(word & 0x7F) : null);
        }

        return effects;
    }

    private static byte[] ReadDialogMusic(byte[] rom)
    {
        var reader = new LoRomCursor(rom, ((DialogMusicBank & 0x7F) << 16) | DialogMusicAddress);
        return [(byte)reader.ReadWord(), (byte)reader.ReadWord()];
    }

    private static ushort Word(byte[] data, int address) =>
        (ushort)(data[address] | (data[address + 1] << 8));

    private static ushort[] Words(byte[] data, int address, int count)
    {
        var words = new ushort[count];
        for (int i = 0; i < count; i++)
        {
            words[i] = Word(data, address + (i * 2));
        }

        return words;
    }

    private sealed record BlockList(ushort Destination, IReadOnlyList<BlockChunk> Chunks);

    private sealed record BlockChunk(bool Fill, int Source, int Length, int Count, ushort Word);

    private sealed record BaseSections(
        int DirectoryCount,
        int Directory,
        int Header,
        int SoundCount,
        int Sounds,
        int VibratoCount,
        int VibratoPitch,
        int VibratoPitchBytes,
        int SequenceTableCount,
        int SequenceTable,
        int SongTableCount,
        int SongTable);
}
