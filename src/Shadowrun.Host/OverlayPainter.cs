using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadowrun.Assets.Catalog;
using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Core;
using Shadowrun.Core.Status;
using Shadowrun.Core.Ui;

namespace Shadowrun.Host;

public sealed class OverlayPainter
{
    private const char CursorGlyph = (char)0x7F;
    private const char MoreAboveGlyph = (char)0x1E;
    private const char MoreBelowGlyph = (char)0x1F;

    private readonly GameAssets _assets;
    private readonly Action<int, int, int, int, Color> _fill;
    private readonly Color[] _menuPalette;
    private readonly Color[] _speechPalette;
    private readonly Color[] _messagePalette;
    private readonly Color[] _barPalette;

    public OverlayPainter(GameAssets assets, Action<int, int, int, int, Color> fill)
    {
        _assets = assets;
        _fill = (x, y, width, height, color) => fill(x, y - WindowLayout.HiddenLines, width, height, color);
        _menuPalette = ParsePalette(assets.WindowStyle.MenuPalette);
        _speechPalette = ParsePalette(assets.WindowStyle.SpeechPalette);
        _messagePalette = ParsePalette(assets.WindowStyle.MessagePalette);
        _barPalette = [Color.Transparent, .. ParsePalette(assets.WindowStyle.StyleColors)];
    }

    /// <summary>The border of a room and Jake's health bar. Every window lies on top of them.</summary>
    public void DrawFrame(GameSession session)
    {
        const int right = 31 * 8;
        const int bottom = 27 * 8;
        const int below = 2 * 8;
        Color line = _barPalette[2];
        Color border = _barPalette[3];
        _fill(0, 0, 256, 8, border);
        _fill(0, bottom, 256, below, border);
        _fill(0, 8, 8, bottom - 8, border);
        _fill(right, 8, 8, bottom - 8, border);
        _fill(7, 7, right - 6, 1, line);
        _fill(7, bottom, right - 6, 1, line);
        _fill(7, 8, 1, bottom - 8, line);
        _fill(right, 8, 1, bottom - 8, line);

        if (!session.HealthBarShown)
        {
            return;
        }

        foreach (BarCell cell in HealthBar.Cells(session.JakeHealth, session.State.Jake.MaxHealth))
        {
            TileFlip flip = (cell.FlipX ? TileFlip.Horizontal : TileFlip.None)
                | (cell.FlipY ? TileFlip.Vertical : TileFlip.None);
            DrawTile(cell.Column * 8, cell.Row * 8, cell.Tile, _barPalette, flip);
        }
    }

    public void Draw(GameSession session)
    {
        // The sheet closes every other window as it opens, so all the rest opened later and lie on top.
        if (session.StatusView is StatusUi sheet)
        {
            DrawStatus(sheet);
        }

        // Talk closes every notice as it opens, so a notice or a question beside it came from its script.
        if (session.Conversation is ConversationUi conversation)
        {
            DrawConversation(conversation);
        }

        foreach (NoticeWindow notice in session.Notices)
        {
            DrawWindow(notice.Window);
            DrawLines(notice.Window.TextPixelX, notice.Window.TextPixelY, notice.Lines, notice.Window.Palette);
        }

        if (session.Menu is ActionMenuUi menu)
        {
            DrawWindow(menu.Window);
            DrawChoices(menu.Window, menu.Choices.Select(choice => choice.Label).ToArray(), menu.Selection, column: 1, row: 0, MenuLoop.ActionPageRows);
        }

        if (session.ChoiceMenu is ChoiceMenuUi choice)
        {
            DrawWindow(choice.Window);
            DrawChoices(choice.Window, choice.Choices, choice.Selection, column: 1, row: 0, choice.PageRows);
        }

        if (session.KarmaView is KarmaUi karma)
        {
            DrawKarma(karma);
        }

        if (session.PartyView is PartyUi party)
        {
            DrawParty(party);
        }
    }

    public void DrawNameTag(string name)
    {
        WindowCells window = WindowLayout.NameTag(TextLayout.Measure(name, _assets.Font.Widths));
        DrawWindow(window);
        DrawGameText(window.TextPixelX, window.TextPixelY, name, window.Palette);
    }

    public void DrawPaused()
    {
        const string text = "Paused";
        WindowCells window = WindowLayout.PauseTag(TextLayout.Measure(text, _assets.Font.Widths));
        DrawWindow(window);
        DrawGameText(window.TextPixelX, window.TextPixelY, text, window.Palette);
    }

