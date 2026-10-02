using System;
using RedBird.Abstractions.Hooks;
using RedBird.Abstractions.Hooks.Transaction;
using RedBird.X86.Extensions;
using RedBird.X86.Hooks;
using X86HookTransaction = RedBird.X86.Hooks.Transaction.HookTransaction;

namespace RedBird.Extensions.InlineC;

/// <summary>Adds TinyCC-backed cdecl callbacks to x86 hook transactions.</summary>
public static class X86HookTransactionInlineCExtensions
{
    /// <summary>
    /// Compiles <paramref name="source"/> during hook preparation and invokes its cdecl
    /// <paramref name="entryPoint"/> from an x86 inline-hook stub.
    /// </summary>
    /// <remarks>
    /// Arguments are declared in C parameter order. 
    /// RedBird creates the corresponding cdecl stack layout, preserves the interrupted state, aligns ESP to 16 bytes before CALL, and retains the compiled module for the process lifetime.
    /// </remarks>
    public static InlineCHandle<X86InlineHook> AddInlineC(
        this X86HookTransaction transaction,
        HookHandle<X86InlineHook> handle,
        HookTarget target,
        string source,
        string entryPoint,
        NativeCX86Argument[]? arguments = null,
        InlineCOptions? options = null,
        string name = "")
    {
        if (transaction is null) throw new ArgumentNullException(nameof(transaction));
        if (handle is null) throw new ArgumentNullException(nameof(handle));
        if (source is null) throw new ArgumentNullException(nameof(source));
        if (entryPoint is null) throw new ArgumentNullException(nameof(entryPoint));
        arguments ??= [];
        options ??= InlineCOptions.Default;

        // Registration may be followed by a delayed transaction commit. Copy the mutable array
        // now so caller changes cannot silently alter the generated ABI later.
        NativeCX86Argument[] capturedArguments = (NativeCX86Argument[])arguments.Clone();

        InlineCHandle<X86InlineHook> owner = new(handle);
        transaction.AddInline(handle, target, (assembler, overwritten, _) =>
        {
            NativeCModule? module = null;
            try
            {
                module = NativeCCompiler.Compile(source, options.Compiler);
                UInt64 callback = module.GetFunction(entryPoint);

                if (options.Placement == OverwrittenInstructionPlacement.BeforeCallback)
                    assembler.AddInstructions(overwritten);

                X86CdeclCallEmitter.Emit(
                    assembler,
                    callback,
                    options.PreserveReturnRegister,
                    options.PreserveVectorRegisters,
                    options.PreserveFlags,
                    capturedArguments);

                if (options.Placement == OverwrittenInstructionPlacement.AfterCallback)
                    assembler.AddInstructions(overwritten);

                owner.AttachModule(module);
                module = null;
            }
            finally
            {
                module?.Dispose();
            }
        }, options.X86HookSize, name);
        return owner;
    }

    /// <summary>Registers an x86 InlineC hook and returns a new handle.</summary>
    public static InlineCHandle<X86InlineHook> AddInlineC(
        this X86HookTransaction transaction,
        HookTarget target,
        string source,
        string entryPoint,
        NativeCX86Argument[]? arguments = null,
        InlineCOptions? options = null,
        string name = "")
        => transaction.AddInlineC(new HookHandle<X86InlineHook>(), target, source, entryPoint, arguments, options, name);
}
