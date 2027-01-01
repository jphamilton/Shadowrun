using Shadowrun.Core.Runners;

namespace Shadowrun.Core.World;

public static class JakeWalk
{
    public const int FineShift = 2;

    public static int ToFine(int location) => location << FineShift;

    public static int ToCoarse(int fine) => fine >> FineShift;

    public static WalkerBody BodyAtFine(int fineX, int fineY, int fineZ) =>
        JakeBody.At(ToCoarse(fineX), ToCoarse(fineY), ToCoarse(fineZ));
}
