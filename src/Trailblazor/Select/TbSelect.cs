using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>A field for choosing one of its <see cref="TbOption{TValue}"/>s. Bind it with <c>@bind-Value</c>.</summary>
public class TbSelect<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TValue> : TbSelectBase<TValue>
{
    /// <summary>Decides whether two values are the same, such as entities matched by id, so a value loaded again
    /// still matches its option. Defaults to the values' own equality.</summary>
    [Parameter]
    public IEqualityComparer<TValue>? Comparer { get; set; }

    private protected override bool SameValue(TValue? value, TValue? other) => OptionValues.Same(Comparer, value, other);

    /// <summary>The text shown for a value that none of the options has, such as one that has left the list.
    /// Defaults to the value's text.</summary>
    [Parameter]
    public Func<TValue, string>? UnmatchedText { get; set; }

    /// <summary>The values to offer, such as a long list or one loaded from a database, in place of
    /// <see cref="TbOption{TValue}"/> children. They render without a component each. Past 100, only those in view
    /// are in the page, though the keys, type-ahead and the filter still reach them all.</summary>
    [Parameter]
    public IEnumerable<TValue>? Items { get; set; }

    /// <summary>An item's text, which the list shows, type-ahead matches, screen readers read and a
    /// <see cref="TbSmartPaste"/> names the item by. Defaults to the value's text.</summary>
    [Parameter]
    public Func<TValue, string>? ItemText { get; set; }

    /// <summary>Other words that find an item in a <c>Filterable</c> list, such as a code or an old name. They match as
    /// the item's text does, but aren't shown, and type-ahead and screen readers leave them out. An item found by one
    /// keeps its place in the list.</summary>
    [Parameter]
    public Func<TValue, IEnumerable<string>>? ItemKeywords { get; set; }

    /// <summary>Shows an item in the list and, once chosen, in the select, in place of its text. The text still names
    /// the item for screen readers and type-ahead. Give the text any words the template adds, such as a count, so screen
    /// reader and voice control users get them too.</summary>
    [Parameter]
    public RenderFragment<TValue>? ItemTemplate { get; set; }

    /// <summary>Whether an item can't be chosen.</summary>
    [Parameter]
    public Func<TValue, bool>? ItemDisabled { get; set; }

    /// <summary>Why an item can't be chosen, shown under it and read as its description, so the item is still found by
    /// its text alone. The arrow keys then stop on the item, though they skip a disabled one with no reason. It's asked
    /// for only while <see cref="ItemDisabled"/> says the item is off.</summary>
    [Parameter]
    public Func<TValue, string?>? ItemDisabledReason { get; set; }

    /// <summary>The name of the group an item is listed under, or null for none. Each group's items are shown together
    /// under its name as a heading, in the order the groups first appear, and screen readers hear the group's name.
    /// Items with no group are listed together, without a heading, where the first of them appears.</summary>
    [Parameter]
    public Func<TValue, string?>? ItemGroup { get; set; }

    /// <summary>Extra attributes for an item's option, such as an <c>id</c> or a hook a test finds it by. A
    /// <c>class</c> or <c>aria-describedby</c> joins the option's own, and an <c>id</c> replaces it. Any other attribute
    /// the list sets itself wins, such as its role.</summary>
    [Parameter]
    public Func<TValue, IReadOnlyDictionary<string, object>?>? ItemAttributes { get; set; }

    /// <summary>The shorter text a chosen value shows in the select, in place of its option's content, such as
    /// "Standard" for "Standard (.docx)". Screen readers read it there too; the list still shows the full content.
    /// </summary>
    [Parameter]
    public Func<TValue, string>? ChosenText { get; set; }

    private protected override string? ChosenTextOf(object? value) =>
        ChosenText is { } text && value is TValue chosen ? text(chosen) : null;

    private protected override void UseItems() => UseItems(new ItemSource<TValue>(Items, ItemText, ItemTemplate,
        ItemDisabled, ItemDisabledReason, ItemGroup, ItemAttributes, ItemKeywords));

    private protected override bool Multiple => false;

    private protected override Type ItemType => Nullable.GetUnderlyingType(typeof(TValue)) ?? typeof(TValue);

    private protected override bool HasChoice => !OptionValues.Same(Comparer, Value, default(TValue));

    private protected override TValue? Cleared => default;

    // Empty text, such as a string field's "", shows the placeholder, as no choice does.
    private protected override string? UnmatchedValueText => HasChoice && SelectedOptions.Count == 0
        && (UnmatchedText?.Invoke(Value!) ?? FormatValue(Value)) is { Length: > 0 } text ? text : null;

    private protected override bool IsChosen(object? item) => OptionValues.Same(Comparer, item, Value);

    private protected override TValue? Choose(object? item) => (TValue?)item;

    private protected override string? FormatItem(object? item) => FormatValue((TValue?)item);
}
