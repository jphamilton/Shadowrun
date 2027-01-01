using Shadowrun.Assets.Catalog;
using Shadowrun.Core.Frontend;

namespace Shadowrun.Assets.Graphics;

/// <summary>Draws the boot screens, prologue, title, and start menu from decoded assets.</summary>
public sealed class FrontendComposer
{
    public const int ViewWidth = FloorComposer.ViewWidth;
    public const int ViewHeight = FloorComposer.ViewHeight;

    // Backgrounds sit one row higher than sprites.
    private const int BackgroundRow = 1;
    private const int SectionPixels = 256;
    private const int FirstSpriteColour = 128;
    private const int SpriteSheetColumns = 16;
    private const int LineColumns = 32;
    private const int LineEntryRow = 30;
    private const int ScrollRegister = 0x210D;
    private const int ColourRegister = 0x2122;
    private const int GlowColumns = 4;
    private const int GlowSetFrames = 24;
    private const int GlowFrameBytes = GlowColumns * SnesObjChr.TileBytes;
    private const int GlowBlockFrames = 8;

    private static readonly (int X, int Y, int Rows, int Set)[] Glows =
        [(0x70, 0x23, 1, 0), (0xA2, 0x3A, 1, 1), (0x40, 0x22, 4, 0), (0xC0, 0x22, 4, 1)];

    private readonly byte[] _pixels = new byte[ViewWidth * ViewHeight];
    private readonly bool[] _shaded = new bool[ViewWidth * ViewHeight];
    private readonly ushort[] _colours = new ushort[256];
    private readonly byte[] _rgba = new byte[ViewWidth * ViewHeight * 4];

    private readonly TileLayer _legalPicture;
    private readonly TileLayer _legalText;
    private readonly TileLayer _publishers;
    private readonly int _publishersX;
    private readonly TileLayer _city;
    private readonly TileLayer _skyline;
    private readonly TileLayer _sky;
    private readonly TileLayer _logo;
    private readonly TileLayer _circuit;
    private readonly byte[] _fireTiles;
    private readonly byte[] _endingTiles;
    private readonly byte[] _font;
    private readonly byte[] _glowTall;
    private readonly byte[] _glowFlat;
    private readonly IReadOnlyList<int> _characters;
    private readonly IReadOnlyList<string> _prologue;
    private readonly IReadOnlyList<TitleFireCell> _fireCells;
    private readonly Dictionary<FrontendPicture, ushort[]> _palettes;

