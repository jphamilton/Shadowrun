namespace Shadowrun.Core.Ui;

/// <summary>
/// Opens the portraits of a talk or a status sheet from their middle columns to both sides, and closes them
/// the same way. Nothing else of the window goes on meanwhile.
/// </summary>
/// <param name="loadFrames">Frames the windows are open before the portraits start to show.</param>
/// <param name="narrowsToClose">A status portrait stays whole for as long as closing takes, and then goes.</param>
public sealed class PortraitWipe(int loadFrames, bool narrowsToClose = true)
{
    public const int OpenFrames = 11;
    public const int CloseFrames = 15;
    public const int FullHalfWidth = 32;

    // Measured in the running game: see "Portraits" in docs/behavior.md.
    public const int TalkLoadFrames = 13;
    public const int JakeSheetLoadFrames = 62;
    public const int RunnerSheetLoadFrames = 53;

    private const int FirstHalfWidth = 2;
    private const int Widening = 3;
    private const int GoneFrame = 11;
    private const int WindowClosedFrame = 13;

    private int _frame;

    public bool Closing { get; private set; }
    public bool Opened => !Closing && _frame >= loadFrames + OpenFrames;
    public bool Closed => Closing && _frame >= CloseFrames;

    /// <summary>The menu window of a talk, or the sheet, goes a little before the game does.</summary>
    public bool WindowClosed => Closing && _frame >= WindowClosedFrame;

    /// <summary>Pixel columns shown on each side of the middle of a portrait.</summary>
    public int HalfWidth
    {
        get
        {
            if (Closing)
            {
                return _frame >= GoneFrame ? 0
                    : _frame == 0 || !narrowsToClose ? FullHalfWidth
                    : FullHalfWidth - 1 - (_frame - 1) * Widening;
            }

            int wide = _frame - loadFrames;
            return wide <= 0 ? 0 : Math.Min(FullHalfWidth, FirstHalfWidth + (wide - 1) * Widening);
        }
    }

    public void Tick() => _frame++;

    public void Close()
    {
        Closing = true;
        _frame = 0;
    }
}
