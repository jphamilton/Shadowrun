namespace Shadowrun.Core.World;

public sealed class RoomCamera
{
    public const int PixelShift = 2;
    public const int CentreX = 0x0400;
    public const int CentreY = 0x0940;
    public const int SpawnRowBase = 0x0488;
    public const int SpawnColumnBase = 0x0100;
    public const int FollowRowBase = 0x0910;
    public const int HeightBase = 0x0100;
    public const int MaxX = 0x0800;
    public const int MaxY = 0x047C;
    public const int DeadZoneMask = unchecked((int)0xFFF8);
    public const int SpeedMax = 0x20;
    public const int StepMask = unchecked((int)0xFFFC);

    /// <summary>The top line of the screen shows the room line just below the camera.</summary>
    public const int FirstLine = 1;

    public const int ViewWidth = 256;
    public const int ViewHeight = 224;

    public int X { get; private set; }
    public int Y { get; private set; }
    public int SpeedX { get; private set; }
    public int SpeedY { get; private set; }

    public int PixelX => X >> PixelShift;
    public int PixelY => Y >> PixelShift;
    public int CropX => PixelX;
    public int CropY => PixelY + FirstLine;

    public void PlaceAtSpawn(int x, int y, int z, CameraBox? box)
    {
        int projectedY = ((SpawnRowBase - x - y) >> 1) << PixelShift;
        int projectedX = (SpawnColumnBase + y - x) << PixelShift;
        (projectedX, projectedY) = ClampToBox(projectedX, projectedY, box);
        projectedY = projectedY + HeightBase - (z << PixelShift);
        X = ClampAxis(projectedX, MaxX);
        Y = ClampAxis(projectedY, MaxY);
        SpeedX = 0;
        SpeedY = 0;
    }

    public void Follow(int fineX, int fineY, int fineZ, CameraBox? box)
    {
        int diagonal = (fineX + fineY) >> 1;
        int projectedY = FollowRowBase - diagonal;
        int projectedX = CentreX + fineY - fineX;
        (projectedX, projectedY) = ClampToBox(projectedX, projectedY, box);
        int aimY = projectedY + HeightBase - fineZ;
        SpeedY = Speed(aimY - Y);
        SpeedX = Speed(projectedX - X);
    }

    public void ApplySpeed()
    {
        X = MoveAxis(X, SpeedX, MaxX, out int speedX);
        Y = MoveAxis(Y, SpeedY, MaxY, out int speedY);
        SpeedX = speedX;
        SpeedY = speedY;
    }

    public (int X, int Y) CropOrigin(int mapWidth, int mapHeight)
    {
        int maxX = Math.Max(0, mapWidth - ViewWidth);
        int maxY = Math.Max(0, mapHeight - ViewHeight);
        return (Math.Clamp(CropX, 0, maxX), Math.Clamp(CropY, 0, maxY));
    }

    private static (int X, int Y) ClampToBox(int projectedX, int projectedY, CameraBox? box)
    {
        if (box is not CameraBox limits)
        {
            return (projectedX, projectedY);
        }

        int shiftedX = projectedX - CentreX;
        int doubleY = (CentreY - projectedY) << 1;
        int axisB = (doubleY + shiftedX) >> 3;
        int axisA = (doubleY - shiftedX) >> 3;
        int limitedA = ClampLimit(axisA, limits.MinA, limits.MaxA);
        int limitedB = ClampLimit(axisB, limits.MinB, limits.MaxB);
        if (limitedA == axisA && limitedB == axisB)
        {
            // Inside the limits the aim keeps its exact place. Only a limited one is rounded.
            return (projectedX, projectedY);
        }

        (axisA, axisB) = (limitedA, limitedB);
        return (((axisB - axisA) << PixelShift) + CentreX, CentreY - ((axisB + axisA) << 1));
    }

    private static int ClampLimit(int value, int minimum, int maximum)
    {
        if (value < minimum)
        {
            value = minimum;
        }

        if (value >= maximum)
        {
            value = maximum;
        }

        return value;
    }

    private static int Speed(int distance)
    {
        int masked = distance & 0xFFFF & DeadZoneMask;
        if (masked == 0)
        {
            return 0;
        }

        int signed = Sign16(masked);
        int quarter = signed >> 2;
        if (quarter > SpeedMax)
        {
            quarter = SpeedMax;
        }
        else if (quarter < -SpeedMax)
        {
            quarter = -SpeedMax;
        }

        return Sign16(quarter & StepMask);
    }

    private static int Sign16(int value)
    {
        int word = value & 0xFFFF;
        return word >= 0x8000 ? word - 0x10000 : word;
    }

    private static int MoveAxis(int position, int speed, int maximum, out int nextSpeed)
    {
        int next = position + speed;
        if (next < 0)
        {
            nextSpeed = 0;
            return 0;
        }

        if (next >= maximum)
        {
            nextSpeed = 0;
            return maximum;
        }

        nextSpeed = speed;
        return next;
    }

    private static int ClampAxis(int value, int maximum)
    {
        if (value < 0)
        {
            return 0;
        }

        return value >= maximum ? maximum : value;
    }
}
