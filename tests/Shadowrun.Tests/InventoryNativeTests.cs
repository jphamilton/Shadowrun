using Shadowrun.Assets.Loading;
using Shadowrun.Core;
using Shadowrun.Core.Combat;
using Shadowrun.Core.Inventory;
using Shadowrun.Core.Runners;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class InventoryNativeTests
{
    private const int OtherRoom = 31;
    private const int GunmanKind = 5;
    private const ushort Gunman = 0x1458;
    private const int FenceScript = 483;
    private const int FenceItemWord = 14;
    private const int FenceWord = 15;
    private const ushort FenceItem = 0x0B21;
    private const ushort FenceHolder = 0x0BAD;

    [Fact]
    public void PlayerSlot_CalledByAHiredRunner_ReturnsJakeAndKeepsTheRunner()
    {
        GameSession session = LoadWithGunman();
        PlacedObject runner = Runner(session);

        ushort slot = session.CallNative(0x84, [], session.StartScript(0, [], runner.Slot));

        Assert.Equal(ObjectPlacement.JakeKind, session.World.Objects[slot].Kind);
        Assert.False(runner.Removed);
        Assert.Equal(2, session.State.Party.Members.Count);
    }

    [Fact]
    public void Fence_Yes_TakesTheItemAndPaysOneThousandNuyen()
    {
        GameSession session = ScriptNativeTests.LoadMorgue();
        int record = GameAssets.Load().Actors[FenceItem / 7].Record!.Value;
        ObjectPool.SetHolder(session.ObjectPoolBytes, record, GameSession.JakeObjectNumber);
        session.State.Inventory.SetWeapon(0, FenceItem, 6, 3, 1);
        session.State.Flags.SetScriptWord(FenceItemWord, FenceItem);
        session.State.Flags.SetScriptWord(FenceWord, 0x10);

        session.StartScript(FenceScript, [], 0);
        for (int frame = 0; frame < 600 && session.State.Inventory.Nuyen == 0; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, frame % 2 == 1, false, 0));
        }

        Assert.Equal(1000u, session.State.Inventory.Nuyen);
        Assert.Equal(FenceHolder, ObjectPool.GetHolder(session.ObjectPoolBytes, record));
        Assert.Null(session.State.Inventory.Rows[0].WeaponObject);
    }

    [Fact]
    public void Give_ItemEquippedByTwoRunners_ChangesOnlyTheLaterOne()
    {
        PartyInventory inventory = PartyInventory.CreateNewGame();
        inventory.SetWeapon(0, FenceItem, 6, 3, 1);
        inventory.SetWeapon(3, FenceItem, 6, 3, 1);

        inventory.ReturnEquipment(FenceItem);

        Assert.Equal(FenceItem, inventory.Rows[0].WeaponObject);
        Assert.Equal((ushort)0x0196, inventory.Rows[3].WeaponObject);
    }

    [Fact]
    public void AddMagic_ObjectOutsideTheParty_GoesToJake()
    {
        GameSession session = LoadWithGunman();
        PlacedObject runner = Runner(session);
        session.State.Jake.Magic = 10;
        session.State.Party.Remove(Gunman);

        session.CallNative(0xCA, [(ushort)runner.Slot, 0xFF], session.StartScript(0, [], 0));

        Assert.Equal(100, session.State.Inventory.MagicPoints[0]);
    }

    [Fact]
    public void Hire_RunnerClass_GoesToJakeWhenHeWakes()
    {
        GameSession session = ScriptNativeTests.LoadNewGame();

        session.CallNative(0x78, [11, 358, 501, 64, 6, HiredParty.JakeObjectNumber, 50], session.StartScript(0, [], 0));

        Assert.Equal(3, session.World.Objects[0].Flags & SolidObject.RunnerClass);
    }

    [Fact]
    public void Hire_RunnerClass_WaitsForTheNextRoom()
    {
        GameSession hiredHere = ScriptNativeTests.LoadLocation(OtherRoom);
        hiredHere.CallNative(0x78, [GunmanKind, 0, 0, 0, 0, Gunman, 40], hiredHere.StartScript(0, [], 0));

        Assert.False(SolidObject.IsRunner(Runner(hiredHere)));
        Assert.True(SolidObject.IsRunner(Runner(LoadWithGunman())));
    }

    [Theory]
    [InlineData(560, 388, 0, -4, 560, 387, OtherRoom)]
    [InlineData(553, 384, 4, 0, 553, 384, null)]
    public void MorgueExit_JakeWithRunnerClass_EntersOverTheHighEdgeOnly(
        int x, int y, int velocityX, int velocityY, int endX, int endY, int? destination)
    {
        var exit = new RoomExit(new CollisionVolume(554, 381, 64, 568, 387, 96), OtherRoom);
        PlacedObject jake = JakeBody.CreateAlone();
        jake.Flags |= SolidObject.RunnerClass;
        (jake.FineX, jake.FineY, jake.FineZ) = (x << 2, y << 2, 64 << 2);
        (jake.VelX, jake.VelY) = (velocityX, velocityY);

        ActorMotion.Integrate(jake, new CollisionWorld([], [exit.Box], []), []);

        Assert.Equal((endX, endY), (jake.FineX >> 2, jake.FineY >> 2));
        Assert.Equal(destination, DoorTransition.FindDestination([exit], jake.FineX >> 2, jake.FineY >> 2, 64));
    }

    private static GameSession LoadWithGunman() => ScriptNativeTests.LoadLocation(
        OtherRoom,
        prepare: state => state.Party.TryHire(new HiredMember(Gunman, GunmanKind, 40)));

    private static PlacedObject Runner(GameSession session) =>
        session.World.Objects.Single(obj => obj.ActorOffset == Gunman && !obj.Removed);
}
