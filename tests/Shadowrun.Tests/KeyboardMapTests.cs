using Microsoft.Xna.Framework.Input;
using Shadowrun.Host;

namespace Shadowrun.Tests;

public class KeyboardMapTests
{
    [Fact]
    public void HostKeyboard_MapsSnesButtons()
    {
        Assert.Equal(PadButtons.L, Read(Keys.Q));
        Assert.Equal(PadButtons.R, Read(Keys.W));
        Assert.Equal(PadButtons.Y, Read(Keys.Z));
        Assert.Equal(PadButtons.X, Read(Keys.X));
        Assert.Equal(PadButtons.A, Read(Keys.S));
        Assert.Equal(PadButtons.B, Read(Keys.A));
        Assert.Equal(PadButtons.Select, Read(Keys.E));
        Assert.Equal(PadButtons.Start, Read(Keys.D));
        Assert.Equal(PadButtons.Up, Read(Keys.Up));
        Assert.Equal(PadButtons.Down, Read(Keys.Down));
        Assert.Equal(PadButtons.Left, Read(Keys.Left));
        Assert.Equal(PadButtons.Right, Read(Keys.Right));
    }

    [Fact]
    public void HostKeyboard_WalkKeys_AreArrowsOnly()
    {
        Assert.Equal(PadButtons.None, Read(Keys.W) & DirectionMask);
        Assert.Equal(PadButtons.None, Read(Keys.A) & DirectionMask);
        Assert.Equal(PadButtons.None, Read(Keys.S) & DirectionMask);
        Assert.Equal(PadButtons.None, Read(Keys.D) & DirectionMask);
        Assert.Equal(PadButtons.B, Read(Keys.A));
        Assert.Equal(PadButtons.Start, Read(Keys.D));
    }

    private const PadButtons DirectionMask = PadButtons.Up | PadButtons.Down | PadButtons.Left | PadButtons.Right;

    private static PadButtons Read(Keys key) => KeyboardMap.Read(pressed => pressed == key);
}
