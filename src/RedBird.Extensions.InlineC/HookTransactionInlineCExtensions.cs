using System;
using Iced.Intel;
using RedBird.Abstractions.Hooks;
using RedBird.Abstractions.Hooks.Transaction;
using RedBird.Core.Platform;
using RedBird.X64.Extensions;
using RedBird.X64.Hooks;
using RedBird.X64.Hooks.Transaction;

namespace RedBird.Extensions.InlineC;

/// <summary>Adds TinyCC-backed callbacks to x64 hook transactions.</summary>
public static class HookTransactionInlineCExtensions
{
    /// <summary>Compiles <paramref name="source"/> during hook preparation and invokes <paramref name="entryPoint"/> from the inline stub.</summary>
    /// <remarks>
    /// This overload supports integer/pointer arguments passed in ABI registers only: four on Windows and six on Linux.
    /// The compiled module is retained for the process lifetime because generated hook stubs contain its raw addresses.
    /// </remarks>
    public static InlineCHandle<X64InlineHook> AddInlineC(
        this HookTransaction transaction,
        HookHandle<X64InlineHook> handle,
        HookTarget target,
        string source,
        string entryPoint,
        int argumentCount = 0,
        Action<Assembler, NativeCAbiContext>? argumentSetup = null,
        InlineCOptions? options = null,
        string name = "")
    {
        if (transaction is null) throw new ArgumentNullException(nameof(transaction));
        if (handle is null) throw new ArgumentNullException(nameof(handle));
        if (source is null) throw new ArgumentNullException(nameof(source));
        if (entryPoint is null) throw new ArgumentNullException(nameof(entryPoint));
        options ??= InlineCOptions.Default;

        bool windows = PlatformInfo.IsWindows;
        NativeCAbiContext abi = new(windows);
        if (argumentCount < 0 || argumentCount > abi.IntegerRegisterCount)
            throw new ArgumentOutOfRangeException(nameof(argumentCount), $"The high-level {(windows ? "Microsoft x64" : "System V AMD64")} helper supports 0..{abi.IntegerRegisterCount} register arguments.");

        InlineCHandle<X64InlineHook> owner = new(handle);
        transaction.AddInline(handle, target, (assembler, overwritten, _) =>
        {
            NativeCModule? module = null;
            try
            {
                module = NativeCCompiler.Compile(source, options.Compiler);
                UInt64 callback = module.GetFunction(entryPoint);

                if (options.Placement == OverwrittenInstructionPlacement.BeforeCallback)
                    assembler.AddInstructions(overwritten);

                Action<Assembler> prepare = asm => argumentSetup?.Invoke(asm, abi);
                if (windows)
                {
                    if (options.PreserveFlags) assembler.pushfq();
                    assembler.X64FastcallSafe(callback, argumentCount, prepare, preserveRAX: options.PreserveReturnRegister, preserveXMM: options.PreserveVectorRegisters);
                    if (options.PreserveFlags) assembler.popfq();
                }
                else
                {
                    SystemVCallEmitter.Emit(assembler, callback, prepare, options.PreserveReturnRegister, options.PreserveVectorRegisters, preserveFlags: options.PreserveFlags);
                }

                if (options.Placement == OverwrittenInstructionPlacement.AfterCallback)
                    assembler.AddInstructions(overwritten);

                owner.AttachModule(module);
                module = null;
            }
            finally
            {
                module?.Dispose();
            }
        }, options.HookSize, name);
        return owner;
    }

    /// <summary>Registers an InlineC hook and returns a new handle.</summary>
    public static InlineCHandle<X64InlineHook> AddInlineC(
        this HookTransaction transaction,
        HookTarget target,
        string source,
        string entryPoint,
        int argumentCount = 0,
        Action<Assembler, NativeCAbiContext>? argumentSetup = null,
        InlineCOptions? options = null,
        string name = "")
        => transaction.AddInlineC(new HookHandle<X64InlineHook>(), target, source, entryPoint, argumentCount, argumentSetup, options, name);
}
