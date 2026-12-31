using System.Collections;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Options;

namespace Trailblazor;

/// <summary>Builds a query from conditions on <see cref="Fields"/>, such as "Region is North ridge", joined in groups
/// that match when all or any of their conditions do. Groups can nest inside other groups. Bind <see cref="Value"/>
/// to read the query as a <see cref="QueryGroup"/>, and filter with its <see cref="QueryGroup.ToExpression{T}"/>.
/// </summary>
public sealed partial class TbQueryBuilder : TbComponentBase
{
    private Group _root = new();
    private QueryGroup? _valueFromParent;
    private QueryGroup? _raised;
    // The changes whose handlers have finished, shown as data-commits.
    private int _commits;
    // What takes focus next: the condition or group just added, or the Add condition button of a group that lost one.
    private object? _added;
    private Group? _focusAfterRemove;
    private readonly Dictionary<Group, TbButton> _addButtons = [];
    private ControlTelemetry? _telemetry;

    /// <summary>The query builder's accessible name, such as "Trail search". Required.</summary>
    [Parameter, EditorRequired]
    public string Label { get; set; } = "";

    /// <summary>The fields conditions can be written on, in the order they're listed, such as
    /// <see cref="QueryField.For{T}"/> gives. Required; a new condition starts on the first. While it's empty, such as
    /// before the fields have loaded, nothing can be added. A condition on a field that isn't here shows as a row that
    /// names the field and can only be removed, and the query keeps it until then;
    /// <see cref="QueryGroup.ToExpression{T}"/> and <see cref="QueryGroup.ToODataFilter{T}"/> throw for it when
    /// <c>T</c> has no such property.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<QueryField> Fields { get; set; } = [];

    /// <summary>The query. Bind it with <c>@bind-Value</c> to start from a saved one and hear each change; a new
    /// query is a group with no conditions, which matches everything.</summary>
    [Parameter]
    public QueryGroup? Value { get; set; }

    /// <summary>Raised with the whole query each time the user changes it.</summary>
    [Parameter]
    public EventCallback<QueryGroup> ValueChanged { get; set; }

    /// <summary>How many levels of groups the query can have, counting the outer one, which is always there. Defaults
    /// to 3; 1 leaves out the Add group button.</summary>
    [Parameter]
    public int MaxDepth { get; set; } = 3;

    /// <summary>Shows the query without letting the user change it: its lists and values can still be focused and
    /// read, and the buttons that add and remove are left out, as is the Not button of a group that doesn't use it. A
    /// <see cref="TbForm"/> with <see cref="TbForm.ReadOnly"/> makes it read-only too.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Turns off every list, value and button. A <see cref="TbForm"/> with <see cref="TbForm.Disabled"/> turns
    /// them off too.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>The words the lists and buttons show and say to screen readers. Each one left null uses the app's
    /// text.</summary>
    [Parameter]
    public QueryBuilderLabels Labels { get; set; } = new();

    /// <summary>A label the query builder's use is counted under, such as <c>"trail-search"</c>, through the
    /// <c>Trailblazor</c> meter: shown when it first renders, and used with the action <c>add_condition</c>,
    /// <c>add_group</c>, <c>remove</c> or <c>change</c> each time the user does that. The fields and values are never
    /// recorded.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [CascadingParameter(Name = TbForm.DisabledCascade)]
    private bool FormDisabled { get; set; }