    private void DrawConversation(ConversationUi conversation)
    {
        DrawWindow(conversation.TextWindow);
        if (!conversation.Portraits.WindowClosed)
        {
            DrawWindow(conversation.MenuWindow);
        }

        int halfWidth = conversation.Portraits.HalfWidth;
        DrawPortrait(
            conversation.Dialog,
            WindowLayout.PartnerPortraitX,
            WindowLayout.PartnerPortraitY,
            conversation.MirrorPartner,
            halfWidth);
        DrawPortrait(
            conversation.JakePortraitDialog,
            WindowLayout.JakePortraitX,
            WindowLayout.JakePortraitY,
            mirror: false,
            halfWidth);
        DrawLines(
            WindowLayout.TalkTextX,
            conversation.TextWindow.TextPixelY,
            conversation.Lines,
            conversation.TextWindow.Palette);
        if (conversation.Phase == ConversationPhase.Greeting || conversation.Portraits.WindowClosed)
        {
            return;
        }

        bool asking = conversation.Phase == ConversationPhase.Ask;
        DrawChoices(
            conversation.MenuWindow,
            conversation.MenuChoices,
            conversation.Phase == ConversationPhase.Menu ? conversation.Selection : -1,
            WindowLayout.TalkMenuColumn,
            WindowLayout.TalkMenuRow,
            visibleRows: 3);
        if (asking)
        {
            DrawWindow(WindowLayout.AskList);
            DrawChoices(
                WindowLayout.AskList,
                conversation.Choices,
                conversation.Selection,
                column: 1,
                row: 0,
                WindowLayout.AskVisibleRows);
        }
    }

    private void DrawKarma(KarmaUi karma)
    {
        DrawWindow(WindowLayout.KarmaBalance);
        DrawGameText(WindowLayout.KarmaBalance.TextPixelX, WindowLayout.KarmaBalance.TextPixelY, karma.BalanceLabel, WindowPalette.Menu);
        DrawGameText(WindowLayout.KarmaBalance.TextPixelX + 48, WindowLayout.KarmaBalance.TextPixelY, karma.ShownKarma.ToString(), WindowPalette.Menu);
        DrawWindow(WindowLayout.KarmaCategory);
        DrawChoices(WindowLayout.KarmaCategory, karma.CategoryChoices, karma.Page == KarmaPage.Category ? karma.CategorySelection : -1);
        if (karma.Page != KarmaPage.Category)
        {
            DrawWindow(WindowLayout.KarmaTitle);
            DrawGameText(WindowLayout.KarmaTitle.TextPixelX, WindowLayout.KarmaTitle.TextPixelY, karma.ListTitle ?? string.Empty, WindowPalette.Menu);
            DrawWindow(WindowLayout.KarmaList);
            DrawChoices(WindowLayout.KarmaList, karma.ListChoices, karma.Notice is null ? karma.ListSelection : -1);
        }

        if (karma.Notice is string notice)
        {
            DrawWindow(WindowLayout.NotEnoughKarma);
            DrawGameText(WindowLayout.NotEnoughKarma.TextPixelX, WindowLayout.NotEnoughKarma.TextPixelY, notice, WindowPalette.Menu);
        }
    }

    private void DrawParty(PartyUi party)
    {
        DrawWindow(party.Window);
        DrawGameText(party.Window.TextPixelX, party.Window.TextPixelY, party.Heading, party.Window.Palette);
        for (int i = 0; i < party.Rows.Count; i++)
        {
            PartySheetRow row = party.Rows[i];
            DrawCell(0, row.Name);
            DrawCell(WindowLayout.PartyHealthColumn, row.Health.ToString());
            DrawCell(WindowLayout.PartyHealthMaximumColumn, TextLayout.Join("/", row.HealthMaximum.ToString()));
            DrawCell(WindowLayout.PartyMagicPointsColumn, row.MagicPoints.ToString());
            DrawCell(WindowLayout.PartyMagicPointMaximumColumn, TextLayout.Join("/", row.MagicPointMaximum.ToString()));

            void DrawCell(int column, string text) => DrawGameText(
                party.Window.TextPixelX + column * 8,
                party.Window.TextPixelY + (WindowLayout.PartyFirstRow + i) * 8,
                text,
                party.Window.Palette);
        }
    }

