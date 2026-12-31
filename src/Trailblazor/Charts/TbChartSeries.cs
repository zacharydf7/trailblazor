using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor;

/// <summary>A series of a <see cref="TbChart{TItem}"/>: one value for each of the chart's items, drawn as a
/// <see cref="TbLineSeries{TItem}"/>, a <see cref="TbAreaSeries{TItem}"/>, a <see cref="TbScatterSeries{TItem}"/>
/// or a <see cref="TbBarSeries{TItem}"/>.
/// Series draw in the order they first render, and each takes the next of the chart's eight series colors.</summary>
public abstract class TbChartSeries<TItem> : ComponentBase, IDisposable
{
    private object? _shown;
    private Func<TItem, object?>? _value;
    private Func<TItem, Tone?>? _itemTone;
    private Func<TItem, object?>? _splitBy;
    private bool _hidden;
    private bool _hiddenGiven;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [CascadingParameter]
    private TbChart<TItem>? Chart { get; set; }

    /// <summary>What the series is called in the legend, the data table and what screen readers hear, such as
    /// "Completed". Required unless the series has a <see cref="SplitBy"/>, whose series are named by its values.
    /// </summary>
    [Parameter]
    public string Name { get; set; } = "";

    /// <summary>A field of the items, such as <c>row => row.Trail</c>, that makes this one series a series for each
    /// of its values: one line for each trail, from rows that each hold a date, a trail and a count. Each is named by
    /// its value, in the order the values first appear among the items, and takes the next of the chart's colors.
    /// The chart then has a place for each value of its <c>X</c>, and each value's series shows, at each place, the
    /// first item with that value; a series without a <c>SplitBy</c> shows the first item at each place. An item
    /// whose field is null is left out, and <see cref="Name"/> isn't used, so give two split series' values names
    /// that differ. Each value's legend entry hides and shows its series, and <see cref="Hidden"/> hides them all;
    /// showing one of them while the split series is hidden shows the split series with only that value.</summary>
    [Parameter]
    public Func<TItem, object?>? SplitBy { get; set; }

    /// <summary>An item's value in this series, such as <c>month => month.Completed</c>. Required. Any number type
    /// works; null, or a value that isn't finite, leaves a gap. A value that isn't a number throws. When what the
    /// function reads from outside the item changes, the chart draws again as its parent renders. A series inside a
    /// component of yours that renders by itself may be drawn a render behind, so have such a change render the
    /// chart's parent too.</summary>
    [Parameter, EditorRequired]
    public Func<TItem, object?>? Value { get; set; }

    /// <summary>A CSS color for the series in place of the one its position gives it, such as
    /// <c>"var(--tb-color-danger)"</c>. Check that it has 3:1 contrast against the surface in both themes.</summary>
    [Parameter]
    public string? Color { get; set; }

    /// <summary>A tone for a series whose color should say what it means, such as
    /// <see cref="Trailblazor.Tone.Danger"/> for failures: the tone's color takes the place of the one the series'
    /// position gives it. A <see cref="Color"/> wins over it, and an item's <see cref="ItemTone"/> over both. Null
    /// by default.</summary>
    [Parameter]
    public Tone? Tone { get; set; }

    /// <summary>A tone for single items, such as <c>day => day.Level > 60 ? Tone.Danger : null</c>: the item's bar,
    /// its scatter mark or its marker on a line takes the tone's color, and null keeps the series' own. Base the
    /// tone on the value itself, since the data table and screen readers have the value and not the color. A line
    /// drawn without markers shows no item's tone. A function that reads something from outside the item is drawn
    /// again as <see cref="Value"/>'s is.</summary>
    [Parameter]
    public Func<TItem, Tone?>? ItemTone { get; set; }

    /// <summary>Whether the series is left out of the drawing. The chart's axis then fits the series that show, the
    /// legend still lists the series, and the data table keeps its values. On an interactive page the series' entry
    /// in the legend is a button that hides and shows it; bind this to follow or set that from the app. What the
    /// user chooses there holds until the app gives this a new value. False by default.</summary>
    [Parameter]
    public bool Hidden { get; set; }

    /// <summary>Raised with the new value when the user hides or shows the series from the legend.</summary>
    [Parameter]
    public EventCallback<bool> HiddenChanged { get; set; }

    /// <summary>Whether the series reads against the chart's second value axis, the <see cref="TbYAxis"/> that is
    /// <see cref="TbYAxis.Opposite"/>, such as a cumulative share beside the counts it adds up. The chart throws
    /// without such an axis. The data table's heading and what screen readers hear for a point then name the axis
    /// too. A chart with <see cref="TbChart{TItem}.Stacking"/> keeps its bars and areas on the first axis, and throws
    /// for one on the second. False by default.</summary>
    [Parameter]
    public bool OnOppositeAxis { get; set; }

    internal abstract bool Bars { get; }

    // Whether what is under the series' line is filled, as an area's is.
    internal virtual bool Filled => false;

    // Whether the series is a mark for each item with no line between them, as a scatter's is.
    internal virtual bool Dots => false;

    // What the user last chose in the legend, or what the app last set if that came later.
    internal bool IsHidden => _hidden;

    internal virtual ChartCurve Line => ChartCurve.Straight;

    internal virtual bool? HasMarkers => null;

    // Whether the series writes its values on its marks. A scatter series can't: its marks can lie anywhere.
    internal virtual bool ShowsValues => false;

    // The component's name as markup writes it, without the mark of its type parameter.
    internal string Kind => GetType().Name.Split('`')[0];

    internal async Task SetHiddenAsync(bool hidden)
    {
        _hidden = hidden;
        await HiddenChanged.InvokeAsync(hidden);
    }

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (AssignedRenderMode is null && StaticCallbackCheck.HasCallback(parameters) && !RendererInfo.IsInteractive)
        {
            Services.GetService<StaticCallbackCheck>()?.Check(this, parameters);
        }

        return base.SetParametersAsync(parameters);
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Chart is null)
        {
            throw new InvalidOperationException($"{Kind} must be inside a {nameof(TbChart<>)}.");
        }

        Chart.AddSeries(this);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if ((string.IsNullOrWhiteSpace(Name) && SplitBy is null) || Value is null)
        {
            throw new InvalidOperationException(
                $"{Kind} needs a {nameof(Name)}, or a {nameof(SplitBy)}, and a {nameof(Value)}.");
        }

        if (Hidden != _hiddenGiven)
        {
            // A bound Hidden that comes back with what the user chose isn't the app's own change.
            var echo = Hidden == _hidden;
            _hiddenGiven = _hidden = Hidden;
            if (!echo)
            {
                Chart!.HiddenGiven(this);
            }
        }

        // The chart draws before its series take their parameters, so a series that changed has it draw again.
        object shown = (Name, Value.Method, Color, Tone, ItemTone?.Method, Line, HasMarkers, IsHidden, ShowsValues,
            SplitBy?.Method, OnOppositeAxis);
        if (!shown.Equals(_shown))
        {
            _shown = shown;
            Chart!.SeriesChanged();
        }
        else if (!ReferenceEquals(Value, _value) || !ReferenceEquals(ItemTone, _itemTone)
            || !ReferenceEquals(SplitBy, _splitBy))
        {
            Chart!.FunctionChanged();
        }

        _value = Value;
        _itemTone = ItemTone;
        _splitBy = SplitBy;
    }

    /// <summary>Takes the series out of its chart.</summary>
    public void Dispose()
    {
        Chart?.RemoveSeries(this);
        GC.SuppressFinalize(this);
    }
}
