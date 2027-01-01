namespace Shadowrun.Host;

/// <summary>Turns the pause on or off once for each press of its key.</summary>
public sealed class PauseSwitch
{
    private bool _wasDown;

    public bool Paused { get; private set; }

    /// <summary>Returns true when the pause changed.</summary>
    public bool Update(bool isDown)
    {
        bool pressed = isDown && !_wasDown;
        _wasDown = isDown;
        if (pressed)
        {
            Paused = !Paused;
        }

        return pressed;
    }
}