    private void DrawStatus(StatusUi sheet)
    {
        if (sheet.Portrait.WindowClosed)
        {
            return;
        }

        DrawWindow(sheet.SheetWindow);
        DrawPortrait(
            sheet.PortraitDialog,
            WindowLayout.PartnerPortraitX,
            WindowLayout.PartnerPortraitY,
            mirror: false,
            sheet.Portrait.HalfWidth);
        int originX = sheet.SheetWindow.TextPixelX;
        int originY = sheet.SheetWindow.TextPixelY;
        foreach (SheetRow row in sheet.Sheet)
        {
            int y = originY + row.Row * 8;
            DrawGameText(originX + WindowLayout.StatusLabelColumn * 8, y, row.Label, WindowPalette.Menu);
            DrawGameText(originX + row.ValueColumn * 8, y, row.Value, WindowPalette.Menu);
        }

        if (sheet.Portrait.Closing || !sheet.Portrait.Opened)
        {
            return;
        }

        if (!sheet.ItemsOnly)
        {
            DrawWindow(sheet.MenuWindow);
            DrawChoices(sheet.MenuWindow, sheet.Menu, sheet.Page == StatusPage.Menu ? sheet.Selection : -1);
        }

        if (sheet.Page == StatusPage.Menu)
        {
            return;
        }

        WindowCells page = sheet.PageWindow;
        DrawWindow(page);
        if (sheet.Page is StatusPage.Skills or StatusPage.Cyber)
        {
            DrawLines(page.TextPixelX, page.TextPixelY, sheet.Rows, page.Palette);
            if (sheet.Page == StatusPage.Skills)
            {
                DrawLines(
                    page.TextPixelX + WindowLayout.SkillValueColumn * 8,
                    page.TextPixelY,
                    sheet.SkillValues.Select(value => value.ToString()).ToArray(),
                    page.Palette);
            }

            return;
        }

        DrawChoices(
            page,
            sheet.Rows,
            sheet.Selection,
            column: 1,
            row: 0,
            visibleRows: page.Rows - 2,
            showCursor: !sheet.ItemRunning);
    }

    private void DrawWindow(WindowCells window)
    {
        Color[] palette = Palette(window.Palette);
        _fill(window.PixelX, window.PixelY, window.PixelWidth, window.PixelHeight, palette[3]);
        for (int column = 0; column < window.Columns; column++)
        {
            DrawTile(window.PixelX + column * 8, window.PixelY, TopTile(column, window.Columns), palette, FlipTop(column, window.Columns));
            DrawTile(
                window.PixelX + column * 8,
                window.PixelY + (window.Rows - 1) * 8,
                TopTile(column, window.Columns),
                palette,
                FlipTop(column, window.Columns) | TileFlip.Vertical);
        }

        for (int row = 1; row < window.Rows - 1; row++)
        {
            DrawTile(window.PixelX, window.PixelY + row * 8, 3, palette, TileFlip.None);
            DrawTile(window.PixelX + (window.Columns - 1) * 8, window.PixelY + row * 8, 3, palette, TileFlip.Horizontal);
        }
    }

    private void DrawChoices(WindowCells window, IReadOnlyList<string> rows, int selection) =>
        DrawChoices(window, rows, selection, column: 1, row: 0, visibleRows: Math.Max(1, rows.Count));

    private void DrawChoices(
        WindowCells window,
        IReadOnlyList<string> rows,
        int selection,
        int column,
        int row,
        int visibleRows,
        bool showCursor = true)
    {
        int first = WindowLayout.PageStart(selection, visibleRows);
        int end = Math.Min(rows.Count, first + visibleRows);
        int x = window.TextPixelX + column * 8;
        for (int i = first; i < end; i++)
        {
            int y = window.TextPixelY + (row + i - first) * 8;
            if (showCursor && i == selection)
            {
                DrawSymbol(x - 8, y, CursorGlyph, window.Palette);
            }

            DrawGameText(x, y, rows[i], window.Palette);
        }

        int arrowX = window.TextPixelX + (window.Columns - 3) * 8;
        if (first > 0)
        {
            DrawSymbol(arrowX, window.TextPixelY, MoreAboveGlyph, window.Palette);
        }

        if (end < rows.Count)
        {
            DrawSymbol(arrowX, window.TextPixelY + (window.Rows - 3) * 8, MoreBelowGlyph, window.Palette);
        }
    }

