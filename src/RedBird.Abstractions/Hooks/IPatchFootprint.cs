using System;
using System.Collections.Generic;

namespace RedBird.Abstractions.Hooks;

/// <summary>
/// Optional companion to <see cref="IHook"/>: reports which bytes of the target's code a hook writes to or shadows, so other code can check whether its own patch site overlaps.
/// <para>
/// The footprint covers only the target module's code. Memory the hook allocates for itself (stubs, trampolines, clones, pointer slots) is not part of it.
/// </para>
/// <para>
/// Ranges are known from <see cref="HookState.Prepared"/> on and describe where the hook writes while installed, independent of whether it is installed right now;
/// combine with <see cref="IHook.IsInstalled"/> for the live picture. Before preparation, or when preparation failed, the list is empty.
/// </para>
/// </summary>
public interface IPatchFootprint
{
    /// <summary>Ranges this hook writes to or shadows, in ascending address order.</summary>
    IReadOnlyList<PatchedRange> PatchedRanges { get; }
}

/// <summary>Helpers for querying <see cref="IPatchFootprint"/> through an <see cref="IHook"/>.</summary>
public static class PatchFootprintExtensions
{
    /// <summary>
    /// Returns the hook's patched ranges, or an empty list when its implementation does not report a footprint (for example a third-party backend).
    /// </summary>
    public static IReadOnlyList<PatchedRange> GetPatchedRanges(this IHook hook)
    {
        if (hook is null)
            throw new ArgumentNullException(nameof(hook));

        return hook is IPatchFootprint footprint ? footprint.PatchedRanges : [];
    }

    /// <summary>True when the hook's implementation reports a footprint at all, so an empty <see cref="GetPatchedRanges"/> can be told apart from "unknown".</summary>
    public static bool HasPatchFootprint(this IHook hook) => hook is IPatchFootprint;
}
