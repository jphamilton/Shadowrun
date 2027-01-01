namespace Shadowrun.Core.Matrix;

/// <summary>Types the Matrix messages onto a scrolling page, one queued text after another.</summary>
public sealed class MatrixConsole(IReadOnlyList<string> texts)
{
    public const int Columns = 32;
    public const int Rows = 32;
    public const int RowPixels = 8;
    public const int FirstColumn = 2;
    public const int NewLineFrames = 3;
    public const int CursorBlinkFrames = 8;
    public const int TextBlinkFrames = 16;

    private const int QueueSize = 8;
    private const int ClearedRowAhead = 29;
    private const int IcDigitPosition = 8;
    private const char NewLine = '\u0004';
    private const char Wait = '\u0005';
    private const char StepBack = '\u0006';

    private readonly char[] _letters = new char[Columns * Rows];
    private readonly byte[] _colours = new byte[Columns * Rows];
    private readonly int[] _queue = new int[QueueSize];
    private int _firstQueued;
    private int _nextQueued;
    private int _textIndex;
    private int _position;
    private int _wait;
    private int _line;
    private int _visibleLines;
    private int _lettersPerFrame;
    private byte _colour;
    private bool _typing;
    private bool _cursorTurn;
    private bool _textTurn;

    public int Scroll { get; private set; }

    /// <summary>The cell the cursor stands on, counted along the rows.</summary>
    public int Cursor { get; private set; }

    /// <summary>Null until the first blink, while the cursor still has its loaded colour.</summary>
    public bool? CursorLit { get; private set; }

    /// <summary>The same for text in the third colour.</summary>
    public bool? BlinkingTextLit { get; private set; }

    /// <summary>The number the text about nearby IC shows.</summary>
    public int IcCount { get; set; }

    /// <summary>A letter and its colour, 0 to 2. Letter 0 is an empty cell.</summary>
    public (char Letter, byte Colour) this[int cell] => (_letters[cell], _colours[cell]);

    public string Row(int row) =>
        new string(_letters, row * Columns, Columns).Replace('\0', ' ').Trim();

    /// <summary>Empties the queue and the page, and starts at the top.</summary>
    public void Reset(int visibleLines, int lettersPerFrame)
    {
        Array.Clear(_letters);
        Array.Clear(_colours);
        _firstQueued = _nextQueued = 0;
        _typing = false;
        _wait = 1;
        _line = 0;
        _colour = 0;
        _visibleLines = visibleLines;
        _lettersPerFrame = lettersPerFrame;
        _cursorTurn = _textTurn = false;
        Scroll = 0;
        Cursor = FirstColumn;
    }

    public void Queue(int text)
    {
        _queue[_nextQueued] = text;
        _nextQueued = (_nextQueued + 1) % QueueSize;
    }

    /// <summary>Types for one frame. Returns false when nothing is left to type.</summary>
    public bool Type()
    {
        if (!_typing)
        {
            if (_firstQueued != _nextQueued)
            {
                _textIndex = _queue[_firstQueued];
                _firstQueued = (_firstQueued + 1) % QueueSize;
                _position = 0;
                _wait = 1;
            }

            _typing = true;
        }

        _wait--;
        if (_wait != 0)
        {
            return true;
        }

        _wait = 1;
        return TypeLetters();
    }

    /// <summary>Blinks the colours and clears the row that is about to scroll in.</summary>
    public void Refresh(int frame)
    {
        if (frame % TextBlinkFrames == 0)
        {
            BlinkingTextLit = _textTurn;
            _textTurn = !_textTurn;
        }

        if (frame % CursorBlinkFrames == 0)
        {
            CursorLit = _cursorTurn;
            _cursorTurn = !_cursorTurn;
        }

        int row = (Scroll / RowPixels + ClearedRowAhead) % Rows;
        Array.Clear(_letters, row * Columns, Columns);
        _letters[Cursor] = '\0';
    }

    private bool TypeLetters()
    {
        string text = texts[_textIndex];
        int left = _lettersPerFrame;
        while (_position < text.Length)
        {
            char code = text[_position++];
            switch (code)
            {
                case < NewLine:
                    _colour = (byte)(code - 1);
                    break;
                case NewLine:
                    StartLine();
                    _wait = NewLineFrames;
                    return true;
                case Wait:
                    _wait = text[_position++];
                    return true;
                case StepBack:
                    Cursor--;
                    return true;
                default:
                    Put(code);
                    left--;
                    if (left == 0)
                    {
                        return true;
                    }

                    break;
            }
        }

        _typing = false;
        return _firstQueued != _nextQueued;
    }

    private void Put(char letter)
    {
        bool isCount = _textIndex == MatrixEngine.TextFoundIc && _position - 1 == IcDigitPosition;
        _letters[Cursor] = isCount ? (char)('0' + IcCount) : letter;
        _colours[Cursor] = _colour;
        Cursor = (Cursor + 1) % _letters.Length;
    }

    private void StartLine()
    {
        Cursor = (Cursor / Columns + 1) % Rows * Columns + FirstColumn;
        _line++;
        if (_line >= _visibleLines)
        {
            _line = _visibleLines;
            Scroll += RowPixels;
        }
    }
}
