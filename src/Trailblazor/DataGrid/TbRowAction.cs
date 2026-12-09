using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>One action of a <see cref="TbActionColumn{TItem}"/>: a button in each row, or an item in the row's "More
/// actions" menu when the column is too narrow for it. Each is named with its row, such as "Edit Hike 5".</summary>
public sealed class TbRowAction<TItem> : ComponentBase, IDisposable
{
    private object? _shown;

    [CascadingParameter]
    private TbActionColumn<TItem>? Column { get; set; }

    /// <summary>The action's text, such as "Edit". Required.</summary>
    [Parameter, EditorRequired]
    public string Label { get; set; } = "";

    /// <summary>An icon shown before the text.</summary>
    [Parameter]
    public Icon? Icon { get; set; }

    /// <summary>The button's tone, such as <see cref="Tone.Danger"/> for a delete.</summary>
    [Parameter]
    public Tone Tone { get; set; }

    /// <summary>Runs when the action is chosen, with the row's item.</summary>
    [Parameter]
    public EventCallback<TItem> OnClick { get; set; }

    /// <summary>Turns the action off in the rows it returns true for, such as <c>hike => hike.Archived</c>. It is read
    /// when a row draws, so one that reads page state rather than the item needs the grid's <c>RowsVersion</c> or
    /// <c>RenderRows()</c> to show a change.</summary>
    [Parameter]
    public Func<TItem, bool>? Disabled { get; set; }

    /// <summary>Shows the action only in the rows it returns true for. Like <see cref="Disabled"/>, it is read when a
    /// row draws.</summary>
    [Parameter]
    public Func<TItem, bool>? Visible { get; set; }

    /// <summary>The name the action is counted under in telemetry, such as "edit-hike". It counts as a button's
    /// <c>TelemetryName</c> does in each row that shows it as a button, and as a menu item's does in a row's menu.
    /// </summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    internal bool ShowsFor(TItem item) => Visible?.Invoke(item) ?? true;

    internal bool IsDisabledFor(TItem item) => Disabled?.Invoke(item) ?? false;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Column is null)
        {
            throw new InvalidOperationException($"A {nameof(TbRowAction<>)} goes inside a {nameof(TbActionColumn<>)}.");
        }

        Column.Add(this);
    }

    /// <inheritdoc />
    // Markup makes new lambdas on every render, so the column draws its rows again only when their methods change.
    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Label))
        {
            throw new InvalidOperationException($"{nameof(TbRowAction<>)} needs a {nameof(Label)}.");
        }

        object shown = (Label, Icon, Tone, Disabled?.Method, Visible?.Method, TelemetryName);
        if (!shown.Equals(_shown))
        {
            _shown = shown;
            Column!.ActionChanged();
        }
    }

    /// <inheritdoc />
    public void Dispose() => Column?.Remove(this);
}
