namespace Shadowrun.Core.Ui;

public enum WindowPalette
{
    Menu = 0,
    Speech = 0x400,
    Message = 0x800
}

public readonly record struct WindowCells(int Left, int Top, int Columns, int Rows, WindowPalette Palette)
{
    public int PixelX => Left * 8;
    public int PixelY => Top * 8;
    public int PixelWidth => Columns * 8;
    public int PixelHeight => Rows * 8;
    public int TextPixelWidth => Math.Max(0, (Columns - 2) * 8);
    public int TextPixelX => (Left + 1) * 8;
    public int TextPixelY => (Top + 1) * 8;
}

public sealed class NoticeWindow
{
    public required WindowCells Window { get; init; }
    public required string Text { get; init; }
    public required IReadOnlyList<string> Lines { get; init; }
    public int Frames { get; set; }

    public const int NoSlot = -1;

    /// <summary>One of the four places for notices, or <see cref="NoSlot"/> for a window that waits for a button.</summary>
    public int Slot { get; init; } = NoSlot;

    /// <summary>Stops the game until its frames have passed and a button is pressed.</summary>
    public bool WaitsForButton { get; init; }
}

public static class WindowLayout
{
    /// <summary>The window cells start one line above the picture, so everything in them is drawn this much higher.</summary>
    public const int HiddenLines = 1;
    public const int NoticeSlots = 4;
    public const int TalkTextStartPixel = 0x54;
    public const int PartnerPortraitX = 26;
    public const int PartnerPortraitY = 27;
    public const int JakePortraitX = 166;
    public const int JakePortraitY = 132;
    public const int TalkMenuColumn = 2;
    public const int TalkMenuRow = 4;
    public const int AskVisibleRows = 9;
    public const int JakePortraitDialog = 0x4B;
    public const int JakeAlternatePortraitDialog = 0x4C;
    public const int PartyFirstRow = 2;
    public const int PartyHealthColumn = 0x0B;
    public const int PartyHealthMaximumColumn = 0x0E;
    public const int PartyMagicPointsColumn = 0x14;
    public const int PartyMagicPointMaximumColumn = 0x17;
    public const int StatusLabelColumn = 1;
    public const int StatusValueColumn = 0x0A;
    public const int StatusCountColumn = 0x0C;
    public const int SkillValueColumn = 11;
    public const int StatusBodyRow = 0x0B;
    public const int StatusMagicRow = 0x0C;
    public const int StatusStrengthRow = 0x0D;
    public const int StatusCharismaRow = 0x0E;
    public const int StatusHealthRow = 0x0B;
    public const int StatusMagicPointsRow = 0x0C;
    public const int StatusKarmaRow = 0x10;
    public const int StatusMoneyRow = 0x12;
    public const int StatusSpellRow = 0x14;
    public const int StatusWeaponRow = 0x15;
    public const int StatusArmorRow = 0x16;

