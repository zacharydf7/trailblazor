namespace Trailblazor;

// A query, such as a query builder's, that rows must match on top of the column filters and the search.
public partial class TbDataGrid<TItem>
{
    private QueryGroup? _query;
    private QueryGroup? _queryFromParent;

    // The query as text for the request key, with each value as invariant text.
    private string QueryKey => _query is null ? "" : KeyOf(_query);

    private static string KeyOf(QueryGroup group) => (group.Not ? "not " : "") + group.Join + "("
        + string.Join(",", group.Conditions.Select(condition =>
                $"{condition.Column}|{condition.Operator}|{string.Join(";", condition.Values.Select(ChoiceKey))}")
            .Concat(group.Groups.Select(KeyOf))) + ")";

    // A group with nothing to check matches every row, as QueryGroup.ToExpression does.
    private Func<TItem, bool>? QueryMatcher(QueryGroup group)
    {
        List<Func<TItem, bool>> parts =
        [
            .. group.Conditions.Select(ConditionMatcher).OfType<Func<TItem, bool>>(),
            .. group.Groups.Select(QueryMatcher).OfType<Func<TItem, bool>>(),
        ];
        if (parts.Count == 0)
        {
            return null;
        }

        Func<TItem, bool> body = group.Join == QueryJoin.And
            ? item => parts.All(part => part(item)) : item => parts.Any(part => part(item));
        return group.Not ? item => !body(item) : body;
    }

    // A condition is left out while it waits for its value, or when its column isn't there or has no value to read.
    // It compares the column's value as the column's own filters do.
    private Func<TItem, bool>? ConditionMatcher(GridFilter condition)
    {
        if (_columns.FirstOrDefault(column => column.Key == condition.Column) is not { CanQuery: true } column
            || (Comparisons.NeedsValue(condition.Operator) && condition.Values.All(value => value is null or "")))
        {
            return null;
        }

        var typed = FilterJson.Typed(condition, column.FilterType);
        return item =>
        {
            var value = column.FilterValueOf(item);
            return FilterMatch.Matches(value, () => column.TextOf(value), typed);
        };
    }
}
