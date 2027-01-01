using Shadowrun.Assets.Catalog;
using Shadowrun.Assets.Matrix;
using Shadowrun.Core.Matrix;

namespace Shadowrun.Assets.Graphics;

/// <summary>Draws the Matrix: the login page, or the grid with its sprites, messages, and meters.</summary>
public sealed class MatrixComposer
{
    public const int ViewWidth = MatrixEngine.ViewWidth;
    public const int ViewHeight = MatrixEngine.ViewHeight;

    private const int LetterTiles = 0x0000;
    private const int GridTiles = 0x4000;
    private const int CellPixels = MatrixEngine.TilePixels;
    private const int MapMask = MatrixSystemMap.Size * CellPixels - 1;
    private const int SheetColumns = 16;
    private const int PageMask = MatrixConsole.Rows * MatrixConsole.RowPixels - 1;

    // Backgrounds sit one row higher than sprites.
    private const int BackgroundRow = 1;

    // Over the grid, the messages show only in these rows.
    private const int MessageTop = 6;
    private const int MessageBottom = 74;

    private const int FirstSpriteTile = 0x180;
    private const int PersonaPalette = 160;
    private const int VanishPalette = 144;

    private const int CursorTile = 2;
    private const int LitTextColour = 1;
    private const int BrightTextColour = 5;
    private const int BlinkingTextColour = 9;
    private const int CursorColour = 13;
    private const ushort Green = 0x01E0;
    private const ushort BrightGreen = 0x03E0;

    private const int MeterColumn = 1;
    private const int HealthRow = 22;
    private const int HealthCells = 12;
    private const int MemoryRow = 24;
    private const int MemoryCells = 8;
    private const int FullMeterLetter = 0x60;
    private const int PartMeterLetter = 0x61;
    private const int EmptyMeterLetter = 0x68;
    private const int MeterEndLetter = 0x69;
    private const ushort FlipHorizontal = 0x4000;

    private readonly ushort[] _letters;
    private readonly ushort[] _farMap;
    private readonly byte[] _letterTiles;
    private readonly byte[] _gridTiles;
    private readonly ushort[] _palette;
    private readonly Dictionary<int, byte[]> _cells = [];
    private readonly byte[] _ground = new byte[ViewWidth * ViewHeight];
    private readonly bool[] _sprite = new bool[ViewWidth * ViewHeight];
    private readonly byte[] _overlay = new byte[ViewWidth * ViewHeight];
    private readonly byte[] _rgba = new byte[ViewWidth * ViewHeight * 4];

    public MatrixComposer(MatrixCatalogRecord matrix, IReadOnlyList<byte[]> streams)
    {
        var pictures = new ScenePictures(
            matrix.Scene.Commands.Select(command => new CutsceneCommandAsset(
                command.Opcode,
                command.StreamIndex,
                command.VramWord,
                command.PaletteStart,
                command.Palette)).ToArray(),
            streams);
        _letters = matrix.CharacterMap;
        _farMap = matrix.FarMap;
        _letterTiles = pictures.At(LetterTiles);
        _gridTiles = pictures.At(GridTiles);
        _palette = pictures.Palette;
        _palette[LitTextColour] = Green;
        _palette[BrightTextColour] = BrightGreen;
    }

    /// <summary>Draws one frame. The returned buffer is reused by the next call.</summary>
    public byte[] Compose(MatrixEngine matrix)
    {
        Array.Clear(_ground);
        Array.Clear(_sprite);
        Array.Clear(_overlay);
        if (matrix.ShowGrid)
        {
            DrawGrid(matrix);
            for (int i = matrix.Sprites.Count - 1; i >= 0; i--)
            {
                DrawSprite(matrix.Sprites[i]);
            }

            if (matrix.ShowOverlay)
            {
                DrawPage(matrix.Console, _overlay, MessageTop, MessageBottom);
                DrawMeter(HealthRow, HealthCells, matrix.ShownHealth / 2);
                DrawMeter(MemoryRow, MemoryCells, matrix.ShownMemory);
            }
        }
        else
        {
            DrawPage(matrix.Console, _ground, 0, ViewHeight);
        }

        Resolve(matrix);
        return _rgba;
    }

    private void DrawGrid(MatrixEngine matrix)
    {
        for (int y = 0; y < ViewHeight; y++)
        {
            int nearY = y + BackgroundRow + matrix.CameraY & MapMask;
            int farY = y + BackgroundRow + (matrix.CameraY >> 1) & MapMask;
            for (int x = 0; x < ViewWidth; x++)
            {
                int nearX = x + matrix.CameraX & MapMask;
                int near = nearY / CellPixels * MatrixSystemMap.Size + nearX / CellPixels;
                byte colour = Pixel(matrix.Picture.Tiles[near], matrix.Picture.Palettes[near], nearX, nearY);
                if (colour == 0)
                {
                    int farX = x + (matrix.CameraX >> 1) & MapMask;
                    ushort word = _farMap[farY / CellPixels * MatrixSystemMap.Size + farX / CellPixels];
                    colour = Pixel(word & MatrixRom.TileMask, word >> 10 & 7, farX, farY);
                }

                _ground[y * ViewWidth + x] = colour;
            }
        }
    }

    private byte Pixel(int cell, int palette, int x, int y)
    {
        // Eight cells of four tiles fill two rows of the tile sheet.
        int tile = (cell & ~7) * 4 + (cell & 7) * 2;
        byte colour = Cell(tile)[y % CellPixels * CellPixels + x % CellPixels];
        return colour == 0 ? (byte)0 : (byte)(palette * SnesPalette.ColorsPerRow + colour);
    }

