using System;
using System.Collections.Generic;
using System.Linq;

namespace RedBird.Extensions.InlineC;

/// <summary>Thrown when TinyCC cannot compile or relocate a translation unit.</summary>
public sealed class NativeCCompilationException : InvalidOperationException
{
    internal NativeCCompilationException(string operation, IReadOnlyList<string> diagnostics)
        : base(diagnostics.Count == 0 ? operation : $"{operation}{Environment.NewLine}{string.Join(Environment.NewLine, diagnostics)}")
        => Diagnostics = diagnostics.ToArray();

    /// <summary>Diagnostics emitted by TinyCC before the failure.</summary>
    public IReadOnlyList<string> Diagnostics { get; }
}
