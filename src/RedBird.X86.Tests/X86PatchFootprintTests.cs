using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Iced.Intel;
using Xunit;
using RedBird.Abstractions.Hooks;
using RedBird.Abstractions.Hooks.Transaction;
using RedBird.Backends.NativeX86;
using RedBird.Core.Memory;
using RedBird.X86.Assembly;
using RedBird.X86.Hooks;
using RedBird.X86.Hooks.Transaction;
using RedBird.X86.Tests.Infrastructure;
using static Iced.Intel.AssemblerRegisters;

namespace RedBird.X86.Tests;

/// <summary>
/// Tests for <see cref="IPatchFootprint"/> on the 32-bit hook kinds: each reports exactly the module bytes it writes to (and, for clone hooks, shadows).
/// </summary>
public sealed class X86PatchFootprintTests
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int BinaryInt(int left, int right);

    // A cdecl "int f()" returning a constant via "mov eax, value" (5 bytes), padded to a 24-byte prologue.
    private static ExecutableX86Function Constant(int value)
        => ExecutableX86Function.Create(asm =>
        {
            asm.mov(eax, value);
            for (int i = 0; i < 19; i++)
                asm.nop();
            asm.ret();
        });

    [Fact]
    public void AssemblyPatch_ReportsThePaddedOverwrite_FromPreparedOn()
    {
        using ExecutableX86Function target = Constant(5);

        X86AssemblyPatch patch = new(target.Address);
        Assert.Empty(patch.PatchedRanges);   // nothing measured before Generate

        patch.Generate((asm, _) => asm.xor(eax, eax));   // 2-byte body over a 5-byte instruction

        PatchedRange range = Assert.Single(patch.PatchedRanges);
        Assert.Equal(target.Address, range.Address);
        Assert.Equal(5, range.Length);
        Assert.Equal(PatchedRangeKind.Overwritten, range.Kind);
    }

    [Fact]
    public void InlineHook_ReportsTheDisplacedInstructions()
    {
        using ExecutableX86Function target = Constant(5);

        using X86InlineHook hook = new(target.Address);
        hook.Generate((asm, instructions, _) => asm.nop());

        PatchedRange range = Assert.Single(hook.PatchedRanges);
        Assert.Equal(target.Address, range.Address);
        Assert.Equal(hook.DisplacedByteCount, range.Length);
        Assert.True(range.Length >= X86JumpFactory.PatchSize);
        Assert.Equal(PatchedRangeKind.Overwritten, range.Kind);
    }

    [Fact]
    public void Detour_ReportsTheDisplacedPrologue()
    {
        using ExecutableX86Function target = X86TestFunctions.Add();

        using X86Detour<BinaryInt> detour = (X86Detour<BinaryInt>)X86DetourBackend.Instance.CreateDetour(new DetourRequest<BinaryInt>
        {
            Name = "x86-footprint",
            TargetAddress = target.Address,
            Callback = (left, right) => 0,
        });

        PatchedRange range = Assert.Single(detour.PatchedRanges);
        Assert.Equal(detour.TargetAddress, range.Address);
        Assert.Equal(detour.DisplacedByteCount, range.Length);
        Assert.Equal(PatchedRangeKind.Overwritten, range.Kind);
    }

    [Fact]
    public void CloneHook_ReportsTheEntryAsOverwrittenAndTheRestAsShadowed()
    {
        using ExecutableX86Function target = Constant(5);

        using X86FunctionCloneHook hook = new(target.Address,
        [
            new FunctionClonePatch
            {
                Predicate = instruction => instruction.IP == target.Address,
                Generator = (Assembler asm, Instruction _, ref bool _) => asm.nop(),
            }
        ]);

        Assert.Empty(hook.PatchedRanges);   // entry length is measured by Compile
        hook.Compile();

        IReadOnlyList<PatchedRange> ranges = hook.PatchedRanges;
        Assert.Equal(2, ranges.Count);

        Assert.Equal(PatchedRangeKind.Overwritten, ranges[0].Kind);
        Assert.Equal(target.Address, ranges[0].Address);
        Assert.True(ranges[0].Length >= X86JumpFactory.PatchSize);

        Assert.Equal(PatchedRangeKind.Shadowed, ranges[1].Kind);
        Assert.Equal(ranges[0].End, ranges[1].Address);
        Assert.Equal(hook.FunctionByteLength, ranges[0].Length + ranges[1].Length);
    }

    [Fact]
    public void CommitResult_InstalledHooksExposeTheirFootprint()
    {
        using ExecutableX86Function target = Constant(5);

        using HookTransaction tx = new(
            ScanRegion.FromPointer((IntPtr)target.EntryPoint, target.CodeLength),
            loggerFactory: null,
            options: null);

        HookHandle<X86AssemblyPatch> handle = new();
        tx.AddAssemblyPatch(handle, HookTarget.FromAddress(target.Address), (asm, _) => asm.mov(eax, 42));

        CommitResult result = tx.Commit();

        IHook installed = Assert.Single(result.Installed);
        Assert.True(installed.HasPatchFootprint());
        PatchedRange range = Assert.Single(installed.GetPatchedRanges());
        Assert.Equal(target.Address, range.Address);
        Assert.Equal(5, range.Length);
    }
}
