namespace Shadowrun.Core.Audio;

public static class SoundPan
{
    public const int CenterPan = 0x80;
    public const int Bias = 0x0600;
    public const int MaxPan = 0xFF;
    public const int WeightMask = 0x7F;

    public static int PanFromObject(int fineX, int fineY, int cameraX)
    {
        int distance = (fineY - fineX + Bias) & 0xFFFF;
        if ((distance & 0x8000) != 0)
        {
            distance = 0;
        }

        if (distance < cameraX)
        {
            return 0;
        }

        return Math.Min((distance - cameraX) >> 2, MaxPan);
    }

    public static (int Left, int Right) Volumes(int level, int pan)
    {
        int weight = (pan & MaxPan) >> 1;
        int scaled = level & 0xFF;
        int right = (scaled * weight) >> 8;
        int left = (scaled * (weight ^ WeightMask)) >> 8;
        return (left, right);
    }

    public static int Pack(int left, int right) => (left & 0xFF) | ((right & 0xFF) << 8);
}
