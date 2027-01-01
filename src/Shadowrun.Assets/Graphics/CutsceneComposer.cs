using Shadowrun.Assets.Catalog;

namespace Shadowrun.Assets.Graphics;

public static class CutsceneComposer
{
    public const int ViewWidth = FloorComposer.ViewWidth;
    public const int ViewHeight = FloorComposer.ViewHeight;
    public const int MapColumns = 32;
    public const int MapRows = 28;
    public const int FarMapWord = 0x0400;
    public const int NearMapWord = 0x0000;
    public const int FarTileWord = 0x2000;
    public const int NearTileWord = 0x4000;
    private const int VramBytes = 0x10000;
    private const int TileBytes = 32;
    private const int OpcodeStream = 3;
    private const int OpcodePalette = 4;
    private const ushort FlipHorizontal = 0x4000;

    public static FloorImage Compose(
        CutsceneSceneAsset scene,
        IReadOnlyList<byte[]> streams,
        bool mirrored = false)
    {
        byte[] vram = new byte[VramBytes];
        ushort[] cgram = new ushort[256];
        foreach (CutsceneCommandAsset command in scene.Commands)
        {
            if (command.Opcode == OpcodeStream)
            {
                CopyStream(vram, streams, command);
            }
            else if (command.Opcode == OpcodePalette && command.Palette is { Count: > 0 } palette)
            {
                CopyPalette(cgram, command.PaletteStart, palette);
            }
        }

        byte[] rgba = new byte[ViewWidth * ViewHeight * 4];
        ColorRgb backdrop = SnesPalette.ToRgb(cgram[0]);
        Fill(rgba, backdrop);
        DrawLayer(rgba, vram, cgram, FarMapWord, FarTileWord, mirrored: false);
        DrawLayer(rgba, vram, cgram, NearMapWord, NearTileWord, mirrored);
        return new FloorImage(ViewWidth, ViewHeight, rgba, backdrop);
    }

    private static void CopyStream(byte[] vram, IReadOnlyList<byte[]> streams, CutsceneCommandAsset command)
    {
        if ((uint)command.StreamIndex >= (uint)streams.Count)
        {
            throw new InvalidDataException($"Cutscene stream {command.StreamIndex} is missing.");
        }

        byte[] stream = streams[command.StreamIndex];
        int dest = command.VramWord * 2;
        int count = Math.Min(stream.Length, VramBytes - dest);
        if (dest < 0 || count <= 0)
        {
            return;
        }

        stream.AsSpan(0, count).CopyTo(vram.AsSpan(dest, count));
    }

    private static void CopyPalette(ushort[] cgram, int start, IReadOnlyList<ushort> palette)
    {
        for (int i = 0; i < palette.Count && start + i < cgram.Length; i++)
        {
            cgram[start + i] = palette[i];
        }
    }

    private static void DrawLayer(byte[] rgba, byte[] vram, ushort[] cgram, int mapWord, int tileWord, bool mirrored)
    {
        int map = mapWord * 2;
        int tiles = tileWord * 2;
        for (int row = 0; row < MapRows; row++)
        {
            for (int column = 0; column < MapColumns; column++)
            {
                int sourceColumn = mirrored ? MapColumns - 1 - column : column;
                int entry = map + (row * MapColumns + sourceColumn) * 2;
                ushort word = (ushort)(vram[entry] | (vram[entry + 1] << 8));
                if (mirrored)
                {
                    word ^= FlipHorizontal;
                }

                DrawTile(
                    rgba,
                    vram,
                    cgram,
                    tiles,
                    word,
                    column * 8,
                    row * 8);
            }
        }
    }

    private static void DrawTile(
        byte[] rgba,
        byte[] vram,
        ushort[] cgram,
        int tiles,
        ushort word,
        int destX,
        int destY)
    {
        int tile = word & 0x3FF;
        int palette = (word >> 10) & 7;
        bool flipH = (word & FlipHorizontal) != 0;
        bool flipV = (word & 0x8000) != 0;
        int source = tiles + tile * TileBytes;
        if (source + TileBytes > vram.Length)
        {
            return;
        }

        for (int y = 0; y < 8; y++)
        {
            int sourceY = flipV ? 7 - y : y;
            byte plane0 = vram[source + sourceY * 2];
            byte plane1 = vram[source + sourceY * 2 + 1];
            byte plane2 = vram[source + 16 + sourceY * 2];
            byte plane3 = vram[source + 16 + sourceY * 2 + 1];
            for (int x = 0; x < 8; x++)
            {
                int sourceX = flipH ? 7 - x : x;
                int bit = 7 - sourceX;
                int index = ((plane0 >> bit) & 1)
                    | (((plane1 >> bit) & 1) << 1)
                    | (((plane2 >> bit) & 1) << 2)
                    | (((plane3 >> bit) & 1) << 3);
                if (index == 0)
                {
                    continue;
                }

                ColorRgb color = SnesPalette.ToRgb(cgram[palette * 16 + index]);
                int pixel = ((destY + y) * ViewWidth + destX + x) * 4;
                rgba[pixel] = color.R;
                rgba[pixel + 1] = color.G;
                rgba[pixel + 2] = color.B;
                rgba[pixel + 3] = 255;
            }
        }
    }

    private static void Fill(byte[] rgba, ColorRgb backdrop)
    {
        for (int i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = backdrop.R;
            rgba[i + 1] = backdrop.G;
            rgba[i + 2] = backdrop.B;
            rgba[i + 3] = 255;
        }
    }
}
