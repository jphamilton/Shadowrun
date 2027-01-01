using Microsoft.Xna.Framework;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Keywords;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.Status;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;
using Shadowrun.Host;

namespace Shadowrun.Tests;

public class UiTests
{
    [Fact]
    public void Font_Width_MeasuresTooFarAwayAndBoldHitmen()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(
            TextLayout.Measure("Too far away.", assets.Font.Widths),
            TextLayout.Measure("Too far away."));
        Assert.Equal(
            TextLayout.Measure("hitmen", assets.Font.Widths) + "hitmen".Length + 1,
            TextLayout.Measure("|hitmen", assets.Font.Widths));
        Assert.Equal(0, assets.Font.Widths['|']);
        Assert.Equal(
            TextLayout.Measure("|hitmen", assets.Font.Widths) + TextLayout.Measure(" now", assets.Font.Widths),
            TextLayout.Measure("|hitmen now", assets.Font.Widths));
    }

    [Fact]
    public void Font_Glyph_PlacesRightAlignedRowsAtPen()
    {
        GameAssets assets = GameAssets.Load();

        // 'A' row 0 is 0E, advance 6: shifted left by 2 -> 38 (first pixel in pen column 2).
        Assert.Equal(0x38, GameFont.PlaceRow(assets.Font.Glyphs['A'][0], 6, bold: false));
        // 'i' row 3 is 01, advance 3: shifted left by 5 -> 20 (pen column 2, not 7).
        Assert.Equal(0x20, GameFont.PlaceRow(assets.Font.Glyphs['i'][3], 3, bold: false));
        // Bold ORs a copy one pixel left, then shifts by 8 - (width + 1).
        Assert.Equal(0x30, GameFont.PlaceRow(0x01, 4, bold: true));
    }

    [Fact]
    public void Text_Wrap_SplitsMorgueOpeningAndHitmenLines()
    {
        GameAssets assets = GameAssets.Load();
        WindowCells opening = WindowLayout.Clamp(2, 2, 21, 4, 0x400);
        IReadOnlyList<string> openingLines = TextLayout.Wrap(
            assets.TextNumbers[59],
            opening.TextPixelWidth,
            assets.Font.Widths);
        string hitmen = assets.Lines.Single(line => line.Contains("|hitmen", StringComparison.Ordinal));
        IReadOnlyList<string> hitmenLines = TextLayout.Wrap(
            hitmen,
            WindowLayout.TalkTextWidth,
            assets.Font.Widths);

        Assert.Equal("Brain burnt. They say some gang geeked him.", assets.TextNumbers[59]);
        Assert.True(openingLines.Count > 1);
        Assert.All(openingLines, line => Assert.True(TextLayout.Measure(line, assets.Font.Widths) <= opening.TextPixelWidth));
        Assert.Equal(140, WindowLayout.TalkTextWidth);
        Assert.Contains(hitmenLines, line => line.Contains("|hitmen", StringComparison.Ordinal));
        Assert.All(hitmenLines, line => Assert.True(TextLayout.Measure(line, assets.Font.Widths) <= WindowLayout.TalkTextWidth));
    }

    [Fact]
    public void Notice_MorgueOpening_KeepsScriptWindowAndAllowsASecondNotice()
    {
        GameSession session = LoadMorgue();
        NoticeWindow? first = null;
        for (int frame = 0; frame < 180; frame++)
        {
            session.Tick(Idle());
            if (session.Notices.Count > 0)
            {
                first = session.Notices[0];
                break;
            }
        }

        Assert.NotNull(first);
        Assert.Equal(2, first.Window.Left);
        Assert.Equal(2, first.Window.Top);
        Assert.Equal(21, first.Window.Columns);
        Assert.Equal(4, first.Window.Rows);
        Assert.Equal(WindowPalette.Speech, first.Window.Palette);
        Assert.Equal("Brain burnt. They say some gang geeked him.", first.Text);
        Assert.True(first.Lines.Count > 1);

        NoticeWindow? second = null;
        for (int frame = 0; frame < 240; frame++)
        {
            session.Tick(Idle());
            if (session.Notices.Count >= 2)
            {
                second = session.Notices.First(notice => notice.Text != first.Text);
                break;
            }
        }

        Assert.NotNull(second);
        Assert.NotEqual(first.Text, second.Text);
        Assert.True(session.Notices.Count >= 2);
    }

    [Fact]
    public void Morgue_JakeWakes_SpeaksInGreenWindows()
    {
        GameSession session = ScriptNativeTests.LoadNewGame();
        for (int frame = 0; frame < 6000 && session.Notice != "Oh, Ooooh my head."; frame++)
        {
            session.Tick(Idle());
        }

        Assert.Equal("Oh, Ooooh my head.", session.Notice);
        WindowCells window = session.Notices[^1].Window;
        Assert.Equal(WindowPalette.Message, window.Palette);
        var fills = new List<(int X, int Y, int Width, Color Colour)>();
        new OverlayPainter(GameAssets.Load(), (x, y, width, _, colour) => fills.Add((x, y, width, colour))).Draw(session);

        // Colours 0080 and 1665, as the game shows them.
        Assert.Contains((window.PixelX, window.PixelY - 1, window.PixelWidth, new Color(0x00, 0x21, 0x00)), fills);
        Assert.Contains(fills, fill => fill.Colour == new Color(0x29, 0x9C, 0x29));
    }

    [Theory]
    [InlineData(0, WindowPalette.Menu)]
    [InlineData(0x400, WindowPalette.Speech)]
    [InlineData(0x800, WindowPalette.Message)]
    public void Window_Attribute_PicksThePalette(int attribute, WindowPalette expected) =>
        Assert.Equal(expected, WindowLayout.Clamp(2, 2, 21, 4, attribute).Palette);

    [Theory]
    [InlineData(200, 200, 0, 10, 16, 7)]
    [InlineData(100, 200, 5, 5, 8, 7)]
    [InlineData(30, 30, 0, 1, 16, 21)]
    [InlineData(20, 30, 0, 0, 12, 21)]
    [InlineData(12, 30, 1, 0, 8, 21)]
    [InlineData(10, 30, 1, 0, 8, 21)]
    [InlineData(5, 30, 1, 0, 8, 19)]
    [InlineData(0, 30, 1, 0, 8, 17)]
    public void HealthBar_LosesTwentyHealthACellFromTheRight(
        int health, int max, int emptyCells, int fullCells, int rightmost, int leftEnd)
    {
        BarCell[] middle = HealthBar.Cells(health, max).Where(cell => cell.Row == 2).ToArray();

        Assert.Equal(new BarCell(30, 2, 7, FlipX: true, FlipY: false), middle[0]);
        Assert.Equal(max / 20 + 2, middle.Length);
        Assert.Equal(29 - max / 20, middle[^1].Column);
        Assert.Equal(rightmost, middle[1].Tile);
        Assert.Equal(leftEnd, middle[^1].Tile);
        Assert.Equal(fullCells, middle.Count(cell => cell.Tile == 16));
        Assert.Equal(emptyCells, middle.Count(cell => cell.Tile == 8));
    }

    [Fact]
    public void Frame_AndHealthBar_AreDrawnWhereTheGameShowsThem()
    {
        GameSession session = LoadMorgue();
        Assert.True(session.HealthBarShown);
        Color[] screen = PaintFrame(session);
        var grey = new Color(0x84, 0x84, 0x84);
        var red = new Color(0xB5, 0x31, 0x00);

        Assert.Equal(grey, screen[6 * 256 + 128]);
        Assert.Equal(grey, screen[215 * 256 + 128]);
        Assert.Equal(grey, screen[100 * 256 + 7]);
        Assert.Equal(grey, screen[100 * 256 + 248]);
        Assert.Equal(Color.Black, screen[223 * 256 + 128]);
        Assert.Equal(Color.Transparent, screen[7 * 256 + 128]);
        Assert.Equal(grey, screen[14 * 256 + 236]);
        Assert.Equal(red, screen[15 * 256 + 236]);
        Assert.Equal(red, screen[22 * 256 + 236]);
        Assert.Equal(grey, screen[23 * 256 + 236]);
    }

    [Fact]
    public void HealthBar_GoesAwayWhenAScriptTakesTheGlove()
    {
        GameSession session = LoadMorgue();

        session.CallNative(0x45, [], session.StartScript(0, [], 0));

        Assert.False(session.HealthBarShown);
        Assert.Equal(Color.Transparent, PaintFrame(session)[15 * 256 + 236]);
    }

    private static Color[] PaintFrame(GameSession session)
    {
        var screen = new Color[256 * 224];
        new OverlayPainter(GameAssets.Load(), (x, y, width, height, colour) =>
        {
            for (int row = Math.Max(0, y); row < Math.Min(224, y + height); row++)
            {
                for (int column = x; column < x + width; column++)
                {
                    screen[row * 256 + column] = colour;
                }
            }
        }).DrawFrame(session);
        return screen;
    }

    [Fact]
    public void NameTag_IsAGreenWindowEndingAtCellThirty()
    {
        // 48 pixels of text and 24 for the frame and rounding make 9 cells.
        Assert.Equal(new WindowCells(21, 23, 9, 3, WindowPalette.Message), WindowLayout.NameTag(48));
        Assert.Equal(new WindowCells(20, 23, 10, 3, WindowPalette.Message), WindowLayout.NameTag(56));
    }

    [Fact]
    public void Talk_Windows_UsePortraitDialogsAndAlternateJake()
    {
        GameSession session = LoadMorgue();
        session.OpenConversation(partnerSlot: 1, dialogIndex: 78);
        session.WaitForPortraits();

        Assert.Equal(WindowLayout.TalkText, session.Conversation?.TextWindow);
        Assert.Equal(WindowLayout.TalkMenu, session.Conversation?.MenuWindow);
        Assert.Equal(WindowLayout.JakePortraitDialog, session.Conversation?.JakePortraitDialog);
        Assert.Equal(78, session.Conversation?.Dialog);
        Assert.Equal(0x54, WindowLayout.TalkTextStartPixel);
        Assert.Equal(100, WindowLayout.TalkTextX);

        session.State.Jake.AlternatePortrait = true;
        session.OpenConversation(partnerSlot: 1, dialogIndex: 78);
        session.WaitForPortraits();
        Assert.Equal(WindowLayout.JakeAlternatePortraitDialog, session.Conversation?.JakePortraitDialog);
    }

    [Fact]
    public void Talk_AskLoneStar_ShowsYesNoOverTheTalkWindows()
    {
        GameSession session = LoadMorgue();
        session.State.Keywords.Learn((KeywordId)29);
        session.State.Inventory.AddNuyen(150);
        session.OpenConversation(partnerSlot: 1, dialogIndex: 16);
        session.WaitForPortraits();
        for (int frame = 0; frame < 80 && session.Conversation!.Phase == ConversationPhase.Greeting; frame++)
        {
            session.Tick(Idle());
        }

        session.Tick(Idle() with { MenuDelta = 2 });
        session.Tick(Idle() with { Confirm = true });
        Assert.Equal(ConversationPhase.Ask, session.Conversation!.Phase);
        session.Tick(Idle() with { MenuDelta = session.Conversation.AskKeys.ToList().IndexOf(29) });
        session.Tick(Idle() with { Confirm = true });
        for (int frame = 0; frame < 10 && session.ChoiceMenu is null; frame++)
        {
            session.Tick(Idle());
        }

        Assert.StartsWith("So you wanna play Rent-A-Cop!", session.Conversation.Line, StringComparison.Ordinal);
        Assert.Equal(new WindowCells(24, 9, 6, 4, WindowPalette.Menu), session.ChoiceMenu!.Window);
        AssertPaintedOverTalk(session, session.ChoiceMenu.Window);

        session.Tick(Idle() with { Confirm = true });
        Assert.Null(session.ChoiceMenu);
        Assert.Equal(0u, session.State.Inventory.Nuyen);
    }

    [Fact]
    public void Talk_ScriptNotice_LiesOverTheTalkWindows()
    {
        GameSession session = LoadMorgue();
        session.OpenConversation(partnerSlot: 1, dialogIndex: 16);
        session.WaitForPortraits();

        session.CallNative(0xC7, [2, 2, 12, 3, 0, 0, 60], session.StartScript(0, [], 0));

        AssertPaintedOverTalk(session, Assert.Single(session.Notices).Window);
    }

    private static void AssertPaintedOverTalk(GameSession session, WindowCells window)
    {
        var fills = new List<(int, int, int, int)>();
        new OverlayPainter(GameAssets.Load(), (x, y, width, height, _) => fills.Add((x, y, width, height))).Draw(session);
        int talk = Math.Max(fills.IndexOf(Area(WindowLayout.TalkText)), fills.IndexOf(Area(WindowLayout.TalkMenu)));
        Assert.True(talk >= 0);
        Assert.True(fills.IndexOf(Area(window)) > talk);

        static (int, int, int, int) Area(WindowCells cells) =>
            (cells.PixelX, cells.PixelY - 1, cells.PixelWidth, cells.PixelHeight);
    }

    [Fact]
    public void Text_Wrap_ExactFitMovesToTheNextLine()
    {
        // "aa" is 12 pixels and the space is 6, so "aa aa" is 30.
        Assert.Equal(["aa", "aa"], TextLayout.Wrap("aa aa", 30));
        Assert.Equal(["aa aa"], TextLayout.Wrap("aa aa", 31));
    }

    [Fact]
    public void Talk_Portraits_SitClearOfTheTextInTheirOwnWindows()
    {
        Assert.Equal((26, 27), (WindowLayout.PartnerPortraitX, WindowLayout.PartnerPortraitY));
        Assert.Equal((166, 132), (WindowLayout.JakePortraitX, WindowLayout.JakePortraitY));
        Assert.True(WindowLayout.PartnerPortraitX + 64 <= WindowLayout.TalkTextX);
        Assert.True(WindowLayout.JakePortraitY >= WindowLayout.TalkMenu.PixelY);
    }

    [Fact]
    public void Talk_AskList_MovesByNineRowPages()
    {
        Assert.Equal(new WindowCells(6, 15, 14, 11, WindowPalette.Menu), WindowLayout.AskList);
        Assert.Equal(0, WindowLayout.PageStart(8, WindowLayout.AskVisibleRows));
        Assert.Equal(9, WindowLayout.PageStart(9, WindowLayout.AskVisibleRows));
        Assert.Equal(18, WindowLayout.PageStart(20, WindowLayout.AskVisibleRows));
    }

    [Fact]
    public void Talk_EveryLine_FitsTheElevenRowsOfItsWindow()
    {
        GameAssets assets = GameAssets.Load();
        string[] texts = [.. assets.Dialogs.SelectMany(dialog => dialog.Entries).Select(entry => entry.Text)];

        Assert.Equal(731, texts.Length);
        Assert.All(texts, text => Assert.InRange(
            TextLayout.Wrap(text, WindowLayout.TalkTextWidth, assets.Font.Widths).Count, 1, 11));
    }

    [Fact]
    public void Status_Money_HasCommasAndTheNuyenSign()
    {
        Assert.Equal("0\r", StatusText.Nuyen(0));
        Assert.Equal("999\r", StatusText.Nuyen(999));
        Assert.Equal("1,234,567\r", StatusText.Nuyen(1234567));
    }

    [Fact]
    public void Status_Sheet_UsesCartridgeRowsAndMenuWindow()
    {
        GameSession session = LoadMorgue();
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenStatus: true));
        session.WaitForPortraits();

        Assert.NotNull(session.StatusView);
        Assert.Equal(new WindowCells(1, 1, 30, 26, WindowPalette.Menu), session.StatusView.SheetWindow);
        Assert.Equal(WindowLayout.StatusMenu, session.StatusView.MenuWindow);
        Assert.Equal(WindowLayout.JakePortraitDialog, session.StatusView.PortraitDialog);
        Assert.Equal(0x0B, WindowLayout.StatusBodyRow);
        Assert.Equal(0x0A, WindowLayout.StatusValueColumn);
        Assert.Equal(0x0C, WindowLayout.StatusCountColumn);
        Assert.Contains(session.StatusView.Sheet, row => row is { Label: "Body", Value: "3", Row: 0x0B, ValueColumn: 0x0A });
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);

    private static GameSession LoadMorgue()
    {
        GameAssets assets = GameAssets.Load();
        LocationEntry spawn = assets.Locations.Entries[GameState.NewGameLocationId];
        LocationHeader header = assets.GetLocation(GameState.NewGameLocationId);
        CameraBox? box = header.Camera is LocationCamera camera
            ? new CameraBox(camera.Min0, camera.Max0, camera.Min1, camera.Max1)
            : null;
        var world = new Overworld(
            GameState.NewGameLocationId,
            spawn.Facing,
            spawn.X,
            spawn.Y,
            spawn.Z,
            WalkCollisionTests.Build(assets, GameState.NewGameLocationId, assets.Morgue),
            box,
            objects: ObjectPlacement.Place(
                header.Actors.Select(actor => new HeaderActor(actor.X, actor.Y, actor.Flags, actor.Actor)).ToArray(),
                assets.Actors.Select(actor => new ActorDefinition(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script)).ToArray(),
                assets.Kinds.Select(kind => new KindDefinition(
                    kind.Index,
                    kind.Name,
                    kind.Flags,
                    new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight))).ToArray(),
                assets.NewGameObjectPool,
                WorldFlags.NewGameProgress,
                spawn.X,
                spawn.Y,
                spawn.Z));
        return new GameSession(
            GameState.CreateNewGame(),
            world,
            new ScriptCatalog(assets.Scripts.Select(script => new ScriptProgram(
                script.Index,
                script.ScratchBytes,
                script.StackBytes,
                script.ArgumentBytes,
                script.ReturnBytes,
                script.Bytecode)).ToArray()),
            new ConversationBook(assets.Dialogs.Select(dialog => new ConversationDialog(
                dialog.Index,
                dialog.Entries.Select(entry => new ConversationEntry(
                    entry.Key,
                    entry.LearnedKeywords,
                    entry.ScriptId,
                    entry.Text)).ToArray(),
                dialog.Music,
                dialog.MirrorPortrait)).ToArray()),
            assets.Lines,
            assets.Keywords,
            assets.TextNumbers,
            header.Points.Select(point => (point.X, point.Y, point.Z)).ToArray(),
            assets.Actors.Select(actor => new ActorDefinition(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script)).ToArray(),
            assets.Kinds.Select(kind => new KindDefinition(
                kind.Index,
                kind.Name,
                kind.Flags,
                new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight))).ToArray(),
            assets.Locations.Entries.Select(entry => entry.HeaderIndex ?? 0xFFFF).ToArray(),
            assets.NewGameObjectPool,
            fontWidths: assets.Font.Widths,
            waveTable: assets.WaveTable,
            actionTimings: assets.ActionTimings, pictures: assets.PictureOf);
    }
}