    public FrontendComposer(FrontendAsset frontend, IReadOnlyList<byte[]> streams)
    {
        ScenePictures legal = Read("bootLogo");
        ScenePictures publishers = Read("bootSecond");
        ScenePictures title = Read("title");
        ScenePictures prologue = Read("prologue");
        ScenePictures menu = Read("startMenu");
        ScenePictures ending = Read("intro");

        _font = prologue.At(0x2000);
        _characters = frontend.IntroMap;
        _prologue = frontend.IntroLines;
        _fireCells = frontend.Fires.Cells;
        _legalPicture = TileLayer.Decode([legal.At(0x0000)], legal.At(0x4000), fourColours: false);
        _legalText = TileLayer.Decode([legal.At(0x0800)], legal.At(0x1000), fourColours: true);
        _publishers = TileLayer.Decode([publishers.At(0x0000)], publishers.At(0x4000), fourColours: false);
        int[] scroll = [.. publishers.Registers(ScrollRegister)];
        _publishersX = (short)(scroll[0] | (scroll[1] << 8));
        byte[] cityTiles = title.At(0x3000);
        _city = TileLayer.Decode(
            [.. frontend.Pictures.CityMaps.Select(index => streams[index])],
            cityTiles,
            fourColours: false);
        _skyline = TileLayer.Decode([title.At(0x0800), title.At(0x0C00)], cityTiles, fourColours: false);
        _sky = TileLayer.Decode([title.At(0x1000), title.At(0x1400)], title.At(0x2000), fourColours: true);
        _fireTiles = title.At(0x6000);
        _endingTiles = ending.At(0x6000);
        _logo = TileLayer.Decode([menu.At(0x0000)], streams[frontend.Pictures.LogoTiles], fourColours: false);
        _circuit = TileLayer.Decode([menu.At(0x0400)], menu.At(0x2000), fourColours: false);
        _glowTall = streams[frontend.Pictures.GlowTall];
        _glowFlat = streams[frontend.Pictures.GlowFlat];

        ushort[] prologuePalette = new ushort[256];
        int[] colourBytes = [.. prologue.Registers(ColourRegister)];
        for (int i = 0; i < colourBytes.Length / 2; i++)
        {
            prologuePalette[i + 1] = (ushort)(colourBytes[i * 2] | (colourBytes[i * 2 + 1] << 8));
        }

        // The ending only brings its own sprites and their colours.
        ushort[] endingPalette = [.. title.Palette];
        ending.Palette.AsSpan(FirstSpriteColour).CopyTo(endingPalette.AsSpan(FirstSpriteColour));

        _palettes = new Dictionary<FrontendPicture, ushort[]>
        {
            [FrontendPicture.None] = new ushort[256],
            [FrontendPicture.Legal] = legal.Palette,
            [FrontendPicture.Publishers] = publishers.Palette,
            [FrontendPicture.Prologue] = prologuePalette,
            [FrontendPicture.City] = title.Palette,
            [FrontendPicture.Tower] = title.Palette,
            [FrontendPicture.Menu] = menu.Palette,
            [FrontendPicture.Ending] = endingPalette
        };

        ScenePictures Read(string name) =>
            new(frontend.Lists.Single(list => list.Name == name).Commands, streams);
    }

    /// <summary>Draws one frame. The returned buffer is reused by the next call.</summary>
    public byte[] Compose(FrontendView view)
    {
        Array.Clear(_pixels);
        Array.Clear(_shaded);
        _palettes[view.Picture].CopyTo(_colours, 0);
        switch (view.Picture)
        {
            case FrontendPicture.Legal:
                DrawLayer(_legalText, 0, 0, front: false);
                DrawLayer(_legalPicture, 0, 0, front: false);
                DrawLayer(_legalPicture, 0, 0, front: true);
                DrawLayer(_legalText, 0, 0, front: true);
                break;
            case FrontendPicture.Publishers:
                DrawLayer(_publishers, _publishersX, 0, front: false);
                DrawLayer(_publishers, _publishersX, 0, front: true);
                break;
            case FrontendPicture.Prologue:
                DrawPrologue(view);
                break;
            case FrontendPicture.City:
            case FrontendPicture.Ending:
                DrawCity(view);
                break;
            case FrontendPicture.Tower:
                DrawTower(view);
                break;
            case FrontendPicture.Menu:
                view.MenuPalette.CopyTo(_colours, 0);
                DrawMenu(view);
                break;
        }

        Resolve(view.Brightness);
        return _rgba;
    }

    private void DrawPrologue(FrontendView view)
    {
        int shown = Math.Min(view.PrologueLines, _prologue.Count);
        for (int i = 0; i < shown; i++)
        {
            string line = _prologue[i];
            int y = (LineEntryRow + 1 + i) * TileLayer.TileSize - view.PrologueScroll - BackgroundRow;
            DrawText((LineColumns - line.Length) / 2, y, line, palette: 0);
        }
    }

    private void DrawCity(FrontendView view)
    {
        int Near(int x) => Section(view, (x / SectionPixels) & 1) * SectionPixels + x % SectionPixels;

        DrawScenery(
            view,
            skyX: view.Pan / 8,
            skylineX: view.Pan / 4,
            skylineY: 0,
            front => DrawPixels(front, (x, y) => (Near(x + view.Pan), y), _city));
        Mask(view);
    }

