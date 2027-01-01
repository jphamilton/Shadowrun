namespace Shadowrun.Core.Frontend;

public enum FrontendPicture
{
    None,
    Legal,
    Publishers,
    Prologue,
    City,
    Tower,
    Menu,

    /// <summary>The title city with the sprites of the ending.</summary>
    Ending
}

public readonly record struct TitleFire(int Cell, int X, int Y, bool Ember, bool SecondPalette = false);

public readonly record struct FrontendText(int Column, int Row, string Text, FrontendTextColour Colour);

public enum FrontendTextColour
{
    Normal,
    Disabled,
    Chosen
}

/// <summary>What the front end shows this frame.</summary>
public sealed class FrontendView
{
    public const int FullBrightness = 15;
    public const int MenuPaletteColours = 64;
    public const int GlowCount = 4;

    public FrontendPicture Picture { get; internal set; }

    /// <summary>0 is black and 15 is full brightness.</summary>
    public int Brightness { get; internal set; }

    /// <summary>The prologue lines that have entered, and how far they have scrolled.</summary>
    public int PrologueLines { get; internal set; }
    public int PrologueScroll { get; internal set; }

    /// <summary>The first visible row of the letterbox, and how many rows it shows.</summary>
    public int BandTop { get; internal set; }
    public int BandRows { get; internal set; }

    /// <summary>City pan in pixels. The middle layer moves a quarter as far and the sky an eighth.</summary>
    public int Pan { get; internal set; }

    /// <summary>The two city sections the near layer holds: left and right, then top and bottom for the tower.</summary>
    public int FirstSection { get; internal set; }
    public int SecondSection { get; internal set; }
    public IReadOnlyList<TitleFire> Fires { get; internal set; } = [];

    public int TowerScroll { get; internal set; }
    public int BackdropScroll { get; internal set; }

    /// <summary>Whether the skyline, sky, and fires are still drawn behind the tower.</summary>
    public bool BackdropVisible { get; internal set; }
    public bool BackdropBlack { get; internal set; }

    /// <summary>The vertical offset of the logo's shadow on the tower, or null while there is none.</summary>
    public int? ShadowOffset { get; internal set; }

    public ushort[] MenuPalette { get; } = new ushort[MenuPaletteColours];
    public bool LogoVisible { get; internal set; }
    public bool GlowVisible { get; internal set; }
    public int[] GlowFrames { get; } = new int[GlowCount];
    public IReadOnlyList<FrontendText> Text { get; internal set; } = [];

    /// <summary>The text row that is flashing after a choice, or -1.</summary>
    public int ChosenRow { get; internal set; } = -1;
}
