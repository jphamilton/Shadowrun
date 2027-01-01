using Shadowrun.Host;

namespace Shadowrun.Tests;

public class PauseTests
{
    [Fact]
    public void Pause_ChangesOncePerPressHoweverLongTheKeyIsHeld()
    {
        var pause = new PauseSwitch();

        Assert.True(pause.Update(isDown: true));
        Assert.False(pause.Update(isDown: true));
        Assert.True(pause.Paused);
        Assert.False(pause.Update(isDown: false));
        Assert.True(pause.Paused);

        Assert.True(pause.Update(isDown: true));
        Assert.False(pause.Paused);
    }
}
