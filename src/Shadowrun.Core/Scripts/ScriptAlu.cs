namespace Shadowrun.Core.Scripts;

public static class ScriptAlu
{
    public const ushort True = 0xFFFF;

    public static ushort Boolean(ushort value) => value == 0 ? (ushort)0 : True;

    public static ushort Compare(byte opcode, ushort left, ushort right) => opcode switch
    {
        0x8A or 0xA2 => LessUnsigned(left, right),
        0x8C => Signed(left) < 0 ? True : LessUnsigned(left, right),
        0x8E => Signed(right) < 0 ? (ushort)0 : LessUnsigned(left, right),
        0x92 => right >= left ? True : (ushort)0,
        0x94 => Signed(left) < 0 ? True : right >= left ? True : (ushort)0,
        0x96 => Signed(right) < 0 ? (ushort)0 : right >= left ? True : (ushort)0,
        0x9A => right < left ? True : (ushort)0,
        0x9C => Signed(left) < 0 ? (ushort)0 : right < left ? True : (ushort)0,
        0x9E => Signed(right) < 0 ? True : right < left ? True : (ushort)0,
        0xA4 => Signed(left) < 0 ? (ushort)0 : AtLeastUnsigned(left, right),
        0xA6 => Signed(right) < 0 ? True : AtLeastUnsigned(left, right),
        0xAA or 0xB0 => left == right ? True : (ushort)0,
        0xAC => Signed(left) < 0 ? (ushort)0 : left != right ? True : (ushort)0,
        0xAE => Signed(right) < 0 ? (ushort)0 : True,
        0xB2 or 0xB8 => left != right ? True : (ushort)0,
        0xB4 => Signed(left) < 0 ? True : left != right ? True : (ushort)0,
        0xB6 => Signed(right) < 0 ? True : left != right ? True : (ushort)0,
        _ => throw new InvalidOperationException($"Opcode {opcode:X2} is not a compare.")
    };

    public static ushort Add(ushort left, ushort right) => (ushort)(left + right);

    public static ushort Subtract(ushort left, ushort right) => (ushort)(left - right);

    /// <summary>
    /// The high byte of the left value is multiplied by the high byte of the right one, not the low byte.
    /// The product is exact while the left value is below 256.
    /// </summary>
    public static ushort Multiply(byte opcode, ushort left, ushort right)
    {
        bool negate = TakeSigns(opcode is 0x62 or 0x66, opcode is 0x64 or 0x66, ref left, ref right);
        int product = (left & 0xFF) * right + (((left >> 8) * (right >> 8)) << 8);
        return Signed(product, negate);
    }

    /// <summary>
    /// A divisor of 256 or more is halved with the dividend until it fits a byte, so the quotient can be one too high.
    /// Dividing by 0 gives every bit set.
    /// </summary>
    public static ushort Divide(byte opcode, ushort left, ushort right)
    {
        bool negate = TakeSigns(opcode is 0x6A or 0x6E, opcode is 0x6C or 0x6E, ref left, ref right);
        while (right >= 0x100)
        {
            left >>= 1;
            right >>= 1;
        }

        return Signed(right == 0 ? 0xFFFF : left / right, negate);
    }

    /// <summary>Equal values leave the left value, not 0. The left sign alone does not change what is divided.</summary>
    public static ushort Remainder(byte opcode, ushort left, ushort right)
    {
        ushort original = left;
        bool negate = TakeSigns(opcode is 0x72 or 0x76, opcode is 0x74 or 0x76, ref left, ref right);
        if (opcode == 0x72)
        {
            left = original;
        }

        if (right >= left)
        {
            return left;
        }

        return right == 0
            ? throw new InvalidOperationException("Remainder by 0 never finishes.")
            : Signed(left % right, negate);
    }

    public static ushort ShiftLeft(ushort value, ushort count) => count > 15 ? (ushort)0 : (ushort)(value << count);

    public static ushort ShiftRight(ushort value, ushort count) => count > 15 ? (ushort)0 : (ushort)(value >> count);

    /// <summary>Makes the signed operands positive. Returns true when the result has to be negated.</summary>
    private static bool TakeSigns(bool leftSigned, bool rightSigned, ref ushort left, ref ushort right)
    {
        bool negate = false;
        if (leftSigned && Signed(left) < 0)
        {
            left = (ushort)-left;
            negate = true;
        }

        if (rightSigned && Signed(right) < 0)
        {
            right = (ushort)-right;
            negate = !negate;
        }

        return negate;
    }

    private static ushort Signed(int magnitude, bool negate) => (ushort)(negate ? -magnitude : magnitude);

    private static ushort AtLeastUnsigned(ushort left, ushort right) =>
        right != 0 && left >= right ? True : (ushort)0;

    private static ushort LessUnsigned(ushort left, ushort right) =>
        right == 0 || left < right ? True : (ushort)0;

    private static short Signed(ushort value) => (short)value;
}
