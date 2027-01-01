namespace Shadowrun.Core.Scripts;

public interface IScriptHost
{
    byte NativeArgumentWords(byte native);
    byte NativeReturnBytes(byte native);
    ushort CallNative(byte native, ushort[] arguments, ScriptTask task);
    bool NativeYields(byte native);
    ScriptProgram GetScript(int scriptId);
    ScriptTask StartChild(int scriptId, ushort[] arguments, ScriptTask parent);
    ushort LoadState(ushort address, bool word);
    void StoreState(ushort address, ushort value, bool word);
}

public static class ScriptVm
{
    public const int StepBudget = 4096;

    public static void Run(ScriptTask task, IScriptHost host)
    {
        if (task.Ended || task.Waiting)
        {
            return;
        }

        if (task.PendingNative is byte pending)
        {
            if (host.NativeReturnBytes(pending) != 0)
            {
                task.Stack.Push(task.Result);
            }

            task.PendingNative = null;
        }

        if (!FinishChild(task, host))
        {
            return;
        }

        for (int step = 0; step < StepBudget; step++)
        {
            if (task.Ended || task.Waiting)
            {
                return;
            }

            if (!FinishChild(task, host))
            {
                return;
            }

            Step(task, host);
        }

        throw new InvalidOperationException($"Script {task.Program.Index} exceeded the step budget.");
    }

    private static void Step(ScriptTask task, IScriptHost host)
    {
        byte opcode = ReadByte(task);
        switch (opcode)
        {
            case 0x00:
                task.Stack.Push(ReadByte(task));
                break;
            case 0x02:
                task.Stack.Push(task.Locals[ReadByte(task)]);
                break;
            case 0x04:
                task.Stack.Push((byte)host.LoadState(ReadWord(task), word: false));
                break;
            case 0x0A:
                task.Stack.Push(SignExtend(ReadByte(task)));
                break;
            case 0x0C:
                task.Stack.Push(SignExtend(task.Locals[ReadByte(task)]));
                break;
            case 0x0E:
                task.Stack.Push(SignExtend((byte)host.LoadState(ReadWord(task), word: false)));
                break;
            case 0x14:
                task.Stack.Push(ReadWord(task));
                break;
            case 0x16:
                task.Stack.Push(ReadLocalWord(task, ReadByte(task)));
                break;
            case 0x18:
                task.Stack.Push(host.LoadState(ReadWord(task), word: true));
                break;
            case 0x2C:
                task.Locals[ReadByte(task)] = (byte)Pop(task);
                break;
            case 0x2E:
                host.StoreState(ReadWord(task), Pop(task), word: false);
                break;
            case 0x34:
                WriteLocalWord(task, ReadByte(task), Pop(task));
                break;
            case 0x36:
                host.StoreState(ReadWord(task), Pop(task), word: true);
                break;
            case 0x44:
                JumpIf(task, Pop(task) == 0);
                break;
            case 0x46:
                JumpIf(task, Pop(task) != 0);
                break;
            case 0x48:
                task.Cursor = ReadWord(task);
                break;
            case 0x4C:
                {
                    int target = ReadWord(task);
                    task.Returns.Push(task.Cursor);
                    task.Cursor = target;
                    break;
                }
            case 0x50:
                task.Cursor = task.Returns.Count == 0
                    ? throw new InvalidOperationException($"Script {task.Program.Index} returned outside a subroutine.")
                    : task.Returns.Pop();
                break;
            case 0x52:
                CallScript(task, host);
                break;
            case 0x56:
                End(task);
                break;
            case 0x58:
                CallNative(task, host);
                break;
            case 0x5C:
                Binary(task, ScriptAlu.Add);
                break;
            case 0x5E:
                Binary(task, ScriptAlu.Subtract);
                break;
            case 0x60:
            case 0x62:
            case 0x64:
            case 0x66:
                Binary(task, (left, right) => ScriptAlu.Multiply(opcode, left, right));
                break;
            case 0x68:
            case 0x6A:
            case 0x6C:
            case 0x6E:
                Binary(task, (left, right) => ScriptAlu.Divide(opcode, left, right));
                break;
            case 0x70:
            case 0x72:
            case 0x74:
            case 0x76:
                Binary(task, (left, right) => ScriptAlu.Remainder(opcode, left, right));
                break;
            case 0x78:
                task.Stack.Push((ushort)-Pop(task));
                break;
            case 0x7A:
                {
                    ushort count = Pop(task);
                    task.Stack.Push(ScriptAlu.ShiftLeft(Pop(task), count));
                    break;
                }
            case 0x7C:
                {
                    ushort count = Pop(task);
                    task.Stack.Push(ScriptAlu.ShiftRight(Pop(task), count));
                    break;
                }
            case 0x7E:
                Binary(task, (left, right) => (ushort)(left & right));
                break;
            case 0x80:
                Binary(task, (left, right) => (ushort)(left | right));
                break;
            case 0x82:
                Binary(task, (left, right) => (ushort)(left ^ right));
                break;
            case 0x84:
                task.Stack.Push((ushort)~Pop(task));
                break;
            case 0x86:
                task.Stack.Push((ushort)(Pop(task) + 1));
                break;
            case 0x88:
                task.Stack.Push((ushort)(Pop(task) - 1));
                break;
            case 0x8A:
            case 0x8C:
            case 0x8E:
            case 0x92:
            case 0x94:
            case 0x96:
            case 0x9A:
            case 0x9C:
            case 0x9E:
            case 0xA2:
            case 0xA4:
            case 0xA6:
            case 0xAA:
            case 0xAC:
            case 0xAE:
            case 0xB0:
            case 0xB2:
            case 0xB4:
            case 0xB6:
            case 0xB8:
                {
                    ushort right = Pop(task);
                    ushort left = Pop(task);
                    task.Stack.Push(ScriptAlu.Compare(opcode, left, right));
                    break;
                }
            case 0xBA:
                task.Stack.Push(Peek(task));
                break;
            case 0xBC:
                Pop(task);
                break;
            case 0xBE:
                task.Stack.Push(ScriptAlu.Boolean(Pop(task)));
                break;
            case 0xC0:
                task.Stack.Push(0);
                break;
            case 0xC2:
                task.Stack.Push(task.Locals[0]);
                break;
            default:
                throw new InvalidOperationException($"Script {task.Program.Index} hit fault opcode {opcode:X2}.");
        }
    }