    [CascadingParameter(Name = TbForm.ReadOnlyCascade)]
    private bool FormReadOnly { get; set; }

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Inject]
    private IOptions<TrailblazorOptions> Options { get; set; } = default!;

    private ControlTelemetry Telemetry => _telemetry ??= new(Services, GetType());

    private bool IsDisabled => Disabled || FormDisabled;

    private bool IsReadOnly => ReadOnly || FormReadOnly;

    private bool IsLocked => IsDisabled || IsReadOnly;

    // A disabled builder's buttons show turned off, and a read-only one has none to press.
    private bool ShowsButtons => IsDisabled || !IsReadOnly;

    private bool CantAdd => IsDisabled || Fields.Count == 0;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Label) || MaxDepth < 1)
        {
            throw new InvalidOperationException($"{nameof(TbQueryBuilder)} needs a {nameof(Label)}, which names it for "
                + $"screen readers, and a {nameof(MaxDepth)} of 1 or more.");
        }

        // A query the parent passes back after hearing it is the one already shown.
        if (!ReferenceEquals(Value, _valueFromParent))
        {
            _valueFromParent = Value;
            if (!ReferenceEquals(Value, _raised))
            {
                _root = GroupOf(Value ?? new());
            }
        }

        FindFields(_root);
    }

    // The fields can change while the query stays, as when a field's choices arrive.
    private void FindFields(Group group)
    {
        foreach (var condition in group.Conditions)
        {
            condition.Field = Fields.FirstOrDefault(field => field.Key == condition.Key);
            if (condition.Field is { } field && !condition.IsTyped)
            {
                SetType(condition, field);
            }
        }

        group.Groups.ForEach(FindFields);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        Telemetry.Rendered(TelemetryName);
        _added = null;
        var emptied = _focusAfterRemove;
        _focusAfterRemove = null;
        // The app can make the builder read-only as it hears of the removal, which takes the button away.
        if (emptied is not null && ShowsButtons && _addButtons.TryGetValue(emptied, out var button))
        {
            await button.FocusAsync();
        }
    }

    private Group GroupOf(QueryGroup query) => new()
    {
        Join = query.Join,
        Not = query.Not,
        Conditions = [.. query.Conditions.Select(filter =>
            new Condition { Key = filter.Column, Operator = filter.Operator, Value = filter.Value })],
        Groups = [.. query.Groups.Select(GroupOf)],
    };

    // A query read back from JSON holds JSON values, which take the types the field's editor works with. A built-in
    // choice's values wait for its choices, which say what type they are.
    private static void SetType(Condition condition, QueryField field)
    {
        if (field is { Kind: QueryFieldKind.Choice, Choices.Count: 0, ValueTemplate: null })
        {
            return;
        }

        var typed = FilterJson.Typed(new(condition.Key, condition.Operator, condition.Value), field.Kind switch
        {
            QueryFieldKind.Number => typeof(decimal),
            QueryFieldKind.Date => typeof(DateOnly),
            QueryFieldKind.YesNo => typeof(bool),
            QueryFieldKind.Choice => field.Choices.FirstOrDefault()?.Value.GetType(),
            _ => typeof(string),
        });
        condition.Value = condition.Operator == FilterOperator.Between
            ? typed.Values.Select(end => EditableValueOf(field, end)).Take(2).ToArray()
            : EditableValueOf(field, typed.Value);
        condition.IsTyped = true;
    }

    // A query built in code can hold any number type or a date and time, which the editors take as a decimal or a day.
    private static object? EditableValueOf(QueryField field, object? value) => (field.Kind, value) switch
    {
        (QueryFieldKind.Number, _) when NumberTypes.TryToDecimal(value, out var number) => number,
        (QueryFieldKind.Date, DateTime time) => DateOnly.FromDateTime(time),
        (QueryFieldKind.Date, DateTimeOffset time) => DateOnly.FromDateTime(time.UtcDateTime),
        _ => value,
    };

    private static QueryGroup QueryOf(Group group) => new()
    {
        Join = group.Join,
        Not = group.Not,
        Conditions = [.. group.Conditions.Select(condition =>
            new GridFilter(condition.Key, condition.Operator, condition.Value))],
        Groups = [.. group.Groups.Select(QueryOf)],
    };

    private async Task ChangedAsync(string action, MouseEventArgs? args = null)
    {
        Telemetry.Used(TelemetryName, action, args is null ? null : ControlTelemetry.InputOf(args));
        _raised = QueryOf(_root);
        // Counted in finally, after the app's callback, since the builder shows the change before it runs.
        try
        {
            await ValueChanged.InvokeAsync(_raised);
        }
        finally
        {
            _commits++;
        }
    }

    private Condition NewCondition() => new()
    {
        Key = Fields[0].Key, Field = Fields[0], Operator = OperatorsOf(Fields[0])[0], IsTyped = true,
    };

    private Task AddConditionAsync(Group group, MouseEventArgs args)
    {
        var condition = NewCondition();
        group.Conditions.Add(condition);
        _added = condition;
        return ChangedAsync("add_condition", args);
    }

    // A new group starts with a condition, since an empty one matches everything.
    private Task AddGroupAsync(Group group, MouseEventArgs args)
    {
        var inner = new Group { Conditions = [NewCondition()] };
        group.Groups.Add(inner);
        _added = inner;
        return ChangedAsync("add_group", args);
    }

    private Task RemoveConditionAsync(Group group, Condition condition, MouseEventArgs args)
    {
        group.Conditions.Remove(condition);
        _focusAfterRemove = group;
        return ChangedAsync("remove", args);
    }

    private Task RemoveGroupAsync(Group parent, Group group, MouseEventArgs args)
    {
        parent.Groups.Remove(group);
        Forget(group);
        _focusAfterRemove = parent;
        return ChangedAsync("remove", args);
    }

    private void Forget(Group group)
    {
        _addButtons.Remove(group);
        group.Groups.ForEach(Forget);
    }

    private Task JoinAsync(Group group, QueryJoin join)
    {
        group.Join = join;
        return ChangedAsync("change");
    }

    private Task NotAsync(Group group, bool not)
    {
        group.Not = not;
        return ChangedAsync("change");
    }

    // Another field takes its first comparison and an empty value, since the old value may not suit it.
    private Task FieldAsync(Condition condition, string? key)
    {
        var field = Fields.First(field => field.Key == key);
        (condition.Key, condition.Field, condition.Operator) = (field.Key, field, OperatorsOf(field)[0]);
        (condition.Value, condition.IsTyped) = (null, true);
        return ChangedAsync("change");
    }

    // The value stays unless the new comparison takes none, or takes a list or a range where the old one didn't.
    private Task OperatorAsync(Condition condition, FilterOperator op)
    {
        if (!Comparisons.NeedsValue(op) || Comparisons.TakesList(op) != Comparisons.TakesList(condition.Operator)
            || (op == FilterOperator.Between) != (condition.Operator == FilterOperator.Between))
        {
            condition.Value = null;
        }

        condition.Operator = op;
        return ChangedAsync("change");
    }

    private Task ValueAsync(Condition condition, object? value)
    {
        condition.Value = value;
        return ChangedAsync("change");
    }

    private Task ChoicesAsync(Condition condition, QueryField field, IReadOnlyList<string>? keys) =>
        ValueAsync(condition, (keys ?? []).Select(key => ChoiceOf(field, key)).ToList());

    // A template's handlers may belong to the page, so the builder renders itself again after taking their value. A
    // locked builder takes none, since a template might not lock its own editor.
    private Func<object?, Task> TemplateSetter(Func<object?, Task> set) => async value =>
    {
        if (IsLocked)
        {
            return;
        }

        await set(value);
        StateHasChanged();
    };

    // A range holds its start and end, either of which can be missing.
    private static object? EndOf(Condition condition, int at) =>
        condition.Value is object?[] ends && at < ends.Length ? ends[at] : null;

    private Task EndAsync(Condition condition, int at, object? value)
    {
        object?[] ends = [EndOf(condition, 0), EndOf(condition, 1)];
        ends[at] = value;
        return ValueAsync(condition, ends);
    }

    private static IReadOnlyList<FilterOperator> OperatorsOf(QueryField field) => field.Kind switch
    {
        QueryFieldKind.Text => Comparisons.ForText,
        QueryFieldKind.Number or QueryFieldKind.Date => Comparisons.ForNumbers,
        QueryFieldKind.YesNo => [FilterOperator.EqualTo, .. EmptyTests(field)],
        _ => [FilterOperator.EqualTo, FilterOperator.NotEqualTo, FilterOperator.IsAnyOf, FilterOperator.IsNoneOf,
            .. EmptyTests(field)],
    };

    private static FilterOperator[] EmptyTests(QueryField field) =>
        field.CanBeEmpty ? [FilterOperator.IsEmpty, FilterOperator.IsNotEmpty] : [];

    // A date's comparisons read as before and after.
    private string OperatorLabel(QueryField field, FilterOperator op) => (field.Kind, op) switch
    {
        (QueryFieldKind.Date, FilterOperator.LessThan) => Text(Labels.Before, TbStrings.QueryBuilderBefore),
        (QueryFieldKind.Date, FilterOperator.LessThanOrEqualTo) =>
            Text(Labels.OnOrBefore, TbStrings.QueryBuilderOnOrBefore),
        (QueryFieldKind.Date, FilterOperator.GreaterThan) => Text(Labels.After, TbStrings.QueryBuilderAfter),
        (QueryFieldKind.Date, FilterOperator.GreaterThanOrEqualTo) =>
            Text(Labels.OnOrAfter, TbStrings.QueryBuilderOnOrAfter),
        _ => Comparisons.NameOf(op, Labels.Comparisons, Localizer),
    };

    // A choice's option is its place in the field's list, since its value can be any type.
    private static string? ChoiceKeyOf(QueryField field, object? value) =>
        field.Choices.ToList().FindIndex(choice => SameChoice(choice.Value, value)) is var at and >= 0
            ? at.ToString(CultureInfo.InvariantCulture) : null;

    // A number read back from JSON is a decimal, so a choice whose value is another number type matches it by value.
    private static bool SameChoice(object choice, object? value) => Equals(choice, value)
        || NumberTypes.TryToDecimal(choice, out var number) && NumberTypes.TryToDecimal(value, out var other)
        && number == other;

    private static object? ChoiceOf(QueryField field, string? key) =>
        int.TryParse(key, CultureInfo.InvariantCulture, out var at) && at >= 0 && at < field.Choices.Count
            ? field.Choices[at].Value : null;

    private static IReadOnlyList<string> ChoiceKeysOf(Condition condition, QueryField field) =>
        condition.Value is IEnumerable values and not string
            ? [.. values.Cast<object?>().Select(value => ChoiceKeyOf(field, value)).OfType<string>()]
            : [];

    private string Text(string? label, string key) => label ?? Localizer[key];

    private string Format(string? label, string key, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, Text(label, key), args);

    // The query as the user edits it, kept as one object per condition and group so each keeps its place and focus.
    private sealed class Group
    {
        public QueryJoin Join { get; set; }

        public bool Not { get; set; }

        public List<Condition> Conditions { get; init; } = [];

        public List<Group> Groups { get; init; } = [];
    }

    private sealed class Condition
    {
        public required string Key { get; set; }

        // Null while none of the fields has the key.
        public QueryField? Field { get; set; }

        public FilterOperator Operator { get; set; }

        public object? Value { get; set; }

        // Whether the value has the type the field's editor works with, rather than what the app gave.
        public bool IsTyped { get; set; }
    }
}
