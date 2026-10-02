using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace RedBird.Extensions.InlineC;

/// <summary>Owns a relocated in-memory TinyCC module and its executable code.</summary>
/// <remarks>Disposing invalidates every address and delegate obtained from this module.</remarks>
public sealed class NativeCModule : IDisposable
{
    private readonly LibTccApi _api;
    private readonly List<Delegate> _roots;
    private IntPtr _state;

    internal NativeCModule(LibTccApi api, IntPtr state, IReadOnlyList<string> diagnostics, List<Delegate> roots)
    {
        _api = api;
        _state = state;
        Diagnostics = diagnostics.ToArray();
        _roots = roots;
    }

    /// <summary>Warnings and informational diagnostics emitted during compilation.</summary>
    public IReadOnlyList<string> Diagnostics { get; }

    /// <summary>Gets the address of an exported C symbol.</summary>
    public UInt64 GetFunction(string name)
    {
        if (!TryGetFunction(name, out UInt64 address))
            throw new MissingMethodException($"TinyCC module does not export '{name}'. Ensure the function is not static and was not eliminated.");
        return address;
    }

    /// <summary>Attempts to get the address of an exported C symbol.</summary>
    public bool TryGetFunction(string name, out UInt64 address)
    {
        if (name is null) throw new ArgumentNullException(nameof(name));
        ThrowIfDisposed();
        IntPtr symbol;

        lock (NativeCCompiler.CompilerGate)
            symbol = _api.GetSymbol(_state, name);

        address = symbol == IntPtr.Zero ? 0 : NativeCCompiler.PointerToAddress(symbol);
        return symbol != IntPtr.Zero;
    }

    /// <summary>Gets an exported data or function symbol.</summary>
    public IntPtr GetSymbol(string name) => NativeCCompiler.AddressToPointer(GetFunction(name));

    /// <summary>Creates a managed delegate for an exported function.</summary>
    public TDelegate GetDelegate<TDelegate>(string name) where TDelegate : Delegate
        => Marshal.GetDelegateForFunctionPointer<TDelegate>(GetSymbol(name));

    /// <inheritdoc/>
    public void Dispose()
    {
        IntPtr state = _state;
        if (state == IntPtr.Zero)
            return;

        _state = IntPtr.Zero;

        lock (NativeCCompiler.CompilerGate)
            _api.Delete(state);

        _roots.Clear();
        GC.SuppressFinalize(this);
    }

    private void ThrowIfDisposed()
    {
        if (_state == IntPtr.Zero) throw new ObjectDisposedException(nameof(NativeCModule));
    }
}
