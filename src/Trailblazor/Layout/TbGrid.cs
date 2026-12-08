using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

/// <summary>A 12-column grid that lays out <see cref="TbGridItem"/>s in rows, starting a new row when the next item
/// doesn't fit, or with <see cref="MinColumnWidth"/>, one of equal columns that holds anything.</summary>
public sealed class TbGrid : TbComponentBase
{
    /// <summary>The space between rows and columns, as a step of the spacing scale (0, 1, 2, 3, 4, 5, 6, 8, 10, 12
    /// or 16). Defaults to 4.</summary>
    [Parameter]
    public int Gap { get; set; } = 4;

    /// <summary>Lays out equal columns at least this wide, a CSS length such as <c>16rem</c>, as many as fit, in place
    /// of the 12 columns. The columns follow the grid's own width, so they suit a narrow panel as well as a wide page.
    /// Items don't have to be <see cref="TbGridItem"/>s; the spans and offsets of any that are do nothing.</summary>
    [Parameter]
    public string? MinColumnWidth { get; set; }

    /// <summary>Where items sit across each row, such as <see cref="Trailblazor.Align.Start"/> to keep a short card
    /// at its own height rather than its row's. Defaults to <see cref="Trailblazor.Align.Stretch"/>, which makes the
    /// items of a row as tall as each other.</summary>
    [Parameter]
    public Align Align { get; set; } = Align.Stretch;

    /// <summary>The element to render, such as <see cref="LayoutElement.Ul"/> for a list of cards whose items are
    /// rendered as <see cref="LayoutElement.Li"/>. Defaults to <see cref="LayoutElement.Div"/>.</summary>
    [Parameter]
    public LayoutElement As { get; set; }

    /// <summary>The grid's items: <see cref="TbGridItem"/>s, or any content with <see cref="MinColumnWidth"/>.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, LayoutElements.Tag(As));
        builder.AddAttribute(1, "role", LayoutElements.Role(As));
        builder.AddMultipleAttributes(2, AdditionalAttributes);
        builder.AddAttribute(3, "class", ClassNames.Join("tb-grid", MinColumnWidth is null ? null : "tb-grid--fit",
            ClassNames.Modifier("tb-grid", "align", Align), Class));
        builder.AddAttribute(4, "style", Styles.Join($"--_tb-grid-gap: {Spacing.Token(Gap, nameof(Gap))}",
            MinColumnWidth is null ? null : $"--_tb-grid-min-column: {MinColumnWidth}", Style));
        builder.AddContent(5, ChildContent);
        builder.CloseElement();
    }
}
