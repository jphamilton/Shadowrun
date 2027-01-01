using Shadowrun.Core.Runners;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

/// <summary>Works out where one pad step would leave Jake, without moving him.</summary>
internal static class WalkPreview
{
    public static (int FineX, int FineY, int FineZ) Step(
        Overworld world,
        IReadOnlyList<SolidObject> solids,
        int fineX,
        int fineY,
        int fineZ,
        WalkStep step)
    {
        PlacedObject jake = JakeBody.CreateAlone();
        (jake.FineX, jake.FineY, jake.FineZ) = (fineX, fineY, fineZ);
        (jake.VelX, jake.VelY) = (step.DeltaX, step.DeltaY);
        ActorMotion.Integrate(jake, world.Collision, solids);
        return (jake.FineX, jake.FineY, jake.FineZ);
    }
}
