using Microsoft.Xna.Framework;
using Shadowrun.Host;

namespace Shadowrun.Tests;

public class ScreenFitTests
{
    [Theory]
    [InlineData(1024, 896, 0, 0, 1024, 896)]
    [InlineData(2560, 1440, 457, 0, 1646, 1440)]
    [InlineData(1920, 1080, 343, 0, 1234, 1080)]
    [InlineData(1080, 1920, 0, 487, 1080, 945)]
    public void Picture_KeepsItsShapeAndIsCentred(int screenWidth, int screenHeight, int x, int y, int width, int height) =>
        Assert.Equal(new Rectangle(x, y, width, height), ScreenFit.Fit(256, 224, screenWidth, screenHeight));
}
