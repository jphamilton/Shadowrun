namespace Shadowrun.Assets.Catalog;

public static class SaveSchema
{
    public const int SramSize = 0x2000;
    public const int SlotCount = 2;
    public const int SlotSize = 0x0F04;
    public const int SlotPayloadSize = 0x0F02;
    public const int SlotStride = 0x0FFE;
    public const int Slot0Offset = 0x0000;
    public const int Slot1Offset = 0x0FFE;
    public const int OptionsOffset = 0x1FFC;
    public const int OptionsSize = 4;

    public const byte SlotSum1Seed = 0x00;
    public const byte SlotSum2Seed = 0xAD;
    public const ushort SlotChecksumXor = 0xABE6;
    public const byte OptionChecksumSeed = 0xEB;
    public const byte OptionChecksumXor = 0x5A;
    public const byte StereoDefault = 0x80;
    public const byte ControlTypeDefault = 0x00;
    public const byte MusicDefault = 0x03;
    public const byte StereoBit = 0x80;
    public const byte ControlTypeBit = 0x01;

    public const int ObjectPoolSize = 0x0DBB;
    public const int ScriptWordCount = 32;
    public const int RunnerCount = 13;
    public const int KeywordListSize = 0x41;
    public const byte KeywordTerminator = 0xFF;
    public const int EquipmentRowSize = 8;
    public const ushort EmptyEquipmentObject = 0xFFFF;

    public static SaveSchemaAsset Create() =>
        new(
            SramSize,
            SlotCount,
            SlotSize,
            SlotPayloadSize,
            SlotStride,
            [Slot0Offset, Slot1Offset],
            new SaveChecksumAsset(SlotSum1Seed, SlotSum2Seed, SlotChecksumXor),
            new SaveOptionsAsset(
                OptionsOffset,
                OptionsSize,
                OptionChecksumSeed,
                OptionChecksumXor,
                StereoDefault,
                ControlTypeDefault,
                MusicDefault,
                StereoBit,
                ControlTypeBit),
            [
                new SaveFieldAsset("checksum", 0x0000, 2),
                new SaveFieldAsset("location", 0x0002, 2),
                new SaveFieldAsset("progress", 0x0004, 2),
                new SaveFieldAsset("hiredGroupTail", 0x0006, 2),
                new SaveFieldAsset("groupKinds", 0x0008, 8),
                new SaveFieldAsset("groupObjectNumbers", 0x0010, 8),
                new SaveFieldAsset("groupFights", 0x0018, 8),
                new SaveFieldAsset("objectPool", 0x0020, ObjectPoolSize),
                new SaveFieldAsset("scriptWords", 0x0DDB, 0x40),
                new SaveFieldAsset("jakeRecord", 0x0E1B, 18),
                new SaveFieldAsset("nuyen", 0x0E2D, 4),
                new SaveFieldAsset("karma", 0x0E31, 2),
                new SaveFieldAsset("selectedSpellScript", 0x0E33, 2),
                new SaveFieldAsset("selectedSpellName", 0x0E35, 2),
                new SaveFieldAsset("alternatePortrait", 0x0E37, 1),
                new SaveFieldAsset("dermalArmor", 0x0E38, 1),
                new SaveFieldAsset("wiredReflexes", 0x0E39, 1),
                new SaveFieldAsset("selectedSpellLevel", 0x0E3A, 2),
                new SaveFieldAsset("phoneNumbers", 0x0E3C, 18),
                new SaveFieldAsset("equipmentRows", 0x0E4E, 0x68),
                new SaveFieldAsset("magicPoints", 0x0EB6, 13),
                new SaveFieldAsset("keywords", 0x0EC3, KeywordListSize)
            ],
            [
                new SaveFieldAsset("body", 0, 1),
                new SaveFieldAsset("magic", 1, 1),
                new SaveFieldAsset("strength", 2, 1),
                new SaveFieldAsset("unused", 3, 1),
                new SaveFieldAsset("charisma", 4, 1),
                new SaveFieldAsset("maxHealth", 5, 1),
                new SaveFieldAsset("firearms", 6, 1),
                new SaveFieldAsset("unarmedCombat", 7, 1),
                new SaveFieldAsset("armedCombat", 8, 1),
                new SaveFieldAsset("computer", 9, 1),
                new SaveFieldAsset("leadership", 10, 1),
                new SaveFieldAsset("negotiation", 11, 1),
                new SaveFieldAsset("powerball", 12, 1),
                new SaveFieldAsset("heal", 13, 1),
                new SaveFieldAsset("invisibility", 14, 1),
                new SaveFieldAsset("armor", 15, 1),
                new SaveFieldAsset("summonSpirit", 16, 1),
                new SaveFieldAsset("freeze", 17, 1)
            ],
            new SaveEquipmentRowAsset(
                EquipmentRowSize,
                0,
                2,
                3,
                5,
                6,
                7,
                EmptyEquipmentObject),
            RunnerCount,
            KeywordListSize,
            KeywordTerminator,
            ObjectPoolSize,
            ScriptWordCount);
}
