using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace RedBird.Extensions.InlineC;

/// <summary>Compiles C source to process-local executable memory with TinyCC.</summary>
public static class NativeCCompiler
{
    internal static readonly object CompilerGate = new();

    /// <summary>Compiles and relocates one C translation unit.</summary>
    public static NativeCModule Compile(string source, NativeCCompilerOptions? options = null)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        options ??= new NativeCCompilerOptions();
        EnsureSupportedPlatform();

        lock (CompilerGate)
        {
            LibTccApi api = LibTccApi.Load(options.NativeLibraryPath);
            IntPtr state = api.New();
            if (state == IntPtr.Zero) throw new InvalidOperationException("tcc_new returned null.");

            List<string> diagnostics = [];
            List<Delegate> roots = [];
            LibTccApi.ErrorCallback errorCallback = (_, message) => diagnostics.Add(Utf8String.Read(message));
            roots.Add(errorCallback);

            try
            {
                api.SetErrorFunc(state, IntPtr.Zero, errorCallback);
                if (!string.IsNullOrWhiteSpace(options.LibraryPath))
                    api.SetLibPath(state, options.LibraryPath!);

                if (api.SetOutputType(state, LibTccApi.OutputMemory) < 0)
                    Fail("TinyCC rejected the in-memory output type.", diagnostics);

                string flags = options.WarningsAsErrors ? "-Wall -Werror" : "-Wall";
                if (!string.IsNullOrWhiteSpace(options.CompilerOptions))
                    flags += " " + options.CompilerOptions;

                if (api.SetOptions(state, flags) < 0)
                    Fail("TinyCC rejected compiler options.", diagnostics);

                foreach (string includePath in options.IncludePaths)
                    if (api.AddIncludePath(state, includePath) < 0) Fail($"TinyCC rejected include path '{includePath}'.", diagnostics);

                foreach (KeyValuePair<string, string?> define in options.Defines)
                    api.DefineSymbol(state, define.Key, define.Value);

                string unit = $"#line 1 \"{EscapeSourceName(options.SourceName)}\"\n{source}";
                if (api.CompileString(state, unit) < 0) Fail("TinyCC compilation failed.", diagnostics);

                foreach (NativeCSymbol symbol in options.Symbols)
                {
                    UInt64 address = symbol.Callback is null
                        ? symbol.Address
                        : PointerToAddress(Marshal.GetFunctionPointerForDelegate(symbol.Callback));
                    if (symbol.Callback is not null)
                        roots.Add(symbol.Callback);

                    if (address == 0 || api.AddSymbol(state, symbol.Name, new IntPtr(unchecked((long)address))) < 0)
                        Fail($"TinyCC could not add host symbol '{symbol.Name}'.", diagnostics);
                }

                if (api.Relocate(state) < 0)
                    Fail("TinyCC relocation failed.", diagnostics);

                return new NativeCModule(api, state, diagnostics, roots);
            }
            catch
            {
                api.Delete(state);
                throw;
            }
        }
    }

    private static void Fail(string message, IReadOnlyList<string> diagnostics) => throw new NativeCCompilationException(message, diagnostics);

    private static string EscapeSourceName(string value) => (value ?? "redbird-inline.c").Replace("\\", "/").Replace("\"", "'");

    internal static UInt64 PointerToAddress(IntPtr pointer)
        => IntPtr.Size == 4 ? unchecked((UInt32)pointer.ToInt32()) : unchecked((UInt64)pointer.ToInt64());

    internal static IntPtr AddressToPointer(UInt64 address)
    {
        if (IntPtr.Size == 4)
        {
            if (address > UInt32.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(address), "The address is outside the x86 virtual address space.");
            return new IntPtr(unchecked((Int32)(UInt32)address));
        }
        return new IntPtr(unchecked((Int64)address));
    }

    private static void EnsureSupportedPlatform()
    {
        if ((RuntimeInformation.ProcessArchitecture is not Architecture.X86 and not Architecture.X64) ||
            !(RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || RuntimeInformation.IsOSPlatform(OSPlatform.Linux)))
        {
            throw new PlatformNotSupportedException("RedBird InlineC supports x86 and x64 processes on Windows and Linux. Wine/Proton uses the Windows ABI and the matching Windows libtcc.dll architecture.");
        }
    }
}
