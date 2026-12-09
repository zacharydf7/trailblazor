using AngleSharp.Dom;
using Bunit;

namespace Trailblazor.Testing;

/// <summary>A <c>TbPieChart</c>, found by its <c>Title</c> or <c>AriaLabel</c>.</summary>
public sealed class TbPieChartDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbPieChartDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The chart.</summary>
    public IElement Element => _find();

    /// <summary>The labels of the chart's items, in order, those that have no slice too.</summary>
    public IReadOnlyList<string> Slices =>
        [.. _find().QuerySelectorAll("[data-part=table] tbody th").Select(heading => heading.TextContent)];

    /// <summary>This item's value, as the chart's data table writes it, or an empty string where it has none. A
    /// label the chart doesn't have throws.</summary>
    public string Value(string slice) => Cell(slice, 0);

    /// <summary>This item's share of the total, as the chart's data table writes it, such as "60%", or an empty
    /// string where the item has no slice. A label the chart doesn't have throws.</summary>
    public string Share(string slice) => Cell(slice, 1);

    /// <summary>Activates this item's slice, as a click on it does, and waits for the app's <c>OnSliceClick</c> to
    /// run. A label the chart doesn't have throws, and so do an item with no slice and a chart with no
    /// <c>OnSliceClick</c>.</summary>
    public async Task ClickSliceAsync(string slice)
    {
        var plot = _find().QuerySelector(":scope > .tb-pie__body > [data-part=plot]")!;
        if (!plot.HasAttribute("data-activates"))
        {
            throw new InvalidOperationException("The chart has no OnSliceClick, so a click on a slice does nothing.");
        }

        if (Share(slice).Length == 0)
        {
            throw new InvalidOperationException($"\"{slice}\" has no slice.");
        }

        var events = _scripts.Chart(plot.Id);
        await _scripts.InvokeAsync(() => events.OnActivate(0, Row(slice), "pointer"));
    }

    /// <summary>The text the chart's <c>TooltipText</c> gives the tooltip for this item's slice, or null where it
    /// gives none: on a chart without one, where it returns null, and for an item with no slice. A label the chart
    /// doesn't have throws.</summary>
    public string? TooltipText(string slice) =>
        TooltipTexts.At(_find().QuerySelector(".tb-chart__marks [data-series]"), Row(slice));

    private int Row(string slice) => Slices.ToList().IndexOf(slice) is >= 0 and var row ? row
        : throw new InvalidOperationException($"The chart has no item labeled \"{slice}\".");

    // The text of one of the two cells the data table has for this item: its value, then its share.
    private string Cell(string slice, int column) =>
        _find().QuerySelectorAll("[data-part=table] tbody tr")[Row(slice)].QuerySelectorAll("td")[column].TextContent;
}
