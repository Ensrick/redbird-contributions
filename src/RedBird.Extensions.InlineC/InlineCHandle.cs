using System;
using RedBird.Abstractions.Hooks;
using RedBird.Abstractions.Hooks.Transaction;

namespace RedBird.Extensions.InlineC;

/// <summary>Owns an InlineC hook registration and its compiled TinyCC module.</summary>
/// <remarks>Keep this object alive while the hook may execute. Dispose it to tear down the hook and then release its native code.</remarks>
public sealed class InlineCHandle<THook> : IDisposable where THook : class, IHook
{
    private readonly object _gate = new();
    private NativeCModule? _module;
    private bool _disposed;

    internal InlineCHandle(HookHandle<THook> hook) => Hook = hook;

    /// <summary>The transaction's normal typed hook handle.</summary>
    public HookHandle<THook> Hook { get; }

    /// <summary>The compiled module after preparation succeeds; otherwise null.</summary>
    public NativeCModule? Module { get { lock (_gate) return _module; } }

    /// <summary>Returns the compiled module or throws if preparation has not succeeded.</summary>
    public NativeCModule RequireModule()
    {
        lock (_gate)
            return _module ?? throw new InvalidOperationException("The InlineC module is unavailable because preparation has not succeeded.");
    }

    internal void AttachModule(NativeCModule module)
    {
        if (module is null) throw new ArgumentNullException(nameof(module));
        lock (_gate)
        {
            if (_disposed)
            {
                module.Dispose();
                throw new ObjectDisposedException(nameof(InlineCHandle<THook>));
            }
            if (_module is not null)
            {
                module.Dispose();
                throw new InvalidOperationException("A TinyCC module is already attached.");
            }
            _module = module;
        }
    }

    /// <summary>Disables/disposes the hook first, then releases TinyCC's executable allocation.</summary>
    public void Dispose()
    {
        NativeCModule? module;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            module = _module;
            _module = null;
        }

        Hook.Hook?.Dispose();
        module?.Dispose();
        GC.SuppressFinalize(this);
    }
}
