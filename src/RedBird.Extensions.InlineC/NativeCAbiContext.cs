using System;
using Iced.Intel;
using static Iced.Intel.AssemblerRegisters;

namespace RedBird.Extensions.InlineC;

/// <summary>Describes the native ABI used by a compiled C callback.</summary>
public sealed class NativeCAbiContext
{
    private static readonly AssemblerRegister64[] WindowsArguments = [rcx, rdx, r8, r9];
    private static readonly AssemblerRegister64[] SystemVArguments = [rdi, rsi, rdx, rcx, r8, r9];

    internal NativeCAbiContext(bool windows) => IsWindows = windows;

    /// <summary>True for Microsoft x64; false for System V AMD64.</summary>
    public bool IsWindows { get; }
    /// <summary>Number of integer/pointer arguments supported by the high-level register-only helper.</summary>
    public int IntegerRegisterCount => IsWindows ? 4 : 6;

    /// <summary>Gets the ABI register for a zero-based integer/pointer argument.</summary>
    public AssemblerRegister64 IntegerArgument(int index)
    {
        AssemblerRegister64[] registers = IsWindows ? WindowsArguments : SystemVArguments;
        if ((uint)index >= (uint)registers.Length) 
            throw new ArgumentOutOfRangeException(nameof(index));

        return registers[index];
    }
}
