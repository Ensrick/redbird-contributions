# Inline C with TinyCC

`RedBird.Extensions.InlineC` is an optional package for compiling C source into the current process and calling it from x86 or x64 inline hooks. 

It supports Windows and Linux processes on both architectures. Wine/Proton processes use the Windows ABI and Windows TinyCC build matching the process architecture. It does not sandbox source code.

TinyCC is loaded from `NativeCCompilerOptions.NativeLibraryPath`, `REDBIRD_LIBTCC_PATH`, the application's runtime/native directories, or the native loader's normal search path. A distributor that bundles TinyCC must ship its support files and comply with TinyCC's LGPL-2.1-or-later license.

```csharp
const string source = """
    unsigned long long message_path_hook(void *message) {
        return message != 0;
    }
    """;

using InlineCHandle<X64InlineHook> inlineC = tx.AddInlineC(
    hook,
    pattern,
    source,
    entryPoint: "message_path_hook",
    argumentCount: 1,
    argumentSetup: static (asm, abi) => asm.mov(abi.IntegerArgument(0), rbx));
```

The high-level helper accepts register arguments only: up to four integer/pointer arguments with the Microsoft x64 ABI and six with System V AMD64. It preserves flags, the integer return register, and volatile vector registers by default. Set `PreserveReturnRegister` to `false` when later stub instructions need the C function's return value.

On x86, TinyCC entry points use cdecl and arguments are passed on the stack. Describe them in C declaration order; RedBird handles stack order, alignment and caller cleanup:

```csharp
using RedBird.X86.Hooks.Transaction;
using static Iced.Intel.AssemblerRegisters;

using InlineCHandle<X86InlineHook> inlineC = tx.AddInlineC(
    hook,
    pattern,
    source,
    entryPoint: "message_path_hook",
    arguments:
    [
        NativeCX86Argument.FromRegister(ebx),
        NativeCX86Argument.FromOriginalStack(1),
        NativeCX86Argument.FromImmediate(42),
    ]);
```

`FromOriginalStack(0)` means the four-byte value at `[ESP]` at the hook site; slot one means `[ESP+4]`. 

At a normal function entry, slot zero is the return address and slot one is the first cdecl stack argument. 

At an interior hook site it is simply the stack layout at that exact instruction.

Compilation occurs in the transaction's prepare phase, after the target resolves. The returned `InlineCHandle<T>` owns the compiled module. Keep it alive while the hook can execute. Disposing it disables/disposes the hook before releasing TinyCC's executable allocation.

For completely manual lifetime management, compile separately:

```csharp
using NativeCModule module = NativeCCompiler.Compile(source);
ulong helper = module.GetFunction("message_path_hook");
```

Do not dispose a manually compiled module while machine code can still call one of its symbols. TinyCC compilation is serialized because its host API is not treated as thread-safe; already-compiled functions can be invoked concurrently according to the C code's own synchronization rules.
