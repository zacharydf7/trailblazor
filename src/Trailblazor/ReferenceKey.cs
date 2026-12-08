using System.Runtime.CompilerServices;

namespace Trailblazor;

/// <summary>A key that tells objects apart by reference, whatever their <c>Equals</c> says. Use it for a list of objects
/// that have no id and are edited in place: <c>KeySelector="ReferenceKey.Of"</c>. Two objects with the same values have
/// different keys, and an object keeps its key as its values change. A copy, such as an object that is loaded again or a
/// record changed with <c>with</c>, has a key of its own.</summary>
public sealed class ReferenceKey : IEquatable<ReferenceKey>
{
    private readonly object _item;

    private ReferenceKey(object item) => _item = item;

    /// <summary>The key of an object.</summary>
    public static ReferenceKey Of(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new(item);
    }

    /// <inheritdoc />
    public bool Equals(ReferenceKey? other) => other is not null && ReferenceEquals(_item, other._item);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as ReferenceKey);

    /// <inheritdoc />
    public override int GetHashCode() => RuntimeHelpers.GetHashCode(_item);
}
