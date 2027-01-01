using Microsoft.Xna.Framework.Input;

namespace Shadowrun.Host;

[Flags]
public enum PadButtons
{
    None = 0,
    Up = 1 << 0,
    Down = 1 << 1,
    Left = 1 << 2,
    Right = 1 << 3,
    A = 1 << 4,
    B = 1 << 5,
    X = 1 << 6,
    Y = 1 << 7,
    L = 1 << 8,
    R = 1 << 9,
    Start = 1 << 10,
    Select = 1 << 11
}

public static class KeyboardMap
{
    public const PadButtons ActionGlove = PadButtons.B | PadButtons.L | PadButtons.R;
    public const PadButtons MenuConfirm = PadButtons.B | PadButtons.Y | PadButtons.Start | PadButtons.A | PadButtons.X;

    /// <summary>The buttons that choose a target for an item, a spell, or an order, or end a wait for a button.</summary>
    public const PadButtons TargetConfirm = PadButtons.A | PadButtons.B | PadButtons.X | PadButtons.Y;

    public static PadButtons Read(KeyboardState keyboard) => Read(keyboard.IsKeyDown);

    public static PadButtons Read(Func<Keys, bool> isDown)
    {
        PadButtons pad = PadButtons.None;
        if (isDown(Keys.Up))
        {
            pad |= PadButtons.Up;
        }

        if (isDown(Keys.Down))
        {
            pad |= PadButtons.Down;
        }

        if (isDown(Keys.Left))
        {
            pad |= PadButtons.Left;
        }

        if (isDown(Keys.Right))
        {
            pad |= PadButtons.Right;
        }

        if (isDown(Keys.S))
        {
            pad |= PadButtons.A;
        }

        if (isDown(Keys.A))
        {
            pad |= PadButtons.B;
        }

        if (isDown(Keys.X))
        {
            pad |= PadButtons.X;
        }

        if (isDown(Keys.Z))
        {
            pad |= PadButtons.Y;
        }

        if (isDown(Keys.Q))
        {
            pad |= PadButtons.L;
        }

        if (isDown(Keys.W))
        {
            pad |= PadButtons.R;
        }

        if (isDown(Keys.D))
        {
            pad |= PadButtons.Start;
        }

        if (isDown(Keys.E))
        {
            pad |= PadButtons.Select;
        }

        return pad;
    }
}
