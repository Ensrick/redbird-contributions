using System;
using System.IO;
using System.Linq;
using Iced.Intel;
using RedBird.Extensions.InlineC;
using Xunit;
using static Iced.Intel.AssemblerRegisters;

namespace RedBird.X64.Tests;

public sealed class InlineCTests
{
    [Fact]
    public void AbiContext_UsesExpectedRegisterOrders()
    {
        NativeCAbiContext windows = new(true);
        Assembler windowsAssembler = new(64);
        windowsAssembler.mov(windows.IntegerArgument(0), rax);
        windowsAssembler.mov(windows.IntegerArgument(3), rax);
        Assert.Equal(Register.RCX, windowsAssembler.Instructions[0].Op0Register);
        Assert.Equal(Register.R9, windowsAssembler.Instructions[1].Op0Register);
        Assert.Throws<ArgumentOutOfRangeException>(() => windows.IntegerArgument(4));

        NativeCAbiContext systemV = new(false);
        Assembler systemVAssembler = new(64);
        systemVAssembler.mov(systemV.IntegerArgument(0), rax);
        systemVAssembler.mov(systemV.IntegerArgument(5), rax);
        Assert.Equal(Register.RDI, systemVAssembler.Instructions[0].Op0Register);
        Assert.Equal(Register.R9, systemVAssembler.Instructions[1].Op0Register);
        Assert.Throws<ArgumentOutOfRangeException>(() => systemV.IntegerArgument(6));
    }

    [Fact]
    public void SystemVEmitter_PreservesRedZoneAlignsStackAndRestoresState()
    {
        Assembler assembler = new(64);
        SystemVCallEmitter.Emit(assembler, 0x1234_5678_9ABC_DEF0, _ => { }, true, true, true);

        Assert.Equal(Mnemonic.Sub, assembler.Instructions[0].Mnemonic);
        Assert.Equal(Register.RSP, assembler.Instructions[0].Op0Register);
        Assert.Equal(32, assembler.Instructions.Count(instruction => instruction.Mnemonic == Mnemonic.Movdqu));
        Assert.Contains(assembler.Instructions, instruction => instruction.Mnemonic == Mnemonic.And && instruction.Op0Register == Register.RSP);
        Assert.Equal(Mnemonic.Add, assembler.Instructions[^1].Mnemonic);

        using MemoryStream stream = new();
        Assert.True(assembler.TryAssemble(new StreamCodeWriter(stream), 0x0000_7FF0_0000_0000, out string? error, out _), error);
    }
}
