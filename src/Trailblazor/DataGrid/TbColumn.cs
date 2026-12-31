using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>A column of a <see cref="TbDataGrid{TItem}"/> that shows a <see cref="Field"/> of type
/// <typeparamref name="TValue"/>, which it can sort, filter, group, total and edit. A
/// <see cref="TbColumnBase{TItem}.CellTemplate"/> can draw its cells in place of the field's text. Razor takes
/// <typeparamref name="TValue"/> from the field, so <see cref="Validate"/> and <see cref="EditTemplate"/> get the value
/// in its own type. A column without a field is a <see cref="TbTemplateColumn{TItem}"/>.</summary>
public sealed class TbColumn<TItem, TValue> : TbColumnBase<TItem>
{
    /// <summary>The value the column shows, such as <c>job => job.Name</c>. It also names the column, sorts it and
    /// gives its title, unless <see cref="TbColumnBase{TItem}.Id"/>, <see cref="TbColumnBase{TItem}.SortBy"/> or
    /// <see cref="TbColumnBase{TItem}.Title"/> say otherwise. Values it reads from outside, such as a loop's variable,
    /// are compared to tell when it changed, so they should compare equal when they mean the same, as strings and
    /// records do.</summary>
    [Parameter, EditorRequired]
    public Expression<Func<TItem, TValue>>? Field { get; set; }

    /// <summary>Lets the user edit the column's cells: double-click a cell, press Enter or F2 on it, or start typing.
    /// Enter then saves and Escape cancels; Tab moves through the field's controls, then saves and opens the next
    /// editable cell, and leaving the cell, or choosing an enum's value, saves too. A text, number, enum, bool,
    /// <c>DateOnly</c>, <c>TimeOnly</c>, <c>DateTime</c> or <c>DateTimeOffset</c> <see cref="Field"/> gets a field to
    /// edit it with (a date, time or date-time picker for the last four); any other type needs an
    /// <see cref="EditTemplate"/>. Each value is checked by the field's data annotations, such as <c>[Range]</c>, and
    /// by <see cref="Validate"/>, and a failed check keeps the edit open with its error. On .NET 11, a save also waits
    /// for the field's annotations built on <c>AsyncValidationAttribute</c>. A saved value goes to the
    /// grid's <see cref="TbDataGrid{TItem}.OnCellEdit"/>, or, without one, is set on the item when the field is a
    /// property or field the grid can set. An editable column makes the grid an ARIA grid with cell navigation, as
    /// <see cref="TbDataGrid{TItem}.CellNavigation"/> does. The second click of the double-click that opens an edit,
    /// and any click in an edit, don't raise <see cref="TbDataGrid{TItem}.OnRowClick"/> or toggle the row's
    /// selection.</summary>
    [Parameter]
    public bool Editable { get; set; }

    /// <summary>Draws the field a cell is edited with, in place of the built-in one. Its context holds the value, as a
    /// <typeparamref name="TValue"/>, and changes it, saves or cancels the edit, and has the error from the last
    /// attempt to save.</summary>
    [Parameter]
    public RenderFragment<GridCellEditContext<TItem, TValue>>? EditTemplate { get; set; }

    /// <summary>Checks a value before it is saved, returning why it can't be, such as <c>"Pick a later date."</c>, or
    /// null when it can. It gets the row's item and the value, as a <typeparamref name="TValue"/>, such as
    /// <c>(hike, name) =&gt; name?.Length &gt; 40 ? "Too long" : null</c> for a text field. Text can be null, such as
    /// once the field is cleared, even when the property isn't marked nullable.</summary>
    [Parameter]
    public Func<TItem, TValue?, string?>? Validate { get; set; }

    /// <summary>Merges the column's cells into one cell that spans them where rows next to each other have equal
    /// <see cref="Field"/> values, as <c>Equals</c> compares them, such as a region beside the trails sorted under it.
    /// Rows merge in the order shown, within a page and a group. A null value never merges, and neither does a row
    /// being edited or marked deleted; a row's open details end the merge. A merged cell belongs to its first row: it
    /// draws from that row's item, and a click on it, or Enter or Delete with cell navigation, acts on that row. A
    /// column the user can edit doesn't merge, so each row's value stays in reach, and cells don't merge in a grid
    /// with <see cref="TbDataGrid{TItem}.Virtualize"/> or a <see cref="TbDataGrid{TItem}.StackBelow"/> above
    /// <see cref="Breakpoint.Xs"/>, even while the grid is wide enough to show a table, in a tree, or while the user
    /// can drag the rows into a new order. Exports and copied cells still hold the value in every row.</summary>
    [Parameter]
    public bool SpanRows { get; set; }

    /// <summary>Cuts the column's text off with an ellipsis after this many lines, 1 or more, so a long name or
    /// description keeps its row short. The whole text shows in a tooltip on hover and on keyboard focus:
    /// with cell navigation, focus on its cell; without it, the cut-off text is a tab stop of its own. Screen readers,
    /// copied cells, exports and the search still get all of it. With 1, the text takes the column's width instead of
    /// widening the column, so give the column a <see cref="TbColumnBase{TItem}.Width"/>. A
    /// <see cref="TbColumnBase{TItem}.CellTemplate"/> draws its own text, so cut it off there with a
    /// <see cref="TbText"/>. When null, nothing is cut off.</summary>
    [Parameter]
    public int? MaxLines { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (MaxLines < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxLines), MaxLines, $"{nameof(MaxLines)} must be at least 1.");
        }
    }

    private protected override string MissingKey =>
        $"A {nameof(TbColumn<,>)} needs a {nameof(Field)}, an {nameof(Id)} or a {nameof(Title)}.";

    private protected override LambdaExpression? FieldExpression => Field;

    private protected override object? FieldParameters => (Editable, EditTemplate is null, Validate?.Method, SpanRows,
        MaxLines);

    internal override bool SpansRows => SpanRows;

    internal override int? LinesShown => MaxLines;

    internal override ColumnEditor Editor => !Editable ? ColumnEditor.None : EditTemplate is not null
        ? ColumnEditor.Custom : ValueType switch
        {
            null => ColumnEditor.None,
            { IsEnum: true } => ColumnEditor.Choice,
            var type when type == typeof(bool) => ColumnEditor.YesNo,
            var type when type == typeof(string) => ColumnEditor.Text,
            var type when IsNumber(type) => ColumnEditor.Number,
            var type when type == typeof(DateOnly) => ColumnEditor.Date,
            var type when type == typeof(TimeOnly) => ColumnEditor.Time,
            var type when type == typeof(DateTime) => ColumnEditor.DateAndTime,
            var type when type == typeof(DateTimeOffset) => ColumnEditor.DateAndTimeWithOffset,
            _ => ColumnEditor.None,
        };

    internal override string? ValidationErrorOf(TItem item, object? value) => Validate?.Invoke(item, Typed(value));

    internal override RenderFragment? EditTemplateOf(TItem item, object? value, string? error,
        Action<object?> setValue, Func<Task> save, Func<Task> cancel) =>
        EditTemplate?.Invoke(new(item, Typed(value), error, setValue, save, cancel));

    // An edited value is the field's own, or null for a field that accepts it.
    private static TValue? Typed(object? value) => value is TValue typed ? typed : default;
}
