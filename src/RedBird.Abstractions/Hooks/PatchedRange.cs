using System;

namespace RedBird.Abstractions.Hooks;

/// <summary>A contiguous range of target-module code that a hook writes to or shadows.</summary>
public readonly struct PatchedRange : IEquatable<PatchedRange>
{
    /// <summary>Creates a range.</summary>
    /// <param name="address">Absolute virtual address of the first byte.</param>
    /// <param name="length">Length in bytes.</param>
    /// <param name="kind">How the hook affects the range.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative.</exception>
    public PatchedRange(UInt64 address, int length, PatchedRangeKind kind)
    {
        if (length < 0)
            throw new ArgumentOutOfRangeException(nameof(length), "Length cannot be negative.");

        Address = address;
        Length = length;
        Kind = kind;
    }

    /// <summary>Absolute virtual address of the first byte.</summary>
    public UInt64 Address { get; }

    /// <summary>Length in bytes.</summary>
    public int Length { get; }

    /// <summary>Absolute virtual address one past the last byte.</summary>
    public UInt64 End => Address + (UInt64)Length;

    /// <summary>How the hook affects the range.</summary>
    public PatchedRangeKind Kind { get; }

    /// <summary>True when this range shares at least one byte with <c>[address, address + length)</c>.</summary>
    public bool Overlaps(UInt64 address, int length)
        => length > 0 && Length > 0 && address < End && Address < address + (UInt64)length;

    /// <summary>True when this range shares at least one byte with <paramref name="other"/>.</summary>
    public bool Overlaps(PatchedRange other) => Overlaps(other.Address, other.Length);

    /// <inheritdoc/>
    public bool Equals(PatchedRange other) => Address == other.Address && Length == other.Length && Kind == other.Kind;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PatchedRange other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        unchecked
        {
            int hash = Address.GetHashCode();
            hash = (hash * 397) ^ Length;
            hash = (hash * 397) ^ (int)Kind;
            return hash;
        }
    }

    /// <summary>Equality operator.</summary>
    public static bool operator ==(PatchedRange left, PatchedRange right) => left.Equals(right);

    /// <summary>Inequality operator.</summary>
    public static bool operator !=(PatchedRange left, PatchedRange right) => !left.Equals(right);

    /// <inheritdoc/>
    public override string ToString() => $"{Kind} 0x{Address:X16}..0x{End:X16} ({Length} bytes)";
}