    private static void CallNative(ScriptTask task, IScriptHost host)
    {
        byte native = ReadByte(task);
        int count = host.NativeArgumentWords(native);
        var arguments = new ushort[count];
        for (int i = 0; i < count; i++)
        {
            arguments[i] = Pop(task);
        }

        ushort result = host.CallNative(native, arguments, task);
        if (host.NativeYields(native))
        {
            task.Waiting = true;
            return;
        }

        if (host.NativeReturnBytes(native) != 0)
        {
            task.Stack.Push(result);
        }
    }

    private static bool FinishChild(ScriptTask task, IScriptHost host)
    {
        if (task.Child is not ScriptTask child)
        {
            return true;
        }

        Run(child, host);
        if (!child.Ended)
        {
            return false;
        }

        if (child.Program.ReturnBytes != 0)
        {
            task.Stack.Push(child.Result);
        }

        task.Child = null;
        return true;
    }

    private static void CallScript(ScriptTask task, IScriptHost host)
    {
        int scriptId = ReadWord(task);
        ScriptProgram program = host.GetScript(scriptId);
        int words = program.ArgumentBytes / 2;
        var arguments = new ushort[words];
        for (int i = words - 1; i >= 0; i--)
        {
            arguments[i] = Pop(task);
        }

        task.Child = host.StartChild(scriptId, arguments, task);
    }

    private static void End(ScriptTask task)
    {
        task.Result = task.Stack.Count > 0 ? task.Stack.Pop() : (ushort)0;
        task.Ended = true;
    }

    private static void JumpIf(ScriptTask task, bool take)
    {
        int target = ReadWord(task);
        if (take)
        {
            task.Cursor = target;
        }
    }

    private static void Binary(ScriptTask task, Func<ushort, ushort, ushort> op)
    {
        ushort right = Pop(task);
        ushort left = Pop(task);
        task.Stack.Push(op(left, right));
    }

    private static byte ReadByte(ScriptTask task)
    {
        if ((uint)task.Cursor >= (uint)task.Program.Bytecode.Length)
        {
            throw new InvalidOperationException($"Script {task.Program.Index} ran past its bytecode.");
        }

        return task.Program.Bytecode[task.Cursor++];
    }

    private static ushort ReadWord(ScriptTask task)
    {
        byte low = ReadByte(task);
        byte high = ReadByte(task);
        return (ushort)(low | (high << 8));
    }

    private static ushort ReadLocalWord(ScriptTask task, int offset) =>
        (ushort)(task.Locals[offset] | (task.Locals[offset + 1] << 8));

    private static void WriteLocalWord(ScriptTask task, int offset, ushort value)
    {
        task.Locals[offset] = (byte)value;
        task.Locals[offset + 1] = (byte)(value >> 8);
    }

    private static ushort Pop(ScriptTask task) =>
        task.Stack.Count == 0
            ? throw new InvalidOperationException($"Script {task.Program.Index} popped an empty stack.")
            : task.Stack.Pop();

    private static ushort Peek(ScriptTask task) =>
        task.Stack.Count == 0
            ? throw new InvalidOperationException($"Script {task.Program.Index} peeked an empty stack.")
            : task.Stack.Peek();

    private static ushort SignExtend(byte value) => value >= 0x80 ? (ushort)(0xFF00 | value) : value;
}
