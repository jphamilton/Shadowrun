namespace Shadowrun.Assets.Catalog;

public sealed record SaveSchemaAsset(
    int SramSize,
    int SlotCount,
    int SlotSize,
    int SlotPayloadSize,
    int SlotStride,
    IReadOnlyList<int> SlotOffsets,
    SaveChecksumAsset SlotChecksum,
    SaveOptionsAsset Options,
    IReadOnlyList<SaveFieldAsset> SlotFields,
    IReadOnlyList<SaveFieldAsset> JakeRecordFields,
    SaveEquipmentRowAsset EquipmentRow,
    int RunnerCount,
    int KeywordListSize,
    byte KeywordTerminator,
    int ObjectPoolSize,
    int ScriptWordCount);

public sealed record SaveChecksumAsset(
    byte Sum1Seed,
    byte Sum2Seed,
    ushort XorMask);

public sealed record SaveOptionsAsset(
    int Offset,
    int Size,
    byte ChecksumSeed,
    byte ChecksumXor,
    byte StereoDefault,
    byte ControlTypeDefault,
    byte MusicDefault,
    byte StereoBit,
    byte ControlTypeBit);

public sealed record SaveFieldAsset(string Name, int Offset, int Size);

public sealed record SaveEquipmentRowAsset(
    int Size,
    int ArmourObjectOffset,
    int ArmourRatingOffset,
    int WeaponObjectOffset,
    int WeaponKindOffset,
    int WeaponDamageOffset,
    int WeaponRangeOffset,
    ushort EmptyObject);