    private void DrawTower(FrontendView view)
    {
        (int, int) Near(int x, int y)
        {
            int down = y + view.TowerScroll;
            return (Section(view, (down / SectionPixels) & 1) * SectionPixels + x, down % SectionPixels);
        }

        if (view.BackdropVisible)
        {
            if (view.BackdropBlack)
            {
                Array.Clear(_colours, 16, 48);
            }

            DrawScenery(
                view,
                skyX: SectionPixels / 2,
                skylineX: SectionPixels,
                skylineY: view.BackdropScroll,
                front => DrawPixels(front, Near, _city));
        }
        else
        {
            DrawPixels(false, Near, _city);
            DrawPixels(true, Near, _city);
        }

        if (view.ShadowOffset is int offset)
        {
            for (int i = 0; i < _shaded.Length; i++)
            {
                int y = (i / ViewWidth + BackgroundRow + offset) % _logo.Height;
                _shaded[i] = _pixels[i] != 0 && _logo[i % ViewWidth, y] != 0;
            }
        }

        Mask(view);
    }

    private static int Section(FrontendView view, int half) =>
        half == 0 ? view.FirstSection : view.SecondSection;

    private void DrawScenery(FrontendView view, int skyX, int skylineX, int skylineY, Action<bool> drawNear)
    {
        DrawLayer(_sky, skyX, 0, front: false);
        DrawFires(view, embers: true);
        DrawLayer(_skyline, skylineX, skylineY, front: false);
        drawNear(false);
        DrawFires(view, embers: false);
        DrawLayer(_skyline, skylineX, skylineY, front: true);
        drawNear(true);
        DrawLayer(_sky, skyX, 0, front: true);
    }

    private void DrawFires(FrontendView view, bool embers)
    {
        byte[] tiles = view.Picture == FrontendPicture.Ending ? _endingTiles : _fireTiles;
        for (int i = view.Fires.Count - 1; i >= 0; i--)
        {
            TitleFire fire = view.Fires[i];
            if (fire.Ember != embers)
            {
                continue;
            }

            TitleFireCell cell = _fireCells[fire.Cell];
            for (int row = 0; row < cell.Rows; row++)
            {
                for (int column = 0; column < cell.Columns; column++)
                {
                    DrawSpriteTile(
                        tiles,
                        (cell.Tile + row * SpriteSheetColumns + column) * SnesObjChr.TileBytes,
                        fire.X - cell.OffsetX + column * TileLayer.TileSize,
                        fire.Y - cell.OffsetY + row * TileLayer.TileSize,
                        fire.Ember || fire.SecondPalette ? 1 : 0);
                }
            }
        }
    }

    /// <summary>Blanks the rows outside the letterbox.</summary>
    private void Mask(FrontendView view)
    {
        for (int y = 0; y < ViewHeight; y++)
        {
            if (y < view.BandTop || y >= view.BandTop + view.BandRows)
            {
                Array.Clear(_pixels, y * ViewWidth, ViewWidth);
                Array.Clear(_shaded, y * ViewWidth, ViewWidth);
            }
        }
    }

    private void DrawMenu(FrontendView view)
    {
        DrawLayer(_circuit, 0, 0, front: false);
        if (view.LogoVisible)
        {
            DrawLayer(_logo, 0, 0, front: false);
        }

        DrawLayer(_circuit, 0, 0, front: true);
        if (view.LogoVisible)
        {
            DrawLayer(_logo, 0, 0, front: true);
        }

        if (view.GlowVisible)
        {
            DrawGlow(view);
        }

        foreach (FrontendText text in view.Text)
        {
            int palette = text.Colour == FrontendTextColour.Disabled ? 0
                : text.Row == view.ChosenRow ? 2
                : 1;
            DrawText(text.Column, text.Row * TileLayer.TileSize - BackgroundRow, text.Text, palette);
        }
    }

