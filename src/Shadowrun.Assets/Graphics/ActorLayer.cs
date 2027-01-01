using Shadowrun.Core.World;

namespace Shadowrun.Assets.Graphics;

/// <summary>Draws the objects of a room into one see-through picture the size of the screen.</summary>
public sealed class ActorLayer
{
    private readonly int _width;
    private readonly int _height;
    private readonly bool[] _taken;

    public ActorLayer(int width, int height)
    {
        _width = width;
        _height = height;
        _taken = new bool[width * height];
        Rgba = new byte[width * height * 4];
    }

    public byte[] Rgba { get; }

    public void Clear()
    {
        Array.Clear(_taken);
        Array.Clear(Rgba);
    }

    /// <summary>
    /// Adds the next object, nearest first. It keeps every pixel it paints from the objects behind it,
    /// even where the scenery hides it.
    /// </summary>
    public void Add(PlacedObject obj, ObjectPicture picture, ActorImage image, SceneryCover cover, int viewX, int viewY)
    {
        (int left, int top) = picture.Origin(obj);
        for (int y = Math.Max(0, viewY - top); y < Math.Min(image.Height, viewY + _height - top); y++)
        {
            for (int x = Math.Max(0, viewX - left); x < Math.Min(image.Width, viewX + _width - left); x++)
            {
                int source = (y * image.Width + x) * 4;
                int pixel = (top + y - viewY) * _width + left + x - viewX;
                if (image.Rgba[source + 3] == 0 || _taken[pixel])
                {
                    continue;
                }

                _taken[pixel] = true;
                if (!cover.Hides(obj, left + x, top + y))
                {
                    image.Rgba.AsSpan(source, 4).CopyTo(Rgba.AsSpan(pixel * 4));
                }
            }
        }
    }
}
