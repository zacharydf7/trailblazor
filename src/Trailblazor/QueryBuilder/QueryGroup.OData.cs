using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;

namespace Trailblazor;

public sealed partial record QueryGroup
{
    /// <summary>The query as an OData <c>$filter</c>, such as <c>tolower(Region) eq 'north ridge' and LengthKm ge 8</c>,
    /// for an API that takes one. Each condition's column names one of <typeparamref name="T"/>'s public properties, or
    /// a path to one inside another: <c>Shipping.City</c> is written <c>Shipping/City</c>. It compares as
    /// <see cref="ToExpression{T}"/> does: text compares in lower case, missing text meets only the negative
    /// comparisons, and a day matches a <see cref="DateTime"/> anywhere on that day through <c>date()</c>, which reads
    /// a <see cref="DateTimeOffset"/> in its own offset, not in UTC as <see cref="ToExpression{T}"/> does. A quote in text is doubled, and an enum value is written as its name in quotes, as OData 4.01 allows. A
    /// value other than text, a number, a day, yes or no, or an enum value throws. A condition still waiting for its
    /// value is left out, and a query with nothing to check gives an empty string; leave <c>$filter</c> out of the
    /// request then. A trimmed app must keep the properties of the classes inside <typeparamref name="T"/>, as for
    /// <see cref="ToExpression{T}"/>. Escape the text, such as with <see cref="Uri.EscapeDataString(string)"/>, to put
    /// it in an address.</summary>
    public string ToODataFilter<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>() =>
        ODataOf(this, typeof(T), inner: false) ?? "";

    // An inner group of two or more parts is wrapped in parentheses, since OData's and comes before its or. A group
    // with Not always is, inside not (...).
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
        var path = PathOf(type, condition.Column);
        // The API's model has no Value inside a nullable struct.
        var name = string.Join('/', path.Select(property => property.Name).Where((name, index) =>
            name != "Value" || Nullable.GetUnderlyingType(path[index].DeclaringType!) is null));
        var held = path[^1].PropertyType;
        var plain = Nullable.GetUnderlyingType(held) ?? held;
        // A null object on the path leaves the value missing, whatever its own type.
        var canBeNull = path.Count > 1 || !held.IsValueType || plain != held;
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
            // The server lowers its text without the app's culture, so the values are lowered the invariant way.
            string Text(object value) => Quoted(value.ToString()!.ToLowerInvariant());
            var lowered = $"tolower({name})";
            var wanted = Text(values[0]);
            // OData's functions give null for missing text, and not of null is still null, so each function settles
            // the null case itself, as ToExpression does.
            return condition.Operator switch
            {
                FilterOperator.IsAnyOf => Joined(values.Select(value => $"{lowered} eq {Text(value)}"), "or"),
                FilterOperator.IsNoneOf => Joined(values.Select(value => $"{lowered} ne {Text(value)}"), "and"),
                FilterOperator.Contains => $"({name} ne null and contains({lowered},{wanted}))",
                FilterOperator.DoesNotContain => $"({name} eq null or not contains({lowered},{wanted}))",
                FilterOperator.StartsWith => $"({name} ne null and startswith({lowered},{wanted}))",
                FilterOperator.EndsWith => $"({name} ne null and endswith({lowered},{wanted}))",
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