    private void DrawGlow(FrontendView view)
    {
        for (int i = Glows.Length - 1; i >= 0; i--)
        {
            (int x, int y, int rows, int set) = Glows[i];
            int frame = view.GlowFrames[i] + set * GlowSetFrames;
            bool tall = rows > 1;
            for (int row = 0; row < rows; row++)
            {
                int source = tall
                    ? (frame / GlowBlockFrames * rows + row) * GlowBlockFrames * GlowFrameBytes
                        + frame % GlowBlockFrames * GlowFrameBytes
                    : frame * GlowFrameBytes;
                for (int column = 0; column < GlowColumns; column++)
                {
                    DrawSpriteTile(
                        tall ? _glowTall : _glowFlat,
                        source + column * SnesObjChr.TileBytes,
                        x + column * TileLayer.TileSize,
                        y + row * TileLayer.TileSize,
                        palette: 0);
                }
            }
        }
    }

    private void DrawSpriteTile(byte[] tiles, int source, int x, int y, int palette)
    {
        byte[] tile = new byte[TileLayer.TileSize * TileLayer.TileSize];
        SnesObjChr.DecodeTile(
            tiles.AsSpan(source, SnesObjChr.TileBytes),
            tile,
            TileLayer.TileSize,
            0,
            0);
        DrawTile(tile, x, y, FirstSpriteColour + palette * SnesPalette.ColorsPerRow);
    }

    private void DrawText(int column, int y, string text, int palette)
    {
        for (int i = 0; i < text.Length; i++)
        {
            ushort word = (ushort)(_characters[text[i] - ' '] | (palette << 10));
            DrawTile(
                TileLayer.DecodeTile(word, _font, fourColours: true),
                (column + i) * TileLayer.TileSize,
                y,
                firstColour: 0);
        }
    }

    private void DrawTile(byte[] tile, int x, int y, int firstColour)
    {
        for (int i = 0; i < tile.Length; i++)
        {
            int px = x + i % TileLayer.TileSize;
            int py = y + i / TileLayer.TileSize;
            if (tile[i] != 0 && (uint)px < ViewWidth && (uint)py < ViewHeight)
            {
                _pixels[py * ViewWidth + px] = (byte)(firstColour + tile[i]);
            }
        }
    }

    private void DrawLayer(TileLayer layer, int scrollX, int scrollY, bool front) =>
        DrawPixels(
            front,
            (x, y) => ((x + scrollX + layer.Width) % layer.Width, (y + scrollY) % layer.Height),
            layer);

    private void DrawPixels(bool front, Func<int, int, (int X, int Y)> locate, TileLayer layer)
    {
        for (int y = 0; y < ViewHeight; y++)
        {
            for (int x = 0; x < ViewWidth; x++)
            {
                (int sourceX, int sourceY) = locate(x, y + BackgroundRow);
                byte colour = layer[sourceX, sourceY];
                if (colour != 0 && layer.IsFront(sourceX, sourceY) == front)
                {
                    _pixels[y * ViewWidth + x] = colour;
                }
            }
        }
    }

    private void Resolve(int brightness)
    {
        for (int i = 0; i < _pixels.Length; i++)
        {
            ushort colour = _colours[_pixels[i]];
            if (_shaded[i])
            {
                colour = (ushort)((colour >> 1) & 0x3DEF);
            }

            ColorRgb rgb = SnesPalette.ToRgb(Dim(colour, brightness));
            int at = i * 4;
            _rgba[at] = rgb.R;
            _rgba[at + 1] = rgb.G;
            _rgba[at + 2] = rgb.B;
            _rgba[at + 3] = 255;
        }
    }

    internal static ushort Dim(ushort colour, int brightness)
    {
        int red = (colour & 0x1F) * brightness / FrontendView.FullBrightness;
        int green = ((colour >> 5) & 0x1F) * brightness / FrontendView.FullBrightness;
        int blue = ((colour >> 10) & 0x1F) * brightness / FrontendView.FullBrightness;
        return (ushort)(red | (green << 5) | (blue << 10));
    }
}
