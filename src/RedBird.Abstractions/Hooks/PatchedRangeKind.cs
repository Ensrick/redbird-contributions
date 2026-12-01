namespace RedBird.Abstractions.Hooks;

/// <summary>How a hook affects the bytes of a <see cref="PatchedRange"/>.</summary>
public enum PatchedRangeKind
{
    /// <summary>
    /// The hook writes into these bytes: a detour or inline jump, an in-place assembly patch, a clone hook's entry redirect or a retargeted jump.
    /// Anyone else writing here collides with the hook.
    /// </summary>
    Overwritten,

    /// <summary>
    /// The hook leaves these bytes untouched, but the code no longer runs while the hook is installed, because the hook redirects execution to a copy.
    /// A patch written here is silently dead rather than colliding. Example: the body of a function behind an <c>X64FunctionCloneHook</c>.
    /// </summary>
    Shadowed,
}
