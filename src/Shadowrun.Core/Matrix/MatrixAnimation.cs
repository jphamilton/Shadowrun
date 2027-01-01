namespace Shadowrun.Core.Matrix;

/// <summary>A sprite on the Matrix grid. The position is the top left pixel on the screen.</summary>
public readonly record struct MatrixSprite(int X, int Y, int Picture, bool IsPersona);

/// <summary>Steps through the pictures of one Matrix sprite.</summary>
internal sealed class MatrixAnimation(IReadOnlyList<int> pictures, int frames, bool loops)
{
    private const int PersonaFrames = 8;
    private const int VanishFrames = 6;
    private const int PictureCount = 4;
    private const int FirstRight = 0;
    private const int FirstLeft = 4;
    private const int FirstUp = 16;
    private const int FirstDown = 20;
    private const int FirstStanding = 32;
    private const int FirstVanish = 48;
    private const int VanishPictures = 8;

    private readonly IReadOnlyList<int> _pictures = pictures;
    private int _next;
    private int _wait = 1;

    public int Picture { get; private set; }
    public bool Ended { get; private set; }

    /// <summary>One picture for each of the eight headings.</summary>
    public static MatrixAnimation Standing(int heading) =>
        new([FirstStanding + heading / 2], PersonaFrames, loops: true);

    public static MatrixAnimation Walking(int heading) =>
        new(Pictures(heading switch
        {
            MatrixEngine.HeadingUp => FirstUp,
            MatrixEngine.HeadingRight => FirstRight,
            MatrixEngine.HeadingDown => FirstDown,
            _ => FirstLeft
        }, PictureCount), PersonaFrames, loops: true);

    /// <summary>IC falling apart, or a gate opening.</summary>
    public static MatrixAnimation Vanishing() =>
        new(Pictures(FirstVanish, VanishPictures), VanishFrames, loops: false);

    public bool IsSameAs(MatrixAnimation other) => _pictures.SequenceEqual(other._pictures);

    public void Advance()
    {
        _wait--;
        if (_wait != 0)
        {
            return;
        }

        _wait = frames;
        if (_next == _pictures.Count)
        {
            if (!loops)
            {
                Ended = true;
                return;
            }

            _next = 0;
        }

        Picture = _pictures[_next++];
    }

    private static int[] Pictures(int first, int count) => [.. Enumerable.Range(first, count)];
}
