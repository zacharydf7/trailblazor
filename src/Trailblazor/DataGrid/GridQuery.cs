using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;

namespace Trailblazor;

// Applies a GridRequest to an IQueryable with expressions a database provider can translate: members, constants,
// comparisons, LINQ's Queryable methods and string's ToLower, Contains, StartsWith and EndsWith, never a delegate.
[RequiresUnreferencedCode(GridRequest.FindsMembers)]
[RequiresDynamicCode(GridRequest.MakesGenericMethods)]
internal sealed class GridQuery<T>(IReadOnlyDictionary<string, Expression<Func<T, object?>>>? columns)
{
    private readonly ParameterExpression _row = Expression.Parameter(typeof(T), "row");

    // Each column's filters apply in order, each joined to those before it, as the grid's own filtering does.
    public IQueryable<T> Filtered(GridRequest request, IQueryable<T> rows)
    {
        List<Expression> parts = [];
        foreach (var filters in request.Filters.GroupBy(filter => filter.Column))
        {
            var member = MemberOf(filters.Key);
            Expression? joined = null;
            foreach (var filter in filters)
            {
                if (QueryGroup.ConditionOf(filter, member) is not { } condition)
                {
                    continue;
                }

                joined = joined is null ? condition
                    : filter.Join == FilterJoin.Or ? Expression.OrElse(joined, condition)
                    : Expression.AndAlso(joined, condition);
            }

            if (joined is not null)
            {
                parts.Add(joined);
            }
        }

        if (request.Search is { Length: > 0 } search)
        {
            parts.Add(SearchOf(request.SearchColumns, search));
        }

        // No null tests on the way to a value, as ToExpression has: EF Core can't translate one on a projected object.
        if (request.Query is { } query && QueryGroup.BodyOf(query, condition =>
                QueryGroup.ConditionOf(condition, MemberOf(condition.Column))) is { } matched)
        {
            parts.Add(matched);
        }

        return parts.Count == 0 ? rows
            : rows.Where(Expression.Lambda<Func<T, bool>>(parts.Aggregate(Expression.AndAlso), _row));
    }

    // A database can search only text columns the way the grid searches a cell's text, so other columns are left out.
    private Expression SearchOf(IEnumerable<string> keys, string search) => keys.Select(MemberOf)
        .Where(member => member.Type == typeof(string))
        .Select(member => QueryGroup.ConditionOf(new("", FilterOperator.Contains, search), member)!)
        .DefaultIfEmpty(Expression.Constant(false))
        .Aggregate(Expression.OrElse);

    public IQueryable<T> InGroup(GridRequest request, IQueryable<T> rows)
    {
        foreach (var (column, value) in request.Groups.Zip(request.Group))
        {
            var member = MemberOf(column);
            var test = Expression.Equal(member, Expression.Constant(ValueFor(value, member.Type), member.Type));
            rows = rows.Where(Expression.Lambda<Func<T, bool>>(test, _row));
        }

        return rows;
    }

    public IQueryable<T> Sorted<TKey>(GridRequest request, IQueryable<T> rows, Expression<Func<T, TKey>> key)
    {
        IOrderedQueryable<T>? sorted = null;
        foreach (var sort in request.Sorts)
        {
            var member = MemberOf(sort.Column);
            var method = (sorted is null ? nameof(Queryable.OrderBy) : nameof(Queryable.ThenBy))
                + (sort.Direction == SortDirection.Descending ? "Descending" : "");
            var call = Expression.Call(typeof(Queryable), method, [typeof(T), member.Type], (sorted ?? rows).Expression,
                Expression.Quote(Expression.Lambda(member, _row)));
            sorted = (IOrderedQueryable<T>)rows.Provider.CreateQuery<T>(call);
        }

        return sorted is null ? rows.OrderBy(key) : sorted.ThenBy(key);
    }

    // rows.GroupBy(row => member).Select(group => new GridGroup(group.Key, group.Count()))
    public IQueryable<GridGroup> GroupsOf(IQueryable<T> rows, string column)
    {
        var member = MemberOf(column);
        var grouping = typeof(IGrouping<,>).MakeGenericType(member.Type, typeof(T));
        var grouped = Expression.Call(typeof(Queryable), nameof(Queryable.GroupBy), [typeof(T), member.Type],
            rows.Expression, Expression.Quote(Expression.Lambda(member, _row)));
        var group = Expression.Parameter(grouping, "group");
        var shape = Expression.New(typeof(GridGroup).GetConstructor([typeof(object), typeof(int)])!,
            Expression.Convert(Expression.Property(group, "Key"), typeof(object)),
            Expression.Call(typeof(Enumerable), nameof(Enumerable.Count), [typeof(T)], group));
        return rows.Provider.CreateQuery<GridGroup>(Expression.Call(typeof(Queryable), nameof(Queryable.Select),
            [grouping, typeof(GridGroup)], grouped, Expression.Quote(Expression.Lambda(shape, group))));
    }

    // A map is the only list of keys a request from a client may name, so a key outside it doesn't fall back to a
    // member, which could be one the grid doesn't show.
    private Expression MemberOf(string column)
    {
        if (columns is not null)
        {
            return columns.TryGetValue(column, out var field)
                ? Unboxed(new Replacer(field.Parameters[0], _row).Visit(field.Body))
                : throw new InvalidOperationException($"The \"{column}\" column isn't in the columns given to "
                    + "ApplyTo or ToResultAsync.");
        }

        Expression member = _row;
        foreach (var name in column.Split('.'))
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
            var found = (MemberInfo?)member.Type.GetProperty(name, flags) ?? member.Type.GetField(name, flags)
                ?? throw new InvalidOperationException($"The \"{column}\" column names no member of {typeof(T).Name}. "
                    + "Map the column to one in the columns given to ApplyTo or ToResultAsync.");
            member = Expression.MakeMemberAccess(member, found);
        }

        return member;
    }

    // A field such as row => row.Hours reads as object, which boxes a number or date; the member itself compares.
    private static Expression Unboxed(Expression body) =>
        body is UnaryExpression { NodeType: ExpressionType.Convert } box && box.Type == typeof(object)
            ? box.Operand : body;

    // A group's value read back from JSON is a JSON element, and a number from JSON is a decimal.
    private static object? ValueFor(object? value, Type type)
    {
        var plain = Nullable.GetUnderlyingType(type) ?? type;
        return FilterJson.Typed(new("", FilterOperator.EqualTo, value), plain).Value switch
        {
            null => null,
            var typed when typed.GetType() == plain => typed,
            DateOnly day when plain == typeof(DateTime) => day.ToDateTime(TimeOnly.MinValue),
            var typed when plain.IsEnum => Enum.ToObject(plain, typed),
            var typed => Convert.ChangeType(typed, plain, CultureInfo.InvariantCulture),
        };
    }

    // A mapped field's parameter becomes the query's row, since a database can't call the field as a delegate.
    private sealed class Replacer(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
    }
}
