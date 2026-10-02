using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace RedBird.Extensions.InlineC;

internal sealed class LibTccApi
{
    internal const int OutputMemory = 1;
    private static readonly object LoadGate = new();
    private static readonly Dictionary<string, LibTccApi> Instances = new(StringComparer.OrdinalIgnoreCase);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void ErrorCallback(IntPtr opaque, IntPtr message);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate IntPtr NewDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void DeleteDelegate(IntPtr state);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void SetErrorDelegate(IntPtr state, IntPtr opaque, ErrorCallback callback);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void SetStringDelegate(IntPtr state, IntPtr value);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int IntStringDelegate(IntPtr state, IntPtr value);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void DefineDelegate(IntPtr state, IntPtr name, IntPtr value);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int SetOutputDelegate(IntPtr state, int outputType);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int AddSymbolDelegate(IntPtr state, IntPtr name, IntPtr value);
    // TinyCC 0.9.27 accepts (state, TCC_RELOCATE_AUTO); newer mob builds accept only state.
    // Supplying the second register argument remains ABI-safe when the callee ignores it.
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int RelocateDelegate(IntPtr state, IntPtr destination);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate IntPtr GetSymbolDelegate(IntPtr state, IntPtr name);

    private readonly NewDelegate _new;
    private readonly DeleteDelegate _delete;
    private readonly SetErrorDelegate _setError;
    private readonly SetStringDelegate _setLibPath;
    private readonly IntStringDelegate _setOptions;
    private readonly SetOutputDelegate _setOutput;
    private readonly IntStringDelegate _addInclude;
    private readonly DefineDelegate _define;
    private readonly IntStringDelegate _compile;
    private readonly AddSymbolDelegate _addSymbol;
    private readonly RelocateDelegate _relocate;
    private readonly GetSymbolDelegate _getSymbol;

    private LibTccApi(IntPtr library)
    {
        _new = Bind<NewDelegate>(library, "tcc_new");
        _delete = Bind<DeleteDelegate>(library, "tcc_delete");
        _setError = Bind<SetErrorDelegate>(library, "tcc_set_error_func");
        _setLibPath = Bind<SetStringDelegate>(library, "tcc_set_lib_path");
        _setOptions = Bind<IntStringDelegate>(library, "tcc_set_options");
        _setOutput = Bind<SetOutputDelegate>(library, "tcc_set_output_type");
        _addInclude = Bind<IntStringDelegate>(library, "tcc_add_include_path");
        _define = Bind<DefineDelegate>(library, "tcc_define_symbol");
        _compile = Bind<IntStringDelegate>(library, "tcc_compile_string");
        _addSymbol = Bind<AddSymbolDelegate>(library, "tcc_add_symbol");
        _relocate = Bind<RelocateDelegate>(library, "tcc_relocate");
        _getSymbol = Bind<GetSymbolDelegate>(library, "tcc_get_symbol");
    }

    internal static LibTccApi Load(string? explicitPath)
    {
        string key = explicitPath ?? Environment.GetEnvironmentVariable("REDBIRD_LIBTCC_PATH") ?? string.Empty;
        lock (LoadGate)
        {
            if (Instances.TryGetValue(key, out LibTccApi? cached)) return cached;
            IntPtr library = NativeLoader.Load(key);
            LibTccApi api = new(library);
            Instances.Add(key, api);
            return api;
        }
    }

    internal IntPtr New() => _new();
    internal void Delete(IntPtr state) => _delete(state);
    internal void SetErrorFunc(IntPtr state, IntPtr opaque, ErrorCallback callback) => _setError(state, opaque, callback);
    internal void SetLibPath(IntPtr state, string value) { using Utf8String s = new(value); _setLibPath(state, s.Pointer); }
    internal int SetOptions(IntPtr state, string value) { using Utf8String s = new(value); return _setOptions(state, s.Pointer); }
    internal int SetOutputType(IntPtr state, int value) => _setOutput(state, value);
    internal int AddIncludePath(IntPtr state, string value) { using Utf8String s = new(value); return _addInclude(state, s.Pointer); }
    internal void DefineSymbol(IntPtr state, string name, string? value) { using Utf8String n = new(name); using Utf8String v = new(value); _define(state, n.Pointer, v.Pointer); }
    internal int CompileString(IntPtr state, string source) { using Utf8String s = new(source); return _compile(state, s.Pointer); }
    internal int AddSymbol(IntPtr state, string name, IntPtr value) { using Utf8String n = new(name); return _addSymbol(state, n.Pointer, value); }
    internal int Relocate(IntPtr state) => _relocate(state, new IntPtr(1));
    internal IntPtr GetSymbol(IntPtr state, string name) { using Utf8String n = new(name); return _getSymbol(state, n.Pointer); }

    private static T Bind<T>(IntPtr library, string name) where T : Delegate
        => Marshal.GetDelegateForFunctionPointer<T>(NativeLoader.GetExport(library, name));

    private static class NativeLoader
    {
        internal static IntPtr Load(string requested)
        {
            List<string> candidates = [];
            if (!string.IsNullOrWhiteSpace(requested)) candidates.Add(requested);
            string baseDir = AppContext.BaseDirectory;
            string architecture = RuntimeInformation.ProcessArchitecture == Architecture.X86 ? "x86" : "x64";
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                candidates.Add(Path.Combine(baseDir, "runtimes", $"win-{architecture}", "native", "libtcc.dll"));
                candidates.Add(Path.Combine(baseDir, "libtcc.dll"));
                candidates.Add("libtcc.dll");
            }
            else
            {
                candidates.Add(Path.Combine(baseDir, "runtimes", $"linux-{architecture}", "native", "libtcc.so"));
                candidates.Add(Path.Combine(baseDir, "libtcc.so"));
                candidates.Add("libtcc.so");
            }

            foreach (string candidate in candidates)
            {
                IntPtr handle = LoadOne(candidate);
                if (handle != IntPtr.Zero) return handle;
            }
            throw new DllNotFoundException("Could not load TinyCC. Set NativeCCompilerOptions.NativeLibraryPath or REDBIRD_LIBTCC_PATH to libtcc.dll/libtcc.so.");
        }

        internal static IntPtr GetExport(IntPtr library, string name)
        {
#if NET10_0_OR_GREATER
            return NativeLibrary.GetExport(library, name);
#else
            IntPtr address = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? GetProcAddress(library, name)
                : dlsym(library, name);
            if (address == IntPtr.Zero) throw new EntryPointNotFoundException(name);
            return address;
#endif
        }

        private static IntPtr LoadOne(string name)
        {
#if NET10_0_OR_GREATER
            return NativeLibrary.TryLoad(name, out IntPtr handle) ? handle : IntPtr.Zero;
#else
            return RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? LoadLibraryW(name)
                : dlopen(name, 2);
#endif
        }

#if NET48
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr LoadLibraryW(string fileName);
        [DllImport("kernel32", CharSet = CharSet.Ansi, SetLastError = true)] private static extern IntPtr GetProcAddress(IntPtr module, string name);
        [DllImport("libdl.so.2", CharSet = CharSet.Ansi)] private static extern IntPtr dlopen(string fileName, int flags);
        [DllImport("libdl.so.2", CharSet = CharSet.Ansi)] private static extern IntPtr dlsym(IntPtr module, string name);
#endif
    }
}
