using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;

namespace Trailblazor;

public sealed partial record QueryGroup
{
    /// <summary>The query as an OData <c>$filter</c>, such as <c>contains(tolower(Name),'ridge') and LengthKm ge 8</c>,
    /// for an API that takes one. It matches the items <see cref="ToExpression{T}"/> matches: each condition's column
    /// names one of <typeparamref name="T"/>'s public properties, text compares in lower case, and a date matches a
    /// <see cref="DateTime"/> or <see cref="DateTimeOffset"/> anywhere on that day through <c>date()</c>. A quote in
    /// text is doubled, and an enum value is written as its name in quotes, as OData 4.01 allows. A condition still
    /// waiting for its value is left out, and a query with nothing to check gives an empty string, so leave out
    /// <c>$filter</c>. Escape the text, such as with <see cref="Uri.EscapeDataString(string)"/>, to put it in an
    /// address.</summary>
    public string ToODataFilter<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>() =>
        ODataOf(this, typeof(T), inner: false) ?? "";

    // An inner group of two or more parts is wrapped in parentheses, since OData's and comes before its or, and so is
    // a group with Not.
    private static string? ODataOf(QueryGroup group,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type type, bool inner)
    {
        List<string> parts =
        [
            .. group.Conditions.Select(condition => ODataConditionOf(condition, type)).OfType<string>(),
            .. group.Groups.Select(nested => ODataOf(nested, type, inner: true)).OfType<string>(),
        ];
        var joined = string.Join(group.Join == QueryJoin.And ? " and " : " or ", parts);
        return parts.Count == 0 ? null : group.Not ? $"not ({joined})"
            : inner && parts.Count > 1 ? $"({joined})" : joined;
    }

    private static string? ODataConditionOf(GridFilter condition,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type type)
    {
        var property = type.GetProperty(condition.Column, BindingFlags.Public | BindingFlags.Instance)
            ?? throw new InvalidOperationException(
                $"{type.Name} has no public property \"{condition.Column}\" for a query's condition.");
        var name = property.Name;
        var plain = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        var canBeNull = !property.PropertyType.IsValueType || plain != property.PropertyType;
        condition = FilterJson.Typed(condition, plain);
        switch (condition.Operator)
        {
            case FilterOperator.IsEmpty:
                return plain == typeof(string) ? $"({name} eq null or {name} eq '')"
                    : canBeNull ? $"{name} eq null" : "false";
            case FilterOperator.IsNotEmpty:
                return plain == typeof(string) ? $"({name} ne null and {name} ne '')"
                    : canBeNull ? $"{name} ne null" : "true";
            case FilterOperator.Between:
                return EndsOf(condition, end => ODataConditionOf(end, type), (start, end) => $"({start} and {end})");
        }

        var values = condition.Values.Where(value => value is not (null or "")).Select(value => value!).ToList();
        if (values.Count == 0)
        {
            return null;
        }

        if (plain == typeof(string))
        {
            var lowered = $"tolower({name})";
            var wanted = Quoted(Lowered(values[0]));
            return condition.Operator switch
            {
                FilterOperator.IsAnyOf => Joined(values.Select(value => $"{lowered} eq {Quoted(Lowered(value))}"), "or"),
                FilterOperator.IsNoneOf => Joined(values.Select(value => $"{lowered} ne {Quoted(Lowered(value))}"), "and"),
                FilterOperator.Contains => $"contains({lowered},{wanted})",
                // OData's functions give null for missing text, which meets no test, so missing text is let in by name.
                FilterOperator.DoesNotContain => $"({name} eq null or not contains({lowered},{wanted}))",
                FilterOperator.StartsWith => $"startswith({lowered},{wanted})",
                FilterOperator.EndsWith => $"endswith({lowered},{wanted})",
                FilterOperator.NotEqualTo => $"{lowered} ne {wanted}",
                _ => $"{lowered} eq {wanted}",
            };
        }

        var target = values[0] is DateOnly && (plain == typeof(DateTime) || plain == typeof(DateTimeOffset))
            ? $"date({name})" : name;
        return condition.Operator switch
        {
            FilterOperator.IsAnyOf => Joined(values.Select(value => $"{target} eq {Literal(value)}"), "or"),
            // A missing value differs from every value, so it meets each ne.
            FilterOperator.IsNoneOf => Joined(values.Select(value => $"{target} ne {Literal(value)}"), "and"),
            _ => $"{target} {ODataOperator(condition.Operator)} {Literal(values[0])}",
        };
    }

    private static string Joined(IEnumerable<string> tests, string join)
    {
        List<string> each = [.. tests];
        return each.Count == 1 ? each[0] : $"({string.Join($" {join} ", each)})";
    }

    private static string ODataOperator(FilterOperator op) => op switch
    {
        FilterOperator.EqualTo => "eq",
        FilterOperator.NotEqualTo => "ne",
        FilterOperator.LessThan => "lt",
        FilterOperator.LessThanOrEqualTo => "le",
        FilterOperator.GreaterThan => "gt",
        FilterOperator.GreaterThanOrEqualTo => "ge",
        _ => throw new InvalidOperationException($"A query can't compare a value with {op}."),
    };

    private static string Literal(object value) => value switch
    {
        bool yes => yes ? "true" : "false",
        Enum choice => Quoted(choice.ToString()),
        DateOnly day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        string text => Quoted(text),
        _ when NumberTypes.IsNumber(value.GetType()) => Convert.ToString(value, CultureInfo.InvariantCulture)!,
        _ => throw new InvalidOperationException($"A query can't write a {value.GetType().Name} as OData."),
    };

    private static string Quoted(string text) => $"'{text.Replace("'", "''", StringComparison.Ordinal)}'";
}
