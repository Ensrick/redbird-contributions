using System;
using Iced.Intel;

namespace RedBird.Extensions.InlineC;

/// <summary>Describes one 32-bit cdecl argument passed to an x86 InlineC callback.</summary>
public readonly struct NativeCX86Argument
{
    private NativeCX86Argument(NativeCX86ArgumentKind kind, AssemblerRegister32 register, UInt32 value)
    {
        Kind = kind;
        Register = register;
        Value = value;
    }

    internal NativeCX86ArgumentKind Kind { get; }
    internal AssemblerRegister32 Register { get; }
    internal UInt32 Value { get; }

    /// <summary>Copies the hook-site value of a 32-bit general-purpose register.</summary>
    public static NativeCX86Argument FromRegister(AssemblerRegister32 register)
        => new(NativeCX86ArgumentKind.Register, register, 0);

    /// <summary>Passes a literal 32-bit bit pattern.</summary>
    public static NativeCX86Argument FromImmediate(UInt32 value)
        => new(NativeCX86ArgumentKind.Immediate, default, value);

    /// <summary>
    /// Copies a four-byte slot from the unmodified hook-site stack. Slot zero is <c>[ESP]</c>,
    /// slot one is <c>[ESP+4]</c>, and so on.
    /// </summary>
    public static NativeCX86Argument FromOriginalStack(int slotIndex)
    {
        if (slotIndex < 0) throw new ArgumentOutOfRangeException(nameof(slotIndex));
        return new NativeCX86Argument(NativeCX86ArgumentKind.OriginalStack, default, checked((UInt32)slotIndex));
    }
}

internal enum NativeCX86ArgumentKind
{
    Register,
    Immediate,
    OriginalStack,
}
