namespace Shadowrun.Core.Scripts;

public sealed class ScriptTask
{
    public ScriptTask(ScriptProgram program, ushort[] arguments, int slot)
    {
        Program = program;
        Slot = slot;
        int localBytes = Math.Max(program.ScratchBytes, program.ArgumentBytes);
        Locals = new byte[Math.Max(localBytes, 2)];
        foreach (ushort argument in arguments)
        {
            Stack.Push(argument);
        }
    }

    public ScriptProgram Program { get; }
    public int Slot { get; }
    public byte[] Locals { get; }
    public Stack<ushort> Stack { get; } = new();
    public Stack<int> Returns { get; } = new();
    public int Cursor { get; set; }
    public bool Ended { get; set; }
    public bool Waiting { get; set; }

    /// <summary>Set while the task's object is halted. The task keeps its wait and the frames left in it.</summary>
    public bool Halted { get; set; }

    public ushort WaitMask { get; set; }
    public int WaitFrames { get; set; }
    public ushort WaitEvents { get; set; }
    public ScriptTask? Child { get; set; }

    /// <summary>The called script that is running now, or this task when it is not inside a call.</summary>
    public ScriptTask Innermost => Child is { Ended: false } child ? child.Innermost : this;

    public ushort Result { get; set; }
    public byte? PendingNative { get; set; }
}
