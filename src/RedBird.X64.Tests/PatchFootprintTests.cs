using System;
using System.Collections.Generic;
using Xunit;
using RedBird.Abstractions.Hooks;
using RedBird.Abstractions.Hooks.Transaction;
using RedBird.Backends.NativeX64;
using RedBird.Core.Memory;
using RedBird.X64.Hooks;
using RedBird.X64.Hooks.Transaction;
using RedBird.X64.Tests.Infrastructure;
using static Iced.Intel.AssemblerRegisters;

namespace RedBird.X64.Tests;

/// <summary>
/// Tests for <see cref="IPatchFootprint"/>: every built-in x64 hook kind reports exactly the module bytes it writes to (and, for clone hooks, shadows), so consumers can detect overlapping patch sites.
/// </summary>
public sealed class PatchFootprintTests
{
    // =========================================================================
    // PatchedRange
    // =========================================================================

    [Theory]
    [InlineData(0x1000UL, 4, true)]    // identical start
    [InlineData(0x0FFCUL, 5, true)]    // ends on the first byte
    [InlineData(0x0FFCUL, 4, false)]   // ends right before
    [InlineData(0x100FUL, 1, true)]    // last byte
    [InlineData(0x1010UL, 4, false)]   // starts right after
    [InlineData(0x0F00UL, 0x200, true)] // fully contains
    [InlineData(0x1004UL, 0, false)]   // empty query never overlaps
    public void PatchedRange_Overlaps_UsesHalfOpenIntervals(UInt64 address, int length, bool expected)
    {
        PatchedRange range = new(0x1000, 0x10, PatchedRangeKind.Overwritten);
        Assert.Equal(expected, range.Overlaps(address, length));
    }

    [Fact]
    public void PatchedRange_RejectsNegativeLength()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new PatchedRange(0x1000, -1, PatchedRangeKind.Overwritten));

    // =========================================================================
    // Hook kinds
    // =========================================================================

    [Fact]
    public void AssemblyPatch_ReportsThePaddedOverwrite_FromPreparedOn()
    {
        using ExecutableFunction target = TestFunctions.Constant(5);

        X64AssemblyPatch patch = new(target.Address);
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
        using ExecutableFunction target = TestFunctions.Constant(5);

        using X64InlineHook hook = new(target.Address, minHookSize: 14);
        hook.Generate((asm, _, _) => asm.nop());

        PatchedRange range = Assert.Single(hook.PatchedRanges);
        Assert.Equal(target.Address, range.Address);
        Assert.Equal(hook.DisplacedByteCount, range.Length);
        Assert.True(range.Length >= 14);
        Assert.Equal(PatchedRangeKind.Overwritten, range.Kind);
    }

    [Fact]
    public void NativeDetour_ReportsTheDisplacedPrologue()
    {
        NativeDetourBackend backend = new(NativeDetourOptions.Default);
        using ExecutableFunction target = TestFunctions.Add();

        using NativeDetour<TestDelegates.BinaryInt> detour =
            (NativeDetour<TestDelegates.BinaryInt>)backend.CreateDetour(
                BackendCatalog.Request<TestDelegates.BinaryInt>(target.Address, (a, b) => 0, "footprint"));

        PatchedRange range = Assert.Single(detour.PatchedRanges);
        Assert.Equal(detour.TargetAddress, range.Address);
        Assert.Equal(detour.DisplacedByteCount, range.Length);
        Assert.Equal(PatchedRangeKind.Overwritten, range.Kind);
    }

    [Fact]
    public void CloneHook_ReportsTheEntryAsOverwrittenAndTheRestAsShadowed()
    {
        using ExecutableFunction target = TestFunctions.Constant(5);

        using X64FunctionCloneHook hook = new(target.Address,
        [
            new FunctionClonePatch
            {
                Predicate = instruction => instruction.IP == target.Address,
                Generator = (asm, _, ref _) => asm.nop(),
            }
        ]);

        Assert.Empty(hook.PatchedRanges);   // entry length is measured by Compile
        hook.Compile();

        IReadOnlyList<PatchedRange> ranges = hook.PatchedRanges;
        Assert.Equal(2, ranges.Count);

        Assert.Equal(PatchedRangeKind.Overwritten, ranges[0].Kind);
        Assert.Equal(target.Address, ranges[0].Address);
        Assert.True(ranges[0].Length >= CodePatch.AbsoluteJumpSize);

        Assert.Equal(PatchedRangeKind.Shadowed, ranges[1].Kind);
        Assert.Equal(ranges[0].End, ranges[1].Address);
        Assert.Equal(hook.FunctionByteLength, ranges[0].Length + ranges[1].Length);
    }

    [Fact]
    public void Extensions_ReturnTheFootprintThroughIHook()
    {
        using ExecutableFunction target = TestFunctions.Constant(5);

        X64AssemblyPatch patch = new(target.Address);
        patch.Generate((asm, _) => asm.mov(eax, 42));
        IHook hook = patch;

        Assert.True(hook.HasPatchFootprint());
        Assert.Equal(patch.PatchedRanges, hook.GetPatchedRanges());
    }

    // =========================================================================
    // Transaction integration
    // =========================================================================

    [Fact]
    public void CommitResult_InstalledHooksExposeTheirFootprint()
    {
        using ExecutableFunction target = TestFunctions.Constant(5);

        HookTransaction tx = new(
            ScanRegion.FromPointer((IntPtr)target.Address, target.CodeLength),
            loggerFactory: null,
            new HookTransactionOptions { Backend = BackendCatalog.Resolve(BackendCatalog.NativeX64) });

        HookHandle<X64AssemblyPatch> handle = new();
        tx.AddAssemblyPatch(handle, target.Address, static (asm, _) => asm.mov(eax, 42));

        CommitResult result = tx.Commit();

        IHook installed = Assert.Single(result.Installed);
        PatchedRange range = Assert.Single(installed.GetPatchedRanges());
        Assert.Equal(target.Address, range.Address);
        Assert.Equal(5, range.Length);
        Assert.True(range.Overlaps(target.Address + 2, 1));

        installed.Dispose();
    }
}
