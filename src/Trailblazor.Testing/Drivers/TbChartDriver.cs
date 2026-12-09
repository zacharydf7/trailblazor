using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbChart</c>, found by its <c>Title</c> or <c>AriaLabel</c>.</summary>
public sealed class TbChartDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbChartDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The chart.</summary>
    public IElement Element => _find();

    /// <summary>The names of the chart's series, in the order its legend and data table list them. On a chart with
    /// two value axes, the names leave out the axis titles that the data table's headings add.</summary>
    public IReadOnlyList<string> Series =>
        [.. _find().QuerySelectorAll("[data-part=table] thead tr > :not(:first-child)")
            .Select(heading => heading.GetAttribute("data-series") ?? heading.TextContent)];

    /// <summary>What the chart's items are called along it, in order.</summary>
    public IReadOnlyList<string> Places => [.. _find().QuerySelectorAll("[data-part=table] tbody th").Select(Text)];

    /// <summary>What the chart writes for each of its reference lines and bands, such as "Target: 60", in the order
    /// the chart lists them under its data table. A chart without any gives an empty list.</summary>
    public IReadOnlyList<string> References =>
        [.. _find().QuerySelectorAll("[data-part=references] li").Select(Text)];

    /// <summary>The value of this series at this place, as the chart's data table writes it, or an empty string
    /// where the series has no value. A series or a place the chart doesn't have throws.</summary>
    public string Value(string series, string place) => Cell(series, place).TextContent;

    /// <summary>The tone of this series' mark at this place: the one the series' <c>ItemTone</c> gives the item, or
    /// else the series' own <c>Tone</c>, and null with neither or where the series has no value. A series or a
    /// place the chart doesn't have throws.</summary>
    public Trailblazor.Tone? Tone(string series, string place) =>
        Cell(series, place).GetAttribute("data-tone") is { } tone ? Enum.Parse<Trailblazor.Tone>(tone, true) : null;

    // The data table's cell for this series at this place.
    private IElement Cell(string series, string place)
    {
        var (column, row) = Find(series, place);
        return _find().QuerySelectorAll("[data-part=table] tbody tr")[row].QuerySelectorAll("td")[column];
    }

    /// <summary>The text the chart's <c>TooltipText</c> gives the tooltip for this series' point at this place, or
    /// null where it gives none: on a chart without one, where it returns null, for a hidden series and where the
    /// series has no value. A series or a place the chart doesn't have throws.</summary>
    public string? TooltipText(string series, string place)
    {
        var (_, row) = Find(series, place);
        return TooltipTexts.At(_find().QuerySelectorAll(".tb-chart__marks [data-series]")
            .FirstOrDefault(marks => marks.GetAttribute("data-series") == series), row);
    }

    /// <summary>Whether this series is hidden: left out of the drawing, with its values still in the data table. A
    /// series the chart doesn't have throws.</summary>
    public bool IsSeriesHidden(string series) => !Series.Contains(series)
        ? throw new InvalidOperationException($"The chart has no series named \"{series}\".")
        : !_find().QuerySelectorAll(".tb-chart__marks [data-series]")
            .Any(marks => marks.GetAttribute("data-series") == series);

    /// <summary>Hides this series, if it shows, as pressing its button in the legend does, and waits for the app's
    /// <c>HiddenChanged</c> to run. A series the chart doesn't have throws, and so does a legend with no buttons: a
    /// chart with one series, with <c>CanHideSeries</c> off, or on a static page.</summary>
    public Task HideSeriesAsync(string series) => SetHiddenAsync(series, true);

    /// <summary>Shows this series, if it is hidden, as pressing its button in the legend does, and waits for the
    /// app's <c>HiddenChanged</c> to run. It throws as <see cref="HideSeriesAsync"/> does.</summary>
    public Task ShowSeriesAsync(string series) => SetHiddenAsync(series, false);

    private async Task SetHiddenAsync(string series, bool hidden)
    {
        if (IsSeriesHidden(series) == hidden)
        {
            return;
        }

        // The legend lists the series in the data table's order.
        var button = _find().QuerySelectorAll("[data-part=legend] > li")
            .ElementAtOrDefault(Series.ToList().IndexOf(series))?.QuerySelector("button")
            ?? throw new InvalidOperationException($"The chart's legend has no button for \"{series}\".");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Activates this series' point at this place, as a click on it does, and waits for the app's
    /// <c>OnPointClick</c> to run. A series or a place the chart doesn't have throws, and so do a hidden series, a
    /// place where the series has no value and a chart with no <c>OnPointClick</c>.</summary>
    public async Task ClickPointAsync(string series, string place)
    {
        var plot = _find().QuerySelector(":scope > .tb-chart__body > [data-part=plot]")!;
        if (!plot.HasAttribute("data-activates"))
        {
            throw new InvalidOperationException("The chart has no OnPointClick, so a click on a point does nothing.");
        }

        var (column, row) = Find(series, place);
        if (IsSeriesHidden(series))
        {
            throw new InvalidOperationException($"\"{series}\" is hidden.");
        }

        if (Value(series, place).Length == 0)
        {
            throw new InvalidOperationException($"\"{series}\" has no value at \"{place}\".");
        }

        var events = _scripts.Chart(plot.Id);
        await _scripts.InvokeAsync(() => events.OnActivate(column, row, "pointer"));
    }

    /// <summary>What a zoomable chart says it shows, such as "Showing Jun 3 to Jun 7", or null for a chart without
    /// zoom buttons: one whose <c>TbXAxis</c> isn't <c>Zoomable</c>, or on a static page.</summary>
    public string? View => _find().QuerySelector("[data-part=zoom] [data-part=view]")?.TextContent;

    /// <summary>Whether a zoomable chart shows only part of its scale.</summary>
    public bool IsZoomed => _find().QuerySelector(":scope > .tb-chart__body > [data-part=plot]")!
        .HasAttribute("data-zoomed");

    /// <summary>Zooms in around the middle of what is shown, as pressing Zoom in does, and waits for the app's
    /// <c>ViewChanged</c> to run. A chart without zoom buttons throws, and so does one zoomed in as far as it
    /// goes.</summary>
    public Task ZoomInAsync() => PressZoomAsync("zoom-in", "zoom in any further");

    /// <summary>Zooms out around the middle of what is shown, as pressing Zoom out does, and waits for the app's
    /// <c>ViewChanged</c> to run. A chart without zoom buttons throws, and so does one that shows all of its
    /// scale.</summary>
    public Task ZoomOutAsync() => PressZoomAsync("zoom-out", "zoom out any further");

    /// <summary>Moves back along the scale by a quarter of what is shown, as pressing Move back does, and waits for
    /// the app's <c>ViewChanged</c> to run. A chart without zoom buttons throws, and so does one that shows the
    /// start of its scale.</summary>
    public Task MoveBackAsync() => PressZoomAsync("move-back", "move back any further");

    /// <summary>Moves forward along the scale by a quarter of what is shown, as pressing Move forward does, and
    /// waits for the app's <c>ViewChanged</c> to run. A chart without zoom buttons throws, and so does one that shows
    /// the end of its scale.</summary>
    public Task MoveForwardAsync() => PressZoomAsync("move-forward", "move forward any further");

    /// <summary>Shows all of the scale, as pressing Show all does, and waits for the app's <c>ViewChanged</c> to
    /// run. A chart without zoom buttons throws, and so does one that already shows all of its scale.</summary>
    public Task ShowAllAsync() => PressZoomAsync("show-all", "show any more of its scale");

    private async Task PressZoomAsync(string part, string cannot)
    {
        var button = _find().QuerySelector($"[data-part=zoom] [data-part={part}]") ?? throw new
            InvalidOperationException("The chart has no zoom buttons: its TbXAxis isn't Zoomable, or the page is static.");
        if (button.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException($"The chart can't {cannot}.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private (int Column, int Row) Find(string series, string place)
    {
        var (column, row) = (Series.ToList().IndexOf(series), Places.ToList().IndexOf(place));
        return column < 0 ? throw new InvalidOperationException($"The chart has no series named \"{series}\".")
            : row < 0 ? throw new InvalidOperationException($"The chart has no place named \"{place}\".")
            : (column, row);
    }

    private static string Text(IElement element) => element.TextContent;
}
