using Shadowrun.Assets.World;

namespace Shadowrun.Assets.Graphics;

public sealed record ActorGraphicsCatalog(
    IReadOnlyList<KindActions> Kinds,
    IReadOnlyList<ActorPictureRecord> Pictures,
    byte[] Parts,
    IReadOnlyList<ushort[]> Palettes);

public static class ActorGraphicsRom
{
    public static ActorGraphicsCatalog Read(ReadOnlySpan<byte> rom)
    {
        KindActions[] kinds = ActionRom.ReadAll(rom);
        ushort[] pictureWords = ActionRom.PictureWords(kinds).OrderBy(word => word).ToArray();
        if (pictureWords.Length != PictureRom.ExpectedPictureCount)
        {
            throw new InvalidDataException(
                $"Expected {PictureRom.ExpectedPictureCount} actor pictures, found {pictureWords.Length}.");
        }

        var partIndex = new Dictionary<(ushort Top, ushort Bottom), int>();
        var parts = new List<byte[]>();
        var pictures = new ActorPictureRecord[pictureWords.Length];
        for (int index = 0; index < pictureWords.Length; index++)
        {
            pictures[index] = PictureRom.Read(rom, pictureWords[index], partIndex, parts);
        }

        byte[] packed = new byte[parts.Count * SnesObjChr.PartPixels];
        for (int part = 0; part < parts.Count; part++)
        {
            parts[part].CopyTo(packed, part * SnesObjChr.PartPixels);
        }

        ushort[][] palettes = ObjPaletteRom.ReadRows(rom);
        byte maxPalette = kinds.SelectMany(kind => kind.Actions).Select(action => action.Palette).DefaultIfEmpty((byte)0).Max();
        if (maxPalette >= palettes.Length)
        {
            throw new InvalidDataException($"Action palette {maxPalette} is outside the OBJ table.");
        }

        return new ActorGraphicsCatalog(kinds, pictures, packed, palettes);
    }
}
