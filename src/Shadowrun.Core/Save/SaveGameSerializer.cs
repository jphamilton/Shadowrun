using Shadowrun.Core.Inventory;
using Shadowrun.Core.Keywords;
using Shadowrun.Core.Runners;
using Shadowrun.Core.Spells;
using Shadowrun.Core.World;

namespace Shadowrun.Core.Save;

public static class SaveGameSerializer
{
    public const int LocationOffset = 0x0002;
    public const int ProgressOffset = 0x0004;
    public const int TailOffset = 0x0006;
    public const int GroupKindsOffset = 0x0008;
    public const int GroupNumbersOffset = 0x0010;
    public const int GroupFightsOffset = 0x0018;
    public const int PoolOffset = 0x0020;
    public const int PoolSize = 0x0DBB;
    public const int ScriptWordsOffset = 0x0DDB;
    public const int JakeOffset = 0x0E1B;
    public const int NuyenOffset = 0x0E2D;
    public const int KarmaOffset = 0x0E31;
    public const int SelectedSpellScriptOffset = 0x0E33;
    public const int SelectedSpellNameOffset = 0x0E35;
    public const int AlternatePortraitOffset = 0x0E37;
    public const int DermalOffset = 0x0E38;
    public const int WiredOffset = 0x0E39;
    public const int SelectedSpellLevelOffset = 0x0E3A;
    public const int PhoneNumbersOffset = 0x0E3C;
    public const int EquipmentOffset = 0x0E4E;
    public const int MagicOffset = 0x0EB6;
    public const int KeywordsOffset = 0x0EC3;
    public const int KeywordSize = 0x41;
    public const byte KeywordTerminator = 0xFF;

    // The slot names the chosen spell by where its name and its level byte are kept.
    private const ushort NoSpellName = 0x716C;
    private const ushort FirstSpellLevel = 0x3C07;

    public static byte[] WriteSlot(GameState state)
    {
        var slot = new byte[SaveChecksum.SlotSize];
        WriteWord(slot, LocationOffset, (ushort)state.LocationId);
        WriteWord(slot, ProgressOffset, state.Flags.Progress);
        WriteWord(slot, TailOffset, state.Party.Tail);
        for (int i = 0; i < HiredParty.SlotCount; i++)
        {
            HiredMember? member = i < state.Party.Members.Count ? state.Party.Members[i] : null;
            WriteWord(slot, GroupKindsOffset + i * 2, (ushort)(member?.Kind ?? 0));
            WriteWord(slot, GroupNumbersOffset + i * 2, member?.ObjectNumber ?? 0);
            WriteWord(slot, GroupFightsOffset + i * 2, member?.FightsLeft ?? 0);
        }

        state.ObjectPool.CopyTo(slot, PoolOffset);
        for (int i = 0; i < WorldFlags.ScriptWordCount; i++)
        {
            WriteWord(slot, ScriptWordsOffset + i * 2, state.Flags.GetScriptWord(i));
        }

        state.Jake.ToRecordBytes().CopyTo(slot, JakeOffset);
        WriteDword(slot, NuyenOffset, state.Inventory.Nuyen);
        WriteWord(slot, KarmaOffset, state.Inventory.Karma);
        WriteWord(slot, SelectedSpellScriptOffset, (ushort)state.SelectedSpellScript);
        SpellId? spell = state.SelectedSpell is ushort selected ? (SpellId)selected : null;
        WriteWord(slot, SelectedSpellNameOffset, SpellName(spell));
        WriteWord(slot, SelectedSpellLevelOffset, spell is SpellId known ? (ushort)(FirstSpellLevel + (int)known) : (ushort)0);
        slot[AlternatePortraitOffset] = state.Jake.AlternatePortrait ? (byte)1 : (byte)0;
        slot[DermalOffset] = state.Jake.DermalArmor ? (byte)1 : (byte)0;
        slot[WiredOffset] = state.Jake.WiredReflexes ? (byte)1 : (byte)0;
        for (int i = 0; i < state.PhoneNumbers.Count && i < 8; i++)
        {
            WriteWord(slot, PhoneNumbersOffset + i * 2, state.PhoneNumbers[i]);
        }

        for (int i = 0; i < PartyInventory.RunnerCount; i++)
        {
            EquipmentRow row = state.Inventory.Rows[i];
            int offset = EquipmentOffset + i * 8;
            WriteWord(slot, offset, row.ArmorObject ?? EquipmentRow.NoObject);
            slot[offset + 2] = row.ArmorRating;
            WriteWord(slot, offset + 3, row.WeaponObject ?? EquipmentRow.NoObject);
            slot[offset + 5] = row.WeaponKind;
            slot[offset + 6] = row.WeaponDamage;
            slot[offset + 7] = (byte)row.WeaponRange;
            slot[MagicOffset + i] = state.Inventory.MagicPoints[i];
        }

        state.Keywords.ToSavedBytes(KeywordSize, KeywordTerminator).CopyTo(slot, KeywordsOffset);
        ushort checksum = SaveChecksum.Compute(slot.AsSpan(2));
        WriteWord(slot, 0, checksum);
        return slot;
    }

