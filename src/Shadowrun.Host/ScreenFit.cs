using Microsoft.Xna.Framework;

namespace Shadowrun.Host;

public static class ScreenFit
{
    /// <summary>The largest centred picture that keeps its shape. What is left over stays black.</summary>
    public static Rectangle Fit(int pictureWidth, int pictureHeight, int screenWidth, int screenHeight)
    {
        double scale = Math.Min((double)screenWidth / pictureWidth, (double)screenHeight / pictureHeight);
        int width = (int)Math.Round(pictureWidth * scale);
        int height = (int)Math.Round(pictureHeight * scale);
        return new Rectangle((screenWidth - width) / 2, (screenHeight - height) / 2, width, height);
    }
}