    private byte[] Cell(int tile)
    {
        if (_cells.TryGetValue(tile, out byte[]? pixels))
        {
            return pixels;
        }

        pixels = new byte[CellPixels * CellPixels];
        for (int part = 0; part < 4; part++)
        {
            int row = part / 2;
            int column = part % 2;
            SnesObjChr.DecodeTile(
                _gridTiles.AsSpan((tile + row * SheetColumns + column) * SnesObjChr.TileBytes, SnesObjChr.TileBytes),
                pixels,
                CellPixels,
                column * TileLayer.TileSize,
                row * TileLayer.TileSize);
        }

        _cells[tile] = pixels;
        return pixels;
    }

    private void DrawSprite(MatrixSprite sprite)
    {
        byte[] pixels = Cell(FirstSpriteTile + sprite.Picture * 2);
        int palette = sprite.IsPersona ? PersonaPalette : VanishPalette;
        for (int i = 0; i < pixels.Length; i++)
        {
            int x = sprite.X + i % CellPixels;
            int y = sprite.Y + i / CellPixels;
            if (pixels[i] == 0 || (uint)x >= ViewWidth || (uint)y >= ViewHeight)
            {
                continue;
            }

            _ground[y * ViewWidth + x] = (byte)(palette + pixels[i]);
            _sprite[y * ViewWidth + x] = true;
        }
    }

    private void DrawPage(MatrixConsole console, byte[] target, int top, int bottom)
    {
        int firstRow = (top + BackgroundRow) / TileLayer.TileSize;
        int lastRow = (bottom + BackgroundRow) / TileLayer.TileSize;
        for (int line = firstRow; line <= lastRow; line++)
        {
            int row = (line * TileLayer.TileSize + console.Scroll & PageMask) / TileLayer.TileSize;
            for (int column = 0; column < MatrixConsole.Columns; column++)
            {
                int cell = row * MatrixConsole.Columns + column;
                (char letter, byte colour) = console[cell];
                if (cell == console.Cursor)
                {
                    DrawLetter(target, CursorTile | 3 << 10, column, line, top, bottom);
                }
                else if (letter >= ' ' && letter - ' ' < _letters.Length)
                {
                    DrawLetter(target, _letters[letter - ' '] | colour << 10, column, line, top, bottom);
                }
            }
        }
    }

    private void DrawMeter(int row, int cells, int value)
    {
        int full = value / TileLayer.TileSize;
        DrawMeterLetter(0, _letters[MeterEndLetter]);
        DrawMeterLetter(cells + 1, _letters[MeterEndLetter] | FlipHorizontal);
        for (int i = 0; i < cells; i++)
        {
            int letter = i < full ? FullMeterLetter
                : i == full ? PartMeterLetter + 7 - value % TileLayer.TileSize
                : EmptyMeterLetter;
            DrawMeterLetter(i + 1, _letters[letter]);
        }

        void DrawMeterLetter(int column, int word) =>
            DrawLetter(_overlay, word, MeterColumn + column, row, 0, ViewHeight);
    }

    private void DrawLetter(byte[] target, int word, int column, int row, int top, int bottom)
    {
        byte[] pixels = TileLayer.DecodeTile((ushort)word, _letterTiles, fourColours: true);
        for (int i = 0; i < pixels.Length; i++)
        {
            int y = row * TileLayer.TileSize + i / TileLayer.TileSize - BackgroundRow;
            if (pixels[i] != 0 && y >= top && y < bottom)
            {
                target[y * ViewWidth + column * TileLayer.TileSize + i % TileLayer.TileSize] = pixels[i];
            }
        }
    }

    private void Resolve(MatrixEngine matrix)
    {
        // Sprites keep their colours under the flash and hide the messages.
        ushort white = (ushort)(matrix.Flash * 0x0421);
        ushort cursor = Blink(matrix.Console.CursorLit, CursorColour);
        ushort blinking = Blink(matrix.Console.BlinkingTextLit, BlinkingTextColour);
        for (int i = 0; i < _ground.Length; i++)
        {
            ushort colour = Colour(_ground[i]);
            if (!_sprite[i])
            {
                colour = Add(Add(colour, white), _overlay[i] == 0 ? (ushort)0 : Colour(_overlay[i]));
            }

            ColorRgb rgb = SnesPalette.ToRgb(FrontendComposer.Dim(colour, matrix.Brightness));
            _rgba[i * 4] = rgb.R;
            _rgba[i * 4 + 1] = rgb.G;
            _rgba[i * 4 + 2] = rgb.B;
            _rgba[i * 4 + 3] = 255;
        }

        ushort Blink(bool? lit, int colour) => lit switch
        {
            null => _palette[colour],
            true => Green,
            false => 0
        };

        ushort Colour(byte index) => index switch
        {
            BlinkingTextColour => blinking,
            CursorColour => cursor,
            _ => _palette[index]
        };
    }

    private static ushort Add(ushort colour, ushort light)
    {
        int red = Math.Min((colour & 0x1F) + (light & 0x1F), 0x1F);
        int green = Math.Min((colour >> 5 & 0x1F) + (light >> 5 & 0x1F), 0x1F);
        int blue = Math.Min((colour >> 10 & 0x1F) + (light >> 10 & 0x1F), 0x1F);
        return (ushort)(red | green << 5 | blue << 10);
    }
}
