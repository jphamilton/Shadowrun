using Shadowrun.Core;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class ScriptVmTests
{
    private const int FirstTestScript = 936;
    private const ushort SourceByte = 0x1D8B;
    private const ushort ResultByte = 0x1D8C;

    [Theory]
    [InlineData(0x8A, 5, 0, 0xFFFF)]
    [InlineData(0x8A, 5, 5, 0)]
    [InlineData(0x8E, 5, 0xFFFF, 0)]
    [InlineData(0x9A, 5, 4, 0xFFFF)]
    [InlineData(0x9E, 5, 0xFFFF, 0xFFFF)]
    [InlineData(0xA2, 4, 5, 0xFFFF)]
    [InlineData(0xA2, 5, 5, 0)]
    [InlineData(0xA4, 5, 5, 0xFFFF)]
    [InlineData(0xA4, 4, 5, 0)]
    [InlineData(0xA4, 5, 0, 0)]
    [InlineData(0xA4, 0xFFFF, 5, 0)]
    [InlineData(0xA6, 5, 0xFFFF, 0xFFFF)]
    [InlineData(0xA6, 5, 4, 0xFFFF)]
    [InlineData(0xAE, 5, 4, 0xFFFF)]
    [InlineData(0xAE, 5, 0xFFFF, 0)]
    [InlineData(0xB4, 0xFFFF, 0xFFFF, 0xFFFF)]
    [InlineData(0xB6, 5, 0xFFFF, 0xFFFF)]
    public void Compare_GivesTheTracedAnswer(byte opcode, int left, int right, int expected) =>
        Assert.Equal((ushort)expected, ScriptAlu.Compare(opcode, (ushort)left, (ushort)right));

    [Theory]
    [InlineData(3, 0xFFFF)]
    [InlineData(0, 0)]
    [InlineData(0xFFFC, 0)]
    public void SlipperyPickup_CountsOnlyAPositiveSpeedAsCaught(int speed, int expected) =>
        Assert.Equal((ushort)expected, ScriptAlu.Compare(0xAC, (ushort)speed, 0));

    [Theory]
    [InlineData(0x60, 6, 300, 1800)]
    [InlineData(0x60, 300, 2, 88)]
    [InlineData(0x62, 0xFFFE, 300, 0xFDA8)]
    [InlineData(0x66, 0xFFFE, 0xFFFD, 6)]
    public void Multiply_DropsTheHighByteOfTheLeftValue(byte opcode, int left, int right, int expected) =>
        Assert.Equal((ushort)expected, ScriptAlu.Multiply(opcode, (ushort)left, (ushort)right));

    [Theory]
    [InlineData(0x68, 1000, 7, 142)]
    [InlineData(0x68, 1000, 0, 0xFFFF)]
    [InlineData(0x68, 513, 257, 2)]
    [InlineData(0x68, 512, 257, 2)]
    [InlineData(0x6A, 0xFFF6, 5, 0xFFFE)]
    public void Divide_HalvesBothSidesUntilTheDivisorFitsAByte(byte opcode, int left, int right, int expected) =>
        Assert.Equal((ushort)expected, ScriptAlu.Divide(opcode, (ushort)left, (ushort)right));

    [Theory]
    [InlineData(17, 5, 2)]
    [InlineData(10, 5, 0)]
    [InlineData(5, 5, 5)]
    public void Remainder_OfEqualValuesIsTheValue(int left, int right, int expected) =>
        Assert.Equal((ushort)expected, ScriptAlu.Remainder(0x70, (ushort)left, (ushort)right));

    [Fact]
    public void Shift_PastTheWordGivesZero()
    {
        Assert.Equal(0, ScriptAlu.ShiftLeft(1, 32));
        Assert.Equal(0, ScriptAlu.ShiftRight(0x8000, 32));
        Assert.Equal(1, ScriptAlu.ShiftRight(0x8000, 15));
    }

    [Fact]
    public void Tasks_RunNewestFirst()
    {
        GameSession session = Load(
            Script(0, [0x04, 0x8B, 0x1D, 0x2E, 0x8C, 0x1D, 0x56]),
            Script(1, [0x00, 5, 0x2E, 0x8B, 0x1D, 0x56]));
        session.StartScript(FirstTestScript, [], 0);
        session.StartScript(FirstTestScript + 1, [], 0);

        session.Tick(Idle());

        Assert.Equal(5, session.LoadState(ResultByte, word: false));
    }

    [Fact]
    public void CalledScript_ResumesItsCallerInTheFrameItEnds()
    {
        GameSession session = Load(
            Script(0, [0x52, 0xA9, 0x03, 0x00, 9, 0x2E, 0x8C, 0x1D, 0x56]),
            Script(1, [0x00, 2, 0x00, 1, 0x58, 0x9E, 0xBC, 0x56]));
        ScriptTask caller = session.StartScript(FirstTestScript, [], 0);

        session.Tick(Idle());
        session.Tick(Idle());
        Assert.False(caller.Ended);
        Assert.Equal(0, session.LoadState(ResultByte, word: false));

        session.Tick(Idle());
        Assert.True(caller.Ended);
        Assert.Equal(9, session.LoadState(ResultByte, word: false));
    }

    [Fact]
    public void CalledScript_WithNoReturnBytesLeavesNothingOnTheStack()
    {
        GameSession session = Load(
            Script(0, [0x00, 7, 0x52, 0xA9, 0x03, 0x56], returnBytes: 2),
            Script(1, [0x56]));
        ScriptTask caller = session.StartScript(FirstTestScript, [], 0);

        session.Tick(Idle());

        Assert.True(caller.Ended);
        Assert.Equal(7, caller.Result);
    }

    [Fact]
    public void Arguments_ArriveOnTheStackAndNotInTheLocals()
    {
        GameSession session = Load(Script(0, [0x56], scratch: 2, arguments: 2));

        ScriptTask task = session.StartScript(FirstTestScript, [0x1234], 0);

        Assert.Equal(0x1234, task.Stack.Peek());
        Assert.Equal([0, 0], task.Locals);
    }

    [Fact]
    public void Wait_OfZeroFramesLasts65536()
    {
        GameSession session = Load(Script(0, [0xC0, 0x00, 1, 0x58, 0x9E, 0xBC, 0x56]));
        ScriptTask task = session.StartScript(FirstTestScript, [], 0);

        session.Tick(Idle());
        session.Tick(Idle());

        Assert.True(task.Waiting);
        Assert.Equal(65535, task.WaitFrames);
    }

    [Fact]
    public void Wait_ForNothingRemovesTheTask()
    {
        GameSession session = Load(
            Script(0, [0xC0, 0xC0, 0x58, 0x9E, 0xBC, 0x00, 9, 0x2E, 0x8C, 0x1D, 0x56]));
        ScriptTask task = session.StartScript(FirstTestScript, [], 0);

        session.Tick(Idle());
        session.Tick(Idle());

        Assert.True(task.Ended);
        Assert.Equal(0, session.LoadState(ResultByte, word: false));
    }

    [Fact]
    public void Halt_HoldsTheObjectsTaskAndNoOther()
    {
        byte[] waitFive = [0x00, 5, 0x00, 1, 0x58, 0x9E, 0xBC, 0x56];
        GameSession session = Load(Script(0, waitFive));
        PlacedObject prop = session.World.Objects.First(obj => !obj.Removed);
        ushort slot = (ushort)prop.Slot;
        ScriptTask bound = session.StartScript(FirstTestScript, [], slot);
        ScriptTask other = session.StartScript(FirstTestScript, [], slot);
        session.CallNative(0x76, [slot], bound);
        session.Tick(Idle());

        session.CallNative(0x64, [slot], other);
        for (int frame = 0; frame < 5; frame++)
        {
            session.Tick(Idle());
        }

        Assert.True(other.Ended);
        Assert.Equal(5, bound.WaitFrames);

        session.CallNative(0x9D, [slot], other);
        session.Tick(Idle());
        Assert.Equal(4, bound.WaitFrames);
    }

    [Fact]
    public void ButtonWait_StopsTheWorldUntilAPress()
    {
        GameSession session = Load(
            Script(0, [0x00, 5, 0x00, 1, 0x58, 0x9E, 0xBC, 0x56]),
            Script(1, [0x58, 0xA2, 0x00, 9, 0x2E, 0x8C, 0x1D, 0x56]));
        ScriptTask waiting = session.StartScript(FirstTestScript, [], 0);
        session.StartScript(FirstTestScript + 1, [], 0);
        for (int frame = 0; frame < 10; frame++)
        {
            session.Tick(Idle());
        }

        // The newer script waits first, so the older one has not had its turn in this frame.
        Assert.False(waiting.Waiting);
        Assert.Equal(0, session.LoadState(ResultByte, word: false));

        session.Tick(Idle() with { Confirm = true });
        Assert.Equal(9, session.LoadState(ResultByte, word: false));
        Assert.Equal(5, waiting.WaitFrames);
    }

    private static ScriptProgram Script(
        int number,
        byte[] bytecode,
        byte scratch = 0,
        byte arguments = 0,
        byte returnBytes = 0) =>
        new(FirstTestScript + number, scratch, 8, arguments, returnBytes, bytecode);

    private static GameSession Load(params ScriptProgram[] scripts)
    {
        GameSession session = ScriptNativeTests.LoadLocation(185, extraScripts: scripts);
        session.StoreState(SourceByte, 0, word: false);
        session.StoreState(ResultByte, 0, word: false);
        return session;
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);
}