    public static void ReadSlot(GameState state, ReadOnlySpan<byte> slot)
    {
        if (slot.Length < SaveChecksum.SlotSize)
        {
            throw new ArgumentException("Save slot is incomplete.", nameof(slot));
        }

        state.LocationId = ReadWord(slot, LocationOffset);
        state.Flags.RestoreProgress(ReadWord(slot, ProgressOffset));
        slot.Slice(PoolOffset, PoolSize).CopyTo(state.ObjectPool);
        for (int i = 0; i < WorldFlags.ScriptWordCount; i++)
        {
            state.Flags.SetScriptWord(i, ReadWord(slot, ScriptWordsOffset + i * 2));
        }

        Jake jake = Jake.FromRecordBytes(slot.Slice(JakeOffset, 18));
        jake.AlternatePortrait = slot[AlternatePortraitOffset] != 0;
        jake.DermalArmor = slot[DermalOffset] != 0;
        jake.WiredReflexes = slot[WiredOffset] != 0;
        state.ReplaceJake(jake);
        state.Inventory.RestoreTotals(ReadDword(slot, NuyenOffset), ReadWord(slot, KarmaOffset));
        state.RestoreSelectedSpell(ReadWord(slot, SelectedSpellScriptOffset));
        state.Jake.AlternatePortrait = jake.AlternatePortrait;
        state.Jake.DermalArmor = jake.DermalArmor;
        state.Jake.WiredReflexes = jake.WiredReflexes;
        state.ClearPhoneNumbers();
        for (int i = 0; i < 9; i++)
        {
            ushort number = ReadWord(slot, PhoneNumbersOffset + i * 2);
            if (number == 0)
            {
                break;
            }

            state.AddPhoneNumber(number);
        }

        for (int i = 0; i < PartyInventory.RunnerCount; i++)
        {
            int offset = EquipmentOffset + i * 8;
            state.Inventory.ReplaceRow(
                i,
                EquipmentRow.FromSaved(
                    ReadWord(slot, offset),
                    slot[offset + 2],
                    ReadWord(slot, offset + 3),
                    slot[offset + 5],
                    slot[offset + 6],
                    (sbyte)slot[offset + 7]));
            state.Inventory.SetMagicPoints(i, slot[MagicOffset + i]);
        }

        state.Keywords.Replace(KeywordList.FromSavedBytes(slot.Slice(KeywordsOffset, KeywordSize), KeywordTerminator).Known);
        var members = new List<HiredMember>();
        ushort tail = ReadWord(slot, TailOffset);
        int count = tail == HiredParty.EmptyTail ? 0 : (tail / 2) + 1;
        for (int i = 0; i < count && i < HiredParty.SlotCount; i++)
        {
            members.Add(new HiredMember(
                ReadWord(slot, GroupNumbersOffset + i * 2),
                ReadWord(slot, GroupKindsOffset + i * 2),
                (byte)ReadWord(slot, GroupFightsOffset + i * 2)));
        }

        state.Party.Replace(members);
    }

    public static byte[] WriteSram(GameState state, int slotIndex, ReadOnlySpan<byte> existing)
    {
        var sram = existing.Length >= SaveChecksum.SramSize
            ? existing[..SaveChecksum.SramSize].ToArray()
            : new byte[SaveChecksum.SramSize];
        WriteSlot(state).CopyTo(sram, slotIndex * SaveChecksum.SlotStride);
        return sram;
    }

    private static ushort SpellName(SpellId? spell) => spell switch
    {
        SpellId.Powerball => 0x7415,
        SpellId.Heal => 0x741E,
        SpellId.Invisibility => 0x742F,
        SpellId.Armor => 0x7426,
        SpellId.SummonSpirit => 0x743B,
        SpellId.Freeze => 0x7444,
        _ => NoSpellName
    };

    private static void WriteWord(byte[] dest, int offset, ushort value)
    {
        dest[offset] = (byte)value;
        dest[offset + 1] = (byte)(value >> 8);
    }

    private static void WriteDword(byte[] dest, int offset, uint value)
    {
        WriteWord(dest, offset, (ushort)value);
        WriteWord(dest, offset + 2, (ushort)(value >> 16));
    }

    private static ushort ReadWord(ReadOnlySpan<byte> source, int offset) =>
        (ushort)(source[offset] | (source[offset + 1] << 8));

    private static uint ReadDword(ReadOnlySpan<byte> source, int offset) =>
        (uint)(ReadWord(source, offset) | (ReadWord(source, offset + 2) << 16));
}