    private void DrawSymbol(int x, int y, char glyph, WindowPalette palette) =>
        DrawGlyph(x, y, glyph, GameFont.WidthOf(glyph, bold: false, _assets.Font.Widths), false, palette);

    private void DrawLines(int x, int y, IReadOnlyList<string> lines, WindowPalette palette)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            DrawGameText(x, y + i * 8, lines[i], palette);
        }
    }

    private void DrawPortrait(int dialogIndex, int x, int y, bool mirror, int halfWidth)
    {
        if ((uint)dialogIndex >= (uint)_assets.Dialogs.Count)
        {
            return;
        }

        ConversationDialogAsset dialog = _assets.GetDialog(dialogIndex);
        PortraitAsset portrait = _assets.GetPortrait(dialog.PortraitPointer);
        ReadOnlySpan<byte> pixels = _assets.PortraitPixelsFor(dialog.PortraitPointer);
        Color[] colors = ParsePalette(portrait.Colors);
        for (int row = 0; row < PortraitRom.PixelSize; row++)
        {
            for (int column = PortraitWipe.FullHalfWidth - halfWidth; column < PortraitWipe.FullHalfWidth + halfWidth; column++)
            {
                int sourceX = mirror ? PortraitRom.PixelSize - 1 - column : column;
                byte index = pixels[row * PortraitRom.PixelSize + sourceX];
                if (index == 0 || index > colors.Length)
                {
                    continue;
                }

                _fill(x + column, y + row, 1, 1, colors[index - 1]);
            }
        }
    }

    private void DrawGameText(int x, int y, string text, WindowPalette palette)
    {
        bool bold = false;
        int cursor = x;
        foreach (char ch in text)
        {
            bold = GameFont.IsBold(ch, bold);
            int advance = GameFont.WidthOf(ch, bold, _assets.Font.Widths);
            if (ch != GameFont.BoldMark)
            {
                DrawGlyph(cursor, y, ch, advance, bold, palette);
            }

            cursor += advance;
        }
    }

    private void DrawGlyph(int x, int y, int code, int advance, bool bold, WindowPalette palette)
    {
        if ((uint)code >= (uint)_assets.Font.Glyphs.Count)
        {
            return;
        }

        Color color = Palette(palette)[2];
        IReadOnlyList<byte> rows = _assets.Font.Glyphs[code];
        for (int row = 0; row < rows.Count; row++)
        {
            byte bits = GameFont.PlaceRow(rows[row], advance, bold);

            for (int column = 0; column < 8; column++)
            {
                if ((bits & (1 << (7 - column))) != 0)
                {
                    _fill(x + column, y + row, 1, 1, color);
                }
            }
        }
    }

    private void DrawTile(int x, int y, int tile, Color[] palette, TileFlip flip)
    {
        IReadOnlyList<byte> pixels = _assets.WindowStyle.Tiles[tile];
        for (int row = 0; row < 8; row++)
        {
            int sourceY = flip.HasFlag(TileFlip.Vertical) ? 7 - row : row;
            for (int column = 0; column < 8; column++)
            {
                int sourceX = flip.HasFlag(TileFlip.Horizontal) ? 7 - column : column;
                byte index = pixels[sourceY * 8 + sourceX];
                if (index == 0)
                {
                    continue;
                }

                _fill(x + column, y + row, 1, 1, palette[index]);
            }
        }
    }

    private Color[] Palette(WindowPalette palette) => palette switch
    {
        WindowPalette.Speech => _speechPalette,
        WindowPalette.Message => _messagePalette,
        _ => _menuPalette
    };

    private static int TopTile(int column, int columns) =>
        column == 0 || column == columns - 1 ? 1 : 2;

    private static TileFlip FlipTop(int column, int columns) =>
        column == columns - 1 ? TileFlip.Horizontal : TileFlip.None;

    private static Color[] ParsePalette(IReadOnlyList<string> words)
    {
        var colors = new Color[words.Count];
        for (int i = 0; i < words.Count; i++)
        {
            ColorRgb rgb = SnesPalette.ToRgb(Convert.ToUInt16(words[i], 16));
            colors[i] = new Color(rgb.R, rgb.G, rgb.B);
        }

        return colors;
    }

    [Flags]
    private enum TileFlip
    {
        None = 0,
        Horizontal = 1,
        Vertical = 2
    }
}
