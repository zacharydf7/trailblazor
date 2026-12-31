using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// TbSelect and TbOption meet through these, so an option's value may be the select's type, its non-nullable form, as
// an enum option is in a select bound to a nullable enum, or a number of another type.
internal interface ISelect
{
    // An option's value as the select's type, converted when it's a number the type holds exactly. Throws when the
    // value doesn't fit.
    object? Fit(object? value);

    bool IsSelected(object? value);

    // Whether an option that isn't chosen is out of reach for now, as at a multiple select's limit.
    bool Blocks(object? value) => false;

    // A single select marks its chosen option with a check, and a single listbox with a fill.
    bool ShowsCheck { get; }

    // Multiple selection draws a box before each option, checked when it's chosen.
    bool ShowsBox { get; }

    string? Format(object? value);

    Task<bool> ChooseAsync(object? value, string input);

    void Add(ISelectOption option);

    void Remove(ISelectOption option);

    // The chosen option's content shows in the combobox, so options refresh it after they update.
    void Refresh();
}

internal interface ISelectOption
{
    // The option's element id, which its chip carries so the script can name it.
    string Id { get; }

    object? Value { get; }

    bool Disabled { get; }

    RenderFragment Content { get; }

    // The option's Text when it shows content of its own, which then names it in place of that content.
    string? Name { get; }

    // The text the option shows, or its Text when it shows content of its own; null when only that content says it.
    string? PlainText { get; }

    // Other words the filter finds the option by, one to a line, or null.
    string? Keywords { get; }
}