    public static readonly WindowCells TalkText = new(1, 1, 30, 13, WindowPalette.Menu);
    public static readonly WindowCells TalkMenu = new(1, 14, 30, 13, WindowPalette.Menu);
    public static readonly WindowCells AskList = new(6, 15, 14, 11, WindowPalette.Menu);
    public static readonly WindowCells StatusSheet = new(1, 1, 30, 26, WindowPalette.Menu);
    public static readonly WindowCells StatusMenu = new(21, 3, 8, 9, WindowPalette.Menu);
    public static readonly WindowCells InventoryList = new(14, 15, 15, 8, WindowPalette.Menu);
    public static readonly WindowCells TooFar = new(2, 2, 12, 3, WindowPalette.Menu);
    public static readonly WindowCells NotEnoughSpellPoints = new(11, 20, 19, 3, WindowPalette.Menu);
    public static readonly WindowCells NoSpell = new(2, 23, 15, 3, WindowPalette.Menu);
    public static readonly WindowCells Unarmed = new(2, 23, 18, 3, WindowPalette.Menu);
    public static readonly WindowCells TargetNotVisible = new(6, 6, 20, 4, WindowPalette.Menu);
    public static readonly WindowCells HarmlessWarning = new(6, 6, 20, 4, WindowPalette.Menu);
    public static readonly WindowCells HarmlessPenalty = new(4, 4, 25, 4, WindowPalette.Menu);
    public static readonly WindowCells CortexBomb = new(8, 2, 17, 4, WindowPalette.Menu);
    public static readonly WindowCells SleepMenu = new(10, 10, 12, 5, WindowPalette.Menu);
    public static readonly WindowCells SaveRefused = new(10, 10, 14, 6, WindowPalette.Menu);
    public static readonly WindowCells KarmaBalance = new(3, 5, 11, 3, WindowPalette.Menu);
    public static readonly WindowCells KarmaCategory = new(3, 8, 11, 6, WindowPalette.Menu);
    public static readonly WindowCells KarmaTitle = new(14, 5, 16, 3, WindowPalette.Menu);
    public static readonly WindowCells KarmaList = new(14, 8, 16, 9, WindowPalette.Menu);
    public static readonly WindowCells NotEnoughKarma = new(14, 2, 16, 3, WindowPalette.Menu);

    public static WindowCells Clamp(int left, int top, int columns, int rows, int palette)
    {
        columns = Math.Max(columns, 3);
        rows = Math.Max(rows, 3);
        if (left < 1)
        {
            left = 1;
        }

        int maxLeft = 0x1F - columns;
        if (left > maxLeft)
        {
            left = maxLeft;
        }

        if (top < 1)
        {
            top = 1;
        }

        int maxTop = 0x1B - rows;
        if (top > maxTop)
        {
            top = maxTop;
        }

        WindowPalette windowPalette = palette switch
        {
            (int)WindowPalette.Speech => WindowPalette.Speech,
            (int)WindowPalette.Message => WindowPalette.Message,
            _ => WindowPalette.Menu
        };
        return new WindowCells(left, top, columns, rows, windowPalette);
    }

    /// <summary>The frame, the heading, and a blank row, then one row for each party member.</summary>
    public static WindowCells PartySheet(int members) =>
        Clamp(1, 1, 30, members + 4, (int)WindowPalette.Menu);

    /// <summary>The frame, then Exit and one row for each known spell.</summary>
    public static WindowCells MagicList(int rows) =>
        Clamp(11, 15, 18, rows + 2, (int)WindowPalette.Menu);

    public static WindowCells SkillPage(int rows) =>
        Clamp(13, 12, 15, rows + 2, (int)WindowPalette.Menu);

    public static WindowCells CyberPage(int rows) =>
        Clamp(17, 16, 12, rows + 2, (int)WindowPalette.Menu);

    public static WindowCells ActionMenu(int rows) =>
        Clamp(12, 3, 11, rows + 2, (int)WindowPalette.Menu);

    /// <summary>The name of what the pointer is on. It ends one cell short of the right edge.</summary>
    public static WindowCells NameTag(int textWidth)
    {
        int columns = (textWidth + 24) / 8;
        return Clamp(30 - columns, 23, columns, 3, (int)WindowPalette.Message);
    }

    /// <summary>The host's own pause tag, in the top right corner.</summary>
    public static WindowCells PauseTag(int textWidth)
    {
        int columns = (textWidth + 24) / 8;
        return Clamp(30 - columns, 1, columns, 3, (int)WindowPalette.Message);
    }

    public static WindowCells KarmaGain(int gain) =>
        Clamp(10, 2, gain >= 10 ? 10 : 9, 3, (int)WindowPalette.Menu);

    public static int TalkTextX => TalkText.TextPixelX + TalkTextStartPixel;

    public static int TalkTextWidth => TalkText.TextPixelWidth - TalkTextStartPixel;

    /// <summary>First visible row of a list that moves by whole pages.</summary>
    public static int PageStart(int selection, int visibleRows) =>
        selection <= 0 ? 0 : selection / visibleRows * visibleRows;
}
