namespace Trailblazor;

/// <summary>The words a <see cref="TbVirtualList{TItem}"/> shows, in place of the app's text for the
/// <see cref="TbStrings"/> keys.</summary>
public sealed record VirtualListLabels
{
    /// <summary>Shown and announced when items couldn't load, for <see cref="TbStrings.VirtualListLoadFailed"/>.
    /// </summary>
    public string? LoadFailed { get; init; }

    /// <summary>The button that loads the items again after a failure, for <see cref="TbStrings.VirtualListRetry"/>.
    /// </summary>
    public string? Retry { get; init; }
}
