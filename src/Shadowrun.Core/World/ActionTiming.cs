namespace Shadowrun.Core.World;

public readonly record struct ActionTiming(byte Speed, byte FrameCount, bool Loops)
{
    public static ActionTiming FromExtracted(byte speed, byte frameCount, bool extractedXorLoopBit) =>
        new(speed, frameCount, Loops: !extractedXorLoopBit);
}
