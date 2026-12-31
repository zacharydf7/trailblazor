using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

// The chosen options, or the placeholder, inside the combobox. A separate component, so options can refresh it after
// they update without re-rendering the select and every option again. C#, so it can stay internal.
internal sealed class SelectDisplay : ComponentBase
{
    [Parameter, EditorRequired]
    public Func<IReadOnlyList<ISelectOption>> Selected { get; set; } = default!;

    [Parameter]
    public string? Placeholder { get; set; }

    // Chosen options show as chips, each with a pointer-only remove button the select's script handles; the keyboard
    // removes them with Backspace.
    [Parameter]
    public bool Chips { get; set; }

    // The text for a chosen value that no option has.
    [Parameter]
    public Func<string?>? Unmatched { get; set; }

    // A disabled select's chips, and a disabled option's chip, can't be removed.
    [Parameter]
    public bool Disabled { get; set; }

    // How many chosen options show before the rest are counted with MoreFormat, or null to show them all.
    [Parameter]
    public int? MaxShown { get; set; }

    // The text that counts the chosen options left out, with {0} for how many.
    [Parameter]
    public string? MoreFormat { get; set; }

    // The shorter text a chosen option shows in place of its content, or null for its content.
    [Parameter]
    public Func<ISelectOption, string?>? ChosenText { get; set; }

    internal void Refresh() => StateHasChanged();

    // Content an option names by its Text is hidden from screen readers, which read the Text instead.
    private void AddContent(RenderTreeBuilder builder, ISelectOption option)
    {
        if (ChosenText?.Invoke(option) is { } chosen)
        {
            builder.AddContent(7, chosen);
            return;
        }

        if (option.Name is not { } name)
        {
            builder.AddContent(0, option.Content);
            return;
        }

        builder.OpenElement(1, "span");
        builder.AddAttribute(2, "aria-hidden", "true");
        builder.AddContent(3, option.Content);
        builder.CloseElement();
        builder.OpenElement(4, "span");
        builder.AddAttribute(5, "class", "tb-visually-hidden");
        builder.AddContent(6, name);
        builder.CloseElement();
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var all = Selected();
        var selected = MaxShown is int most && all.Count > most ? all.Take(most).ToList() : all;
        var more = all.Count > selected.Count
            ? string.Format(CultureInfo.CurrentCulture, MoreFormat ?? "{0}", all.Count - selected.Count) : null;
        if (Chips && selected.Count > 0)
        {
            BuildChips(builder, selected, more);
            return;
        }

        var unmatched = selected.Count == 0 ? Unmatched?.Invoke() : null;
        var empty = selected.Count == 0 && unmatched is null;
        builder.OpenElement(0, "span");
        builder.AddAttribute(1, "data-part", empty ? "placeholder" : "value");
        builder.AddAttribute(2, "class", empty ? "tb-select__placeholder" : "tb-select__value");
        builder.AddContent(3, empty ? Placeholder : unmatched);

        for (var index = 0; index < selected.Count; index++)
        {
            if (index > 0)
            {
                builder.AddContent(4, ", ");
            }

            var option = selected[index];
            builder.AddContent(5, content => AddContent(content, option));
        }

        if (more is not null)
        {
            builder.AddContent(6, ", ");
            builder.AddContent(7, more);
        }

        builder.CloseElement();
    }

    private void BuildChips(RenderTreeBuilder builder, IReadOnlyList<ISelectOption> selected, string? more)
    {
        builder.OpenElement(0, "span");
        builder.AddAttribute(1, "data-part", "chips");
        builder.AddAttribute(2, "class", "tb-select__chips");
        foreach (var option in selected)
        {
            builder.OpenElement(3, "span");
            // By id, since options made from Items are made again on each render.
            builder.SetKey(option.Id);
            builder.AddAttribute(4, "data-part", "chip");
            builder.AddAttribute(5, "data-option", option.Id);
            builder.AddAttribute(6, "class", "tb-chip tb-chip--small tb-chip--soft tb-chip--neutral tb-select__chip");
            builder.OpenElement(7, "span");
            builder.AddAttribute(8, "class", "tb-chip__action");
            builder.OpenElement(9, "span");
            builder.AddAttribute(10, "class", "tb-chip__label");
            builder.AddAttribute(11, "dir", "auto");
            builder.AddContent(12, content => AddContent(content, option));
            builder.CloseElement();
            builder.CloseElement();
            if (!Disabled && !option.Disabled)
            {
                builder.OpenElement(13, "span");
                builder.AddAttribute(14, "data-part", "chip-remove");
                builder.AddAttribute(15, "aria-hidden", "true");
                builder.AddAttribute(16, "class", "tb-chip__remove");
                builder.OpenComponent<TbIcon>(17);
                builder.AddComponentParameter(18, nameof(TbIcon.Icon), BuiltInIcons.Close);
                builder.AddComponentParameter(19, nameof(TbIcon.Size), Size.Small);
                builder.CloseComponent();
                builder.CloseElement();
            }

            builder.CloseElement();
        }

        if (more is not null)
        {
            builder.OpenElement(20, "span");
            builder.AddAttribute(21, "data-part", "more");
            builder.AddAttribute(22, "class", "tb-select__more");
            builder.AddContent(23, more);
            builder.CloseElement();
        }

        builder.CloseElement();
    }
}
