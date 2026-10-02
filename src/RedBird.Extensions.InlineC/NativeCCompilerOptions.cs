using System;
using System.Collections.Generic;

namespace RedBird.Extensions.InlineC;

/// <summary>Configures one in-memory TinyCC compilation.</summary>
public sealed class NativeCCompilerOptions
{
    /// <summary>Optional full path to libtcc.dll or libtcc.so.</summary>
    public string? NativeLibraryPath { get; init; }

    /// <summary>Optional TinyCC installation directory passed to <c>tcc_set_lib_path</c>.</summary>
    public string? LibraryPath { get; init; }

    /// <summary>Name reported by TinyCC diagnostics.</summary>
    public string SourceName { get; init; } = "redbird-inline.c";

    /// <summary>Additional raw TinyCC command-line options.</summary>
    public string? CompilerOptions { get; init; }

    /// <summary>Whether warnings are promoted to compilation errors.</summary>
    public bool WarningsAsErrors { get; init; } = true;

    /// <summary>Include search paths.</summary>
    public IList<string> IncludePaths { get; } = new List<string>();

    /// <summary>Preprocessor definitions; a null value defines the name without a replacement.</summary>
    public IDictionary<string, string?> Defines { get; } = new Dictionary<string, string?>(StringComparer.Ordinal);

    /// <summary>Native symbols made visible to the compiled unit.</summary>
    public IList<NativeCSymbol> Symbols { get; } = new List<NativeCSymbol>();
}

/// <summary>A symbol supplied by the host to TinyCC.</summary>
public sealed class NativeCSymbol
{
    /// <summary>Creates a symbol backed by an unmanaged address.</summary>
    public NativeCSymbol(string name, UInt64 address)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Address = address;
    }

    /// <summary>Creates a symbol backed by a pinned managed delegate.</summary>
    public NativeCSymbol(string name, Delegate callback)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Callback = callback ?? throw new ArgumentNullException(nameof(callback));
    }

    /// <summary>Export name visible to C.</summary>
    public string Name { get; }
    /// <summary>Unmanaged address, when supplied directly.</summary>
    public UInt64 Address { get; }
    /// <summary>Managed delegate retained for the module lifetime, when used.</summary>
    public Delegate? Callback { get; }
}
