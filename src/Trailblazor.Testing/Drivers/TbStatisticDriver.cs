using AngleSharp.Dom;
using Bunit;

namespace Trailblazor.Testing;

/// <summary>A <c>TbStatistic</c>: a label, its value and the change against an earlier period.</summary>
public sealed class TbStatisticDriver
{
    private readonly Func<IElement> _find;

    internal TbStatisticDriver(Func<IElement> find) => _find = find;

    /// <summary>The statistic.</summary>
    public IElement Element => _find();

    /// <summary>The value as it shows, with what sits before and after it a space apart, such as "42.2 km", or an
    /// empty string while there is no value, which shows a dash, or while it loads.</summary>
    // The dash, a skeleton and the words screen readers hear in place of a value aren't shown text.
    public string Value => string.Join(' ', _find().QuerySelector(":scope > [data-part=value]")!.Children
        .Where(part => part.GetAttribute("aria-hidden") != "true" && !part.ClassList.Contains("tb-visually-hidden"))
        .Select(part => Notices.Collapsed(part.TextContent)).Where(text => text.Length > 0));

    /// <summary>The change as screen readers hear it, with its direction in words, such as "up 12% from last month",
    /// or an empty string without a change or while it loads.</summary>
    public string Delta => Notices.Collapsed(
        _find().QuerySelector(":scope > [data-part=delta] > .tb-visually-hidden")?.TextContent ?? "");

    /// <summary>Whether it is loading, which shows skeletons in place of the value and the change.</summary>
    public bool IsBusy => _find().GetAttribute("aria-busy") == "true";
}
