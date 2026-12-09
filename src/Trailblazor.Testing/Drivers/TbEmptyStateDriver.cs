using AngleSharp.Dom;

namespace Trailblazor.Testing;

/// <summary>A <c>TbEmptyState</c>: what's missing, or a result page, with what to do next.</summary>
public sealed class TbEmptyStateDriver
{
    private readonly Func<IElement> _find;

    internal TbEmptyStateDriver(Func<IElement> find) => _find = find;

    /// <summary>The empty state.</summary>
    public IElement Element => _find();

    /// <summary>The title it shows: its <c>Title</c>, or its <c>Status</c>'s.</summary>
    public string Title => Notices.Collapsed(_find().QuerySelector(":scope > [data-part=title]")!.TextContent);

    /// <summary>The text under the title, its <c>Description</c> or <c>ChildContent</c>, or an empty string without
    /// either.</summary>
    public string Description =>
        Notices.Collapsed(_find().QuerySelector(":scope > [data-part=description]")?.TextContent ?? "");
}
