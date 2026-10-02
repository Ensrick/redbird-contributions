using RedBird.Abstractions.Hooks;

namespace RedBird.Extensions.InlineC;

/// <summary>Controls an InlineC hook's call stub and compilation.</summary>
public sealed record InlineCOptions
{
    /// <summary>Default options.</summary>
    public static InlineCOptions Default { get; } = new();
    /// <summary>Compiler inputs for the C module.</summary>
    public NativeCCompilerOptions Compiler { get; init; } = new();
    /// <summary>Where displaced instructions execute relative to the C callback.</summary>
    public OverwrittenInstructionPlacement Placement { get; init; } = OverwrittenInstructionPlacement.AfterCallback;
    /// <summary>Preserve EAX/RAX instead of exposing the callback's integer return value.</summary>
    public bool PreserveReturnRegister { get; init; } = true;
    /// <summary>Preserve arithmetic flags around the callback.</summary>
    public bool PreserveFlags { get; init; } = true;
    /// <summary>Preserve volatile vector registers for the active ABI.</summary>
    public bool PreserveVectorRegisters { get; init; } = true;
    /// <summary>Minimum number of target bytes to displace for an x64 hook.</summary>
    public int HookSize { get; init; } = 14;
    /// <summary>Minimum number of target bytes to displace for an x86 hook.</summary>
    public int X86HookSize { get; init; } = 5;
}
