using Shadowrun.Assets.Catalog;
using Shadowrun.Core.Cutscene;

namespace Shadowrun.Assets.Graphics;

/// <summary>The pages of names, and the font tile of each character from the space on.</summary>
public sealed record CreditsText(IReadOnlyList<IReadOnlyList<string>> Pages, IReadOnlyList<int> Characters)
{
    internal byte[] Font { get; init; } = [];
}

/// <summary>Draws a moving scene: the far layer behind, the near layer, and Jake in front.</summary>
public sealed class SceneComposer
{
    public const int ViewWidth = FloorComposer.ViewWidth;
    public const int ViewHeight = FloorComposer.ViewHeight;

    private const int JakeTiles = 0x6000;
    private const int JakePartTiles = 8;
    private const int JakeSheetColumns = 16;
    private const int LowerPartTile = 0x80;
    private const int UpperPalette = 128;
    private const int LowerPalette = 144;
    private const int MapPixels = 256;

    // Mirroring turns Jake around inside this width.
    private const int JakeMirrorWidth = 192;
    private const int LowerPartBack = 16;
    private const int LowerPartDown = 40;

    private const int LampTile = 8;
    private const int LampX = 175;
    private const int GroundFloorLampY = 138;
    private const int FloorHeight = 3;

    // Backgrounds sit one row higher than sprites.
    private const int BackgroundRow = 1;

    // The picture shows through a window with rounded corners: rows, and columns cut from each side.
    private static readonly (int Rows, int Cut)[] Window = [(1, 3), (2, 1), (92, 0), (2, 1), (1, 3)];
    private const int WindowTop = 58;

    // The credits are white text in front of the picture. A page is centred on row 13.
    private const int TextTiles = 0x1000;
    private const int TextColour = 1;
    private const ushort White = 0x7FFF;
    private const int TextColumns = 32;
    private const int TextFirstRow = 14;
    private const int TextLineRows = 2;
    private const byte NoText = 0xFF;

    private readonly CreditsText? _credits;
    private readonly byte[] _text = [];
    private int _textPage = -1;
    private readonly TileLayer _far;
    private readonly TileLayer _near;
    private readonly byte[] _jakeTiles;
    private readonly ushort[] _palette;
    private readonly byte[] _pixels = new byte[ViewWidth * ViewHeight];
    private readonly byte[] _rgba = new byte[ViewWidth * ViewHeight * 4];

    public SceneComposer(CutsceneSceneAsset scene, IReadOnlyList<byte[]> streams, CreditsText? credits = null)
    {
        var pictures = new ScenePictures(scene.Commands, streams);
        _far = TileLayer.Decode(
            [pictures.At(CutsceneComposer.FarMapWord)],
            pictures.At(CutsceneComposer.FarTileWord),
            fourColours: false);
        _near = TileLayer.Decode(
            [pictures.At(CutsceneComposer.NearMapWord)],
            pictures.At(CutsceneComposer.NearTileWord),
            fourColours: false);
        _jakeTiles = pictures.At(JakeTiles);
        _palette = pictures.Palette;
        if (credits is not null)
        {
            _credits = credits with { Font = pictures.At(TextTiles) };
            _text = new byte[ViewWidth * ViewHeight];
            _palette[TextColour] = White;
        }
    }

    /// <summary>Draws one frame. The returned buffer is reused by the next call.</summary>
    public byte[] Compose(SceneMotion motion)
    {
        Array.Clear(_pixels);
        DrawFar(motion, front: false);
        DrawNear(motion, front: false);
        DrawFar(motion, front: true);
        DrawNear(motion, front: true);
        if (motion is ElevatorRide elevator)
        {
            DrawSprite(LampX, GroundFloorLampY - elevator.Floor * FloorHeight, LampTile, UpperPalette, parts: 1, flip: false);
        }

        (int x, int y) = motion.Jake;
        y -= motion.Bump;
        if (motion.Mirrored)
        {
            x = JakeMirrorWidth - x;
            DrawSprite(x + LowerPartBack, y + LowerPartDown - 1, LowerPartTile, LowerPalette, JakePartTiles, flip: true);
            DrawSprite(x, y + 1, 0, UpperPalette, JakePartTiles, flip: true);
        }
        else
        {
            DrawSprite(x - LowerPartBack, y + LowerPartDown, LowerPartTile, LowerPalette, JakePartTiles, flip: false);
            DrawSprite(x, y, 0, UpperPalette, JakePartTiles, flip: false);
        }

        if (motion is CreditsRide ride && _credits is not null)
        {
            DrawCredits(ride, _credits);
        }

        Resolve(motion);
        return _rgba;
    }

