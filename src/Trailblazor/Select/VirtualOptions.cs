using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web.Virtualization;

namespace Trailblazor;

// The options of a virtualized select or list box that match its filter, of which only those in view are drawn. The
// filter runs here, since most of the options aren't in the page for the script.
internal sealed class VirtualOptions
{
    // A first guess at an option's height, in pixels, which Virtualize corrects as it measures them.
    private const float OptionSize = 36;

    // Options drawn either side of those in view, so the arrow keys mostly find the next one already there.
    private const int OptionsBeyondView = 10;

    // A heading is a row of its own, so the virtualizer counts it as it places the rows.
    private readonly List<Row> _rows;

    public VirtualOptions(IEnumerable<ItemOption> options, string query)
    {
        var folded = TextFold.Fold(query);
        Shown = [.. options.Where(option => folded == ""
            || TextFold.Fold($"{option.Text}\n{option.Keywords}").Contains(folded, StringComparison.Ordinal))];
        _rows = [.. Shown.Index().GroupBy(shown => shown.Item.Group).SelectMany(run => run.Key is null
            ? run.Select(shown => new Row(null, shown.Item, shown.Index))
            : [new Row(run.Key, null, 0), .. run.Select(shown => new Row(null, shown.Item, shown.Index))])];
    }

    public List<ItemOption> Shown { get; }

    // The place of the first option this is true of, or null.
    public int? PlaceOf(Predicate<ItemOption> match) => Shown.FindIndex(match) is >= 0 and var place ? place : null;

    // The place of the option the typed text finds, or -1. The keys pass over an option that's off and doesn't say why.
    public int Find(int from, string typed, Func<ItemOption, bool> isOff) => Typeahead.Find(Shown.Count,
        place => Shown[place].Text, place => Shown[place] is { Reason: null } option && isOff(option), from, typed);

    // Draws the rows in view. renderOption draws each option, given its place.
    public RenderFragment View(Action<RenderTreeBuilder, ItemOption, int?> renderOption) => builder =>
    {
        builder.OpenComponent<Virtualize<Row>>(0);
        builder.AddComponentParameter(1, nameof(Virtualize<Row>.Items), _rows);
        builder.AddComponentParameter(2, nameof(Virtualize<Row>.ItemSize), OptionSize);
        builder.AddComponentParameter(3, nameof(Virtualize<Row>.OverscanCount), OptionsBeyondView);
        builder.AddComponentParameter(4, nameof(Virtualize<Row>.ChildContent),
            (RenderFragment<Row>)(row => RowView(row, renderOption)));
        builder.CloseComponent();
    };

    // An option is drawn straight into the list, not as a fragment, which would hide its key from the options beside it.
    private static RenderFragment RowView(Row row, Action<RenderTreeBuilder, ItemOption, int?> renderOption) => builder =>
    {
        if (row.Option is null)
        {
            // Its group may be scrolled out of the page, so each option's group carries the name.
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "aria-hidden", "true");
            builder.AddAttribute(2, "data-part", "group-label");
            builder.AddAttribute(3, "class", "tb-select__group-label");
            builder.AddContent(4, row.Heading);
            builder.CloseElement();
        }
        else if (row.Option.Group is { } group)
        {
            builder.OpenElement(5, "div");
            builder.SetKey(row.Option.Id);
            builder.AddAttribute(6, "role", "group");
            builder.AddAttribute(7, "aria-label", group);
            builder.AddAttribute(8, "data-part", "group");
            builder.AddAttribute(9, "class", "tb-select__group");
            renderOption(builder, row.Option, row.Place);
            builder.CloseElement();
        }
        else
        {
            renderOption(builder, row.Option, row.Place);
        }
    };

    // A group's heading, or an option with its place among those shown.
    private readonly record struct Row(string? Heading, ItemOption? Option, int Place);
}
