namespace Trailblazor;

// Thrown when two rows of a grid have the same key, which is in Key.
internal sealed class RepeatedKeyException(object key, string message) : InvalidOperationException(message)
{
    public object Key { get; } = key;
}
