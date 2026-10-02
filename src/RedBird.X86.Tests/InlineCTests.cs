using System;
using System.IO;
using System.Runtime.InteropServices;
using Iced.Intel;
using RedBird.Extensions.InlineC;
using Xunit;
using static Iced.Intel.AssemblerRegisters;

namespace RedBird.X86.Tests;

public sealed class InlineCTests
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int BinaryInt(int first, int second);

    [Fact]
    public void CdeclEmitter_ForwardsRegisterOriginalStackAndImmediateArguments()
    {
        Assert.Equal(Architecture.X86, RuntimeInformation.ProcessArchitecture);

        using ExecutableX86Function target = ExecutableX86Function.Create(assembler =>
        {
            assembler.mov(eax, __dword_ptr[esp + 4]);
            assembler.add(eax, __dword_ptr[esp + 8]);
            assembler.add(eax, __dword_ptr[esp + 12]);
            assembler.ret();
        });

        using ExecutableX86Function callSite = ExecutableX86Function.Create(assembler =>
        {
            assembler.mov(ecx, 10);
            X86CdeclCallEmitter.Emit(
                assembler,
                target.Address,
                preserveEax: false,
                preserveXmm: true,
                preserveFlags: true,
                arguments:
                [
                    NativeCX86Argument.FromRegister(ecx),
                    NativeCX86Argument.FromOriginalStack(1),
                    NativeCX86Argument.FromImmediate(3),
                ]);
            assembler.ret();
        });

        Assert.Equal(20, callSite.GetDelegate<BinaryInt>()(7, 99));
    }

    [Fact]
    public void CdeclEmitter_AssemblesWithNoArgumentsAndPreservedEax()
    {
        Assembler assembler = new(32);
        X86CdeclCallEmitter.Emit(assembler, 0x1234, true, true, true, []);

        using MemoryStream stream = new();
        Assert.True(assembler.TryAssemble(new StreamCodeWriter(stream), 0x0040_0000, out string? error, out _), error);
    }

    [Fact]
    public void OriginalStackArgument_RejectsNegativeSlots()
        => Assert.Throws<ArgumentOutOfRangeException>(() => NativeCX86Argument.FromOriginalStack(-1));
}
