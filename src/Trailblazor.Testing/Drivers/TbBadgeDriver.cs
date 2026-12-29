using System.Globalization;
using AngleSharp.Dom;

namespace Trailblazor.Testing;

/// <summary>A <c>TbBadge</c>: a count or a dot, on its own or on the content it marks.</summary>
public sealed class TbBadgeDriver
{
    private readonly Func<IElement> _find;

    internal TbBadgeDriver(Func<IElement> find) => _find = find;

    /// <summary>The badge's host, around the content it marks and the badge itself.</summary>
    public IElement Element => _find();

    /// <summary>Whether the badge shows: it hides while <c>Visible</c> is off, or its count is 0 without
    /// <c>ShowZero</c>.</summary>
    public bool IsShown => Badge() is not null;

    /// <summary>The badge's <c>Tone</c>, the color of what it means, or null for a badge that doesn't show.</summary>
    public Tone? Tone => Badge() is { } badge ? Tones.Of(badge, "tb-badge") : null;

    /// <summary>The badge's <c>Count</c>, even past its <c>Max</c>, or null for a dot or a badge that doesn't show.
    /// </summary>
    public int? Count => Badge()?.GetAttribute("data-count") is { Length: > 0 } count
        ? int.Parse(count, CultureInfo.InvariantCulture) : null;

    /// <summary>The count as it shows, such as "99+" past its <c>Max</c>, or an empty string for a dot or a badge that
    /// doesn't show.</summary>
    public string Text => Notices.Collapsed(Badge()?.QuerySelector(":scope > [data-part=count]")?.TextContent ?? "");

    /// <summary>The <c>Label</c> screen readers hear in place of the count, or null without one.</summary>
    public string? Label => Badge()?.QuerySelector(":scope > .tb-visually-hidden")?.TextContent;

    private IElement? Badge() => _find().QuerySelector(":scope > [data-part=badge]");
}
