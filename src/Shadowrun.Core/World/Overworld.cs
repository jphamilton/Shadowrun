using Shadowrun.Core.Runners;

namespace Shadowrun.Core.World;

public sealed class Overworld
{
    public Overworld(
        int locationId,
        int facing,
        int spawnX,
        int spawnY,
        int spawnZ,
        CollisionWorld collision,
        CameraBox? cameraBox,
        IReadOnlyList<RoomExit>? exits = null,
        IReadOnlyList<PlacedObject>? objects = null,
        IReadOnlyList<RoomScript>? scripts = null)
    {
        LocationId = locationId;
        Facing = facing;
        Collision = collision;
        CameraBox = cameraBox;
        Exits = exits ?? [];
        Scripts = scripts ?? [];
        Objects = objects is List<PlacedObject> list ? list : [.. objects ?? []];
        _loneJake = JakeBody.CreateAlone();
        MoveJake(JakeWalk.ToFine(spawnX), JakeWalk.ToFine(spawnY), JakeWalk.ToFine(spawnZ));
        Camera = new RoomCamera();
        Pointer = new ActionPointer();
        Camera.PlaceAtSpawn(spawnX, spawnY, spawnZ, cameraBox);
    }

    public int LocationId { get; }
    public int Facing { get; private set; }
    public int FineX => Jake.FineX;
    public int FineY => Jake.FineY;
    public int FineZ => Jake.FineZ;
    public CollisionWorld Collision { get; }
    public CameraBox? CameraBox { get; }
    public IReadOnlyList<RoomExit> Exits { get; }
    public IReadOnlyList<RoomScript> Scripts { get; }
    public List<PlacedObject> Objects { get; }

    /// <summary>The order objects were last drawn in. The pointer picks the one nearest the front.</summary>
    public ObjectOrder ObjectOrder { get; } = new();
    public RoomCamera Camera { get; }
    public ActionPointer Pointer { get; }
    public byte ControlType { get; set; }

    /// <summary>
    /// Set while the pad does not decide Jake's speed, such as during a shot.
    /// </summary>
    public bool KeepsVelocity { get; set; }

    private PlacedObject Jake => Objects.Count > 0 ? Objects[ObjectPlacement.JakeSlot] : _loneJake;

    public int CoarseX => JakeWalk.ToCoarse(FineX);
    public int CoarseY => JakeWalk.ToCoarse(FineY);
    public int CoarseZ => JakeWalk.ToCoarse(FineZ);

    public WalkerBody Body => JakeWalk.BodyAtFine(FineX, FineY, FineZ);

    public (int X, int Y) FootPixels =>
        ((CoarseY - CoarseX) + 384, 768 - ((CoarseX + CoarseY) >> 1) - CoarseZ);

    public void StandNear(PlacedObject target)
    {
        MoveJake(target.FineX, target.FineY, target.FineZ);
        Camera.Follow(FineX, FineY, FineZ, CameraBox);
    }

    public void PlaceAt(int coarseX, int coarseY, int coarseZ, int facing)
    {
        MoveJake(JakeWalk.ToFine(coarseX), JakeWalk.ToFine(coarseY), JakeWalk.ToFine(coarseZ));
        Facing = facing;
        Camera.Follow(FineX, FineY, FineZ, CameraBox);
        if (Objects.Count > 0)
        {
            Objects[0].Facing = facing;
        }
    }

    public void Face(int facing) => Facing = facing;

    public int? FindExit() => DoorTransition.FindDestination(Exits, CoarseX, CoarseY, CoarseZ);

    public int? Tick(WalkInput input) => Tick(input, PointerInput.None);

    /// <summary>One frame of a room with nobody but Jake in it.</summary>
    public int? Tick(WalkInput input, PointerInput pointer)
    {
        StepPointer(pointer);
        ControlJake(input, pointer);
        if (FindExit() is int destination)
        {
            return destination;
        }

        if (!Jake.Removed && !Jake.Halted)
        {
            ActorMotion.Integrate(Jake, Collision, SolidObject.Snapshot(Objects));
        }

        StepCamera(follow: true);
        return null;
    }

    /// <summary>Moves an open pointer, then looks for what it points at unless a direction is held.</summary>
    public void StepPointer(PointerInput pointer)
    {
        if (!Pointer.IsOpen)
        {
            return;
        }

        Pointer.Steer(pointer.Direction);
        PlacePointer(pointer);
        if (!pointer.Direction.AnyHeld)
        {
            Pointer.HitTest(ObjectOrder.BackToFront, Camera.X, Camera.Y);
        }
    }

    /// <summary>Opens or closes the pointer, or sets Jake's speed from the pad. Jake moves later in the frame.</summary>
    public void ControlJake(WalkInput input, PointerInput pointer)
    {
        bool wasOpen = Pointer.IsOpen;
        if (pointer.Close)
        {
            Pointer.Close();
        }
        else if (pointer.OpenCrosshair && Objects.Count > 0)
        {
            Pointer.OpenCrosshair(Objects[0], Camera.X, Camera.Y);
        }
        else if (pointer.OpenSpell && Objects.Count > 0)
        {
            Pointer.OpenSpell(Objects[0], Camera.X, Camera.Y);
        }
        else if (pointer.OpenAtPlayer && Objects.Count > 0)
        {
            Pointer.OpenAtPlayer(Objects[0], Camera.X, Camera.Y);
        }

        if (!wasOpen && Pointer.IsOpen && pointer.Moved)
        {
            // A pointer that has just opened first looks for a target on the next frame, unless it was placed.
            PlacePointer(pointer);
            Pointer.HitTest(ObjectOrder.BackToFront, Camera.X, Camera.Y);
        }

        WalkStep step = wasOpen || Pointer.IsOpen ? default : WalkTable.FromPad(input, ControlType);
        if (!step.IsIdle)
        {
            Facing = step.Facing;
        }

        if (!KeepsVelocity && (!step.IsIdle || !Jake.Motion))
        {
            Jake.VelX = step.DeltaX;
            Jake.VelY = step.DeltaY;
        }
    }

    /// <summary>Moves the camera one frame. With nobody to follow it keeps its speed.</summary>
    public void StepCamera(bool follow)
    {
        if (follow)
        {
            Camera.Follow(FineX, FineY, FineZ, CameraBox);
        }

        Camera.ApplySpeed();
    }

    private void PlacePointer(PointerInput pointer)
    {
        if (pointer.Moved)
        {
            Pointer.SetPixel(pointer.ScreenX, pointer.ScreenY);
        }
    }

    private void MoveJake(int fineX, int fineY, int fineZ)
    {
        Jake.FineX = fineX;
        Jake.FineY = fineY;
        Jake.FineZ = fineZ;
    }

    private readonly PlacedObject _loneJake;
}
