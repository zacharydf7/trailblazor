using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor;

/// <summary>One action of a <see cref="TbActionColumn{TItem}"/>: a button in each row, or an item in the row's "More
/// actions" menu when the column is too narrow for it. Each is named with its row, such as "Edit Hike 5".</summary>
public sealed class TbRowAction<TItem> : ComponentBase, IDisposable
{
    private object? _shown;

    [CascadingParameter]
    private TbActionColumn<TItem>? Column { get; set; }

    [Inject]
    private IServiceProvider Services { get; set; } = null!;

    /// <summary>The action's text, such as "Edit". Required.</summary>
    [Parameter, EditorRequired]
    public string Label { get; set; } = "";

    /// <summary>An icon shown before the text.</summary>
    [Parameter]
    public Icon? Icon { get; set; }

    /// <summary>The action's tone, such as <see cref="Tone.Danger"/> for a delete. It colors the action's button, and
    /// its item in the row's menu unless it's <see cref="Tone.Primary"/>, the default.</summary>
    [Parameter]
    public Tone Tone { get; set; }

    internal Tone? MenuTone => Tone == Tone.Primary ? null : Tone;

    /// <summary>Runs when the action is chosen, with the row's item.</summary>
    [Parameter]
    public EventCallback<TItem> OnClick { get; set; }

    /// <summary>Turns the action off in the rows it returns true for, such as <c>hike => hike.Archived</c>. It is read
    /// when a row draws, so one that reads page state rather than the item needs the grid's <c>RowsVersion</c> or
    /// <c>RenderRows()</c> to show a change.</summary>
    [Parameter]
    public Func<TItem, bool>? Disabled { get; set; }

    /// <summary>Why the action is off in a row, such as <c>hike => $"{hike.Name} is archived."</c>, read only for the
    /// rows <see cref="Disabled"/> turns it off in; null gives no reason. The row's button shows it in a tooltip and is
    /// described by it, as with a button's <c>DisabledReason</c>, and the arrow keys then reach that button. In the
    /// row's menu it shows under the action's text.</summary>
    [Parameter]
    public Func<TItem, string?>? DisabledReason { get; set; }

    /// <summary>Shows the action only in the rows it returns true for. Like <see cref="Disabled"/>, it is read when a
    /// row draws.</summary>
    [Parameter]
    public Func<TItem, bool>? Visible { get; set; }

    /// <summary>Shows the action as working in the rows it returns true for, such as <c>hike => hike.Zipping</c>, as
    /// a button's <c>Loading</c> does: the row's button shows a spinner, is marked busy and ignores clicks but keeps
    /// focus, and the action's item in the row's menu is off. Like <see cref="Disabled"/>, it is read when a row draws.
    /// </summary>
    [Parameter]
    public Func<TItem, bool>? Loading { get; set; }

    /// <summary>The text shown in place of <see cref="Label"/> while the action is loading, such as "Zipping outputs".
    /// Without one, the action keeps its <see cref="Label"/>. The column leaves room for both.</summary>
    [Parameter]
    public string? LoadingLabel { get; set; }

    /// <summary>The name the action is counted under in telemetry, such as "edit-hike". It counts as a button's
    /// <c>TelemetryName</c> does in each row that shows it as a button, and as a menu item's does in a row's menu.
    /// </summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    internal bool ShowsFor(TItem item) => Visible?.Invoke(item) ?? true;

    internal bool IsDisabledFor(TItem item) => Disabled?.Invoke(item) ?? false;

    internal string? ReasonFor(TItem item) => IsDisabledFor(item)
        && DisabledReason?.Invoke(item) is { } reason && !string.IsNullOrWhiteSpace(reason) ? reason : null;

    internal bool IsLoadingFor(TItem item) => Loading?.Invoke(item) ?? false;

    internal string LabelFor(TItem item) => IsLoadingFor(item) ? LoadingLabel ?? Label : Label;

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

        object shown = (Label, Icon, Tone, Disabled?.Method, DisabledReason?.Method, Visible?.Method, Loading?.Method,
            LoadingLabel, TelemetryName);
        if (!shown.Equals(_shown))
        {
            _shown = shown;
            Column!.ActionChanged();
        }
    }

    /// <inheritdoc />
    public void Dispose() => Column?.Remove(this);
}
