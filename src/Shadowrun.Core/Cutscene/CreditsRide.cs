namespace Shadowrun.Core.Cutscene;

/// <summary>The credits: the helicopter flies on over the city while the pages of names come and go.</summary>
public sealed class CreditsRide : SceneMotion
{
    /// <summary>The picture rows a page is shown and hidden in. Their order is mixed.</summary>
    public const int TextTop = 76;
    public const int TextRows = 64;

    private const int PageWait = 500;
    private const int ShowsFrom = 436;
    private const int SecondRowDelay = 0x23;
    private const int GroundRow = 8;
    private const int SkyRowsBelowSpeed = 6;
    private const int NearCityRows = 40;
    private const int CityMask = 0x1FF;

    private readonly bool[] _rowShown = new bool[TextRows];
    private int _pageWait = PageWait;
    private int _city;
    private int _skyRows = 1;
    private int _farRow;

    public CreditsRide(CutsceneScene scene, bool mirrored)
        : base(scene, mirrored, topSpeed: 0x40, speedUp: 1, slowDown: 1)
    {
    }

    /// <summary>The page to draw. After the last page it goes one past the end.</summary>
    public int Page { get; private set; }

    public override (int X, int Y) Jake => (76, 89);
    public override int WindowEdge => 40;
    public override int FarRow => _farRow;
    protected override int SoundVoices => 0;

    // The cartridge forgets the buttons on every frame of this scene before it looks at them.
    protected override bool CanSkip => false;

    /// <summary>Whether the text shows in a picture row.</summary>
    public bool TextShown(int row) => (uint)(row - TextTop) < TextRows && _rowShown[row - TextTop];

    /// <summary>The sky stands still, and the band below it moves twice as fast as the rest.</summary>
    public override int FarColumn(int row) =>
        row < _skyRows ? 0
        : row < _skyRows + NearCityRows ? _city * 2
        : _city;

    private protected override void Advance()
    {
        int city = Distance >> 7;
        _city = Mirrored ? city ^ CityMask : city;
        _skyRows = Math.Max(Speed - SkyRowsBelowSpeed, 1);
        _farRow = GroundRow - Speed;
        TurnPage();
    }

    private protected override void Close() => StopSong();

    private void TurnPage()
    {
        if (_pageWait == 0)
        {
            _pageWait = PageWait;
            Array.Clear(_rowShown);
            Page++;
            return;
        }

        _pageWait--;
        if (_pageWait >= ShowsFrom)
        {
            SetRows(_pageWait - ShowsFrom, shown: true);
        }
        else if (_pageWait < TextRows)
        {
            SetRows(_pageWait, shown: false);
        }
    }

    /// <summary>Changes one row a frame, and early on a second one that the first pass reaches later.</summary>
    private void SetRows(int wait, bool shown)
    {
        _rowShown[MixedRow(wait)] = shown;
        if (wait + SecondRowDelay >= TextRows)
        {
            _rowShown[MixedRow(wait + SecondRowDelay)] = shown;
        }
    }

    /// <summary>Counts down through the even rows, then the odd ones.</summary>
    private static int MixedRow(int wait)
    {
        int row = wait ^ (TextRows - 1);
        return (row * 2 + (row >= TextRows / 2 ? 1 : 0)) & (TextRows - 1);
    }
}
