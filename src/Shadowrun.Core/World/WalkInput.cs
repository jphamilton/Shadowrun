namespace Shadowrun.Core.World;

public readonly record struct WalkInput(bool Up, bool Down, bool Left, bool Right)
{
    public static WalkInput None { get; } = new(false, false, false, false);

    public bool AnyHeld => Up || Down || Left || Right;

    public int PadNibble
    {
        get
        {
            bool left = Left && !Right;
            bool right = Right && !Left;
            bool up = Up && !Down;
            bool down = Down && !Up;
            int nibble = 0;
            if (right)
            {
                nibble |= 1;
            }

            if (left)
            {
                nibble |= 2;
            }

            if (down)
            {
                nibble |= 4;
            }

            if (up)
            {
                nibble |= 8;
            }

            return nibble;
        }
    }
}