    private void DrawCredits(CreditsRide ride, CreditsText credits)
    {
        if (_textPage != ride.Page)
        {
            _textPage = ride.Page;
            DrawPage(ride.Page < credits.Pages.Count ? credits.Pages[ride.Page] : [], credits);
        }

        for (int y = CreditsRide.TextTop; y < CreditsRide.TextTop + CreditsRide.TextRows; y++)
        {
            for (int x = 0; ride.TextShown(y) && x < ViewWidth; x++)
            {
                byte colour = _text[y * ViewWidth + x];
                if (colour != NoText)
                {
                    _pixels[y * ViewWidth + x] = colour;
                }
            }
        }
    }

    private void DrawPage(IReadOnlyList<string> lines, CreditsText credits)
    {
        Array.Fill(_text, NoText);
        int row = TextFirstRow - lines.Count;
        foreach (string line in lines)
        {
            int column = (TextColumns - line.Length) / 2;
            foreach (char letter in line)
            {
                DrawLetter(
                    TileLayer.DecodeTile((ushort)credits.Characters[letter - ' '], credits.Font, fourColours: true),
                    column++ * TileLayer.TileSize,
                    row * TileLayer.TileSize - BackgroundRow);
            }

            row += TextLineRows;
        }
    }

    private void DrawLetter(byte[] tile, int left, int top)
    {
        for (int i = 0; i < tile.Length; i++)
        {
            if (tile[i] != 0)
            {
                _text[(top + i / TileLayer.TileSize) * ViewWidth + left + i % TileLayer.TileSize] = tile[i];
            }
        }
    }

    private void DrawFar(SceneMotion motion, bool front)
    {
        for (int y = 0; y < ViewHeight; y++)
        {
            DrawRow(_far, y, motion.FarColumn(y), y + BackgroundRow + motion.FarRow, mirrored: false, front);
        }
    }

    private void DrawNear(SceneMotion motion, bool front)
    {
        for (int y = 0; y < ViewHeight; y++)
        {
            DrawRow(_near, y, 0, y + BackgroundRow + motion.Bump, motion.Mirrored, front);
        }
    }

    private void DrawRow(TileLayer layer, int y, int firstColumn, int sourceRow, bool mirrored, bool front)
    {
        int sourceY = sourceRow & (MapPixels - 1);
        for (int x = 0; x < ViewWidth; x++)
        {
            int sourceX = (x + firstColumn) & (MapPixels - 1);
            if (mirrored)
            {
                sourceX = MapPixels - 1 - sourceX;
            }

            byte colour = layer[sourceX, sourceY];
            if (colour != 0 && layer.IsFront(sourceX, sourceY) == front)
            {
                _pixels[y * ViewWidth + x] = colour;
            }
        }
    }

    private void DrawSprite(int left, int top, int firstTile, int palette, int parts, bool flip)
    {
        int size = parts * TileLayer.TileSize;
        byte[] part = new byte[size * size];
        for (int row = 0; row < parts; row++)
        {
            for (int column = 0; column < parts; column++)
            {
                int tile = firstTile + row * JakeSheetColumns + column;
                SnesObjChr.DecodeTile(
                    _jakeTiles.AsSpan(tile * SnesObjChr.TileBytes, SnesObjChr.TileBytes),
                    part,
                    size,
                    column * TileLayer.TileSize,
                    row * TileLayer.TileSize);
            }
        }

        for (int y = 0; y < size && top + y < ViewHeight; y++)
        {
            for (int x = 0; x < size; x++)
            {
                byte colour = part[y * size + (flip ? size - 1 - x : x)];
                if (colour != 0)
                {
                    _pixels[(top + y) * ViewWidth + left + x] = (byte)(palette + colour);
                }
            }
        }
    }

    private void Resolve(SceneMotion motion)
    {
        for (int i = 0; i < _rgba.Length; i += 4)
        {
            _rgba[i] = _rgba[i + 1] = _rgba[i + 2] = 0;
            _rgba[i + 3] = 255;
        }

        int y = WindowTop;
        foreach ((int rows, int cut) in Window)
        {
            int left = motion.WindowEdge + cut;
            int right = ViewWidth - 1 - left;
            for (int end = y + rows; y < end; y++)
            {
                for (int x = left; x <= right; x++)
                {
                    int pixel = y * ViewWidth + x;
                    ColorRgb rgb = SnesPalette.ToRgb(FrontendComposer.Dim(_palette[_pixels[pixel]], motion.Brightness));
                    _rgba[pixel * 4] = rgb.R;
                    _rgba[pixel * 4 + 1] = rgb.G;
                    _rgba[pixel * 4 + 2] = rgb.B;
                }
            }
        }
    }
}
