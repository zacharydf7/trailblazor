namespace Trailblazor;

/// <summary>What a <see cref="QueryField.ValueTemplate"/> needs: the condition's value, its comparison, the name to
/// give the editor, and a way to set the value.</summary>
public sealed class QueryValueContext
{
    private readonly Func<object?, Task> _set;

    internal QueryValueContext(object? value, FilterOperator op, string label, Func<object?, Task> set)
    {
        Value = value;
        Operator = op;
        Label = label;
        _set = set;
    }

    /// <summary>The value, or null while there is none: a list of values for <see cref="FilterOperator.IsAnyOf"/>
    /// and <see cref="FilterOperator.IsNoneOf"/>, and one end of the range for <see cref="FilterOperator.Between"/>,
    /// which draws the template once for each end.</summary>
    public object? Value { get; }

    /// <summary>The condition's comparison.</summary>
    public FilterOperator Operator { get; }

    /// <summary>The editor's accessible name, as the built-in editors have it: "Value", or "To" for the end of a
    /// range, as <see cref="TbQueryBuilder.Labels"/> words them. Give it to the editor as its accessible
    /// name, such as through its <c>AriaLabel</c>.</summary>
    public string Label { get; }

    /// <summary>Sets the value, or the end of the range this editor is for, and raises the query builder's
    /// <see cref="TbQueryBuilder.ValueChanged"/>.</summary>
    public Task SetValueAsync(object? value) => _set(value);
}
