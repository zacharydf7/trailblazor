using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;

namespace Trailblazor;

/// <summary>A group of conditions, and of groups inside it, that a <see cref="TbQueryBuilder"/> builds: an item
/// matches when it meets all of them or any of them, as <see cref="Join"/> says, or the opposite when
/// <see cref="Not"/> is set. It reads and writes as JSON, so a query can be saved, and <see cref="ToExpression{T}"/>
/// turns it into a filter for a list or a database query. Two groups are equal when they have the same join and Not,
/// and equal conditions and inner groups in the same order.</summary>
public sealed partial record QueryGroup
{
    /// <summary>Whether the other group has the same join and Not, equal conditions and equal inner groups, in the
    /// same order.</summary>
    public bool Equals(QueryGroup? other) => other is not null && Join == other.Join && Not == other.Not
        && Conditions.SequenceEqual(other.Conditions) && Groups.SequenceEqual(other.Groups);

    /// <summary>A hash code that equal groups share.</summary>
    public override int GetHashCode() => HashCode.Combine(Join, Not, Conditions.Count, Groups.Count);

    /// <summary>Whether an item has to meet all of the conditions and groups, or any of them.</summary>
    public QueryJoin Join { get; init; }

    /// <summary>Whether the group matches the items its conditions and groups leave out: with
    /// <see cref="QueryJoin.And"/>, an item matches unless it meets all of them, and with <see cref="QueryJoin.Or"/>,
    /// when it meets none of them. A group with nothing to check still matches every item.</summary>
    public bool Not { get; init; }

    /// <summary>The conditions, each on a field named by its <see cref="GridFilter.Column"/>, which is a
    /// <see cref="QueryField.Key"/>.</summary>
    public IReadOnlyList<GridFilter> Conditions { get; init; } = [];

    /// <summary>The groups inside this one, each with a join of its own.</summary>
    public IReadOnlyList<QueryGroup> Groups { get; init; } = [];

    /// <summary>A filter that's true for the items that match, for <c>Where</c> on a list or on an EF Core query. Each
    /// condition's column names one of <typeparamref name="T"/>'s public properties, or a path to one inside another,
    /// such as <c>Shipping.City</c>; an item whose <c>Shipping</c> is null then compares as one with no city. EF Core
    /// can't check for that null on an object a <c>Select</c> built, so filter by such a path before the
    /// <c>Select</c>. Text compares in lower case, so it ignores case in memory and wherever the database lowers text,
    /// and a date matches a <see cref="DateTime"/> anywhere on that day, or a <see cref="DateTimeOffset"/> anywhere on
    /// that day in UTC. A condition still waiting for its value is left out, and a query with nothing to check matches
    /// every item. In a trimmed app, <typeparamref name="T"/>'s own properties are kept for you, but those of the
    /// classes inside it aren't; keep them yourself, such as with <see cref="DynamicDependencyAttribute"/>.</summary>
    public Expression<Func<T, bool>> ToExpression<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>()
    {
        var item = Expression.Parameter(typeof(T), "item");
        return Expression.Lambda<Func<T, bool>>(BodyOf(this, condition =>
        {
            var member = PathOf(typeof(T), condition.Column).Aggregate((Expression)item, Expression.Property);
            return ConditionOf(condition, member) is { } met ? WithParents(condition.Operator, member, met) : null;
        }) ?? Expression.Constant(true), item);
    }

    // The properties a condition's column names: one of the type's own, or for Shipping.City, Shipping and then City.
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "The type's own properties are kept by its "
        + "annotation; the query builder's page and the trimming guide tell a trimmed app to keep the ones inside them.")]
    private static List<PropertyInfo> PathOf(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type type, string column)
    {
        List<PropertyInfo> path = [];
        foreach (var name in column.Split('.'))
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
            path.Add((path.Count == 0 ? type.GetProperty(name, flags) : path[^1].PropertyType.GetProperty(name, flags))
                ?? throw new InvalidOperationException(
                    $"{type.Name} has no public property \"{column}\" for a query's condition."));
        }

        return path;
    }

    // When an object on the path is null, the value is missing, so only the comparisons a missing value meets match.
    private static Expression WithParents(FilterOperator op, Expression member, Expression met)
    {
        var missingMeets = op is FilterOperator.IsEmpty or FilterOperator.NotEqualTo or FilterOperator.DoesNotContain
            or FilterOperator.IsNoneOf;
        while (member is MemberExpression { Expression: MemberExpression parent })
        {
            // HasValue can be read on a null.
            var nullable = Nullable.GetUnderlyingType(parent.Type) is not null
                && member is not MemberExpression { Member.Name: "HasValue" };
            if (!parent.Type.IsValueType || nullable)
            {
                var none = Expression.Constant(null, parent.Type);
                var isNull = parent.Type.IsValueType ? Expression.Equal(parent, none)
                    : Expression.ReferenceEqual(parent, none);
                met = missingMeets ? Expression.OrElse(isNull, met) : Expression.AndAlso(Expression.Not(isNull), met);
            }

            member = parent;
        }

        return met;
    }

    // The group's conditions and groups, joined; null when none has anything to check.
    internal static Expression? BodyOf(QueryGroup group, Func<GridFilter, Expression?> conditionOf)
    {
        List<Expression> parts =
        [
            .. group.Conditions.Select(conditionOf).OfType<Expression>(),
            .. group.Groups.Select(inner => BodyOf(inner, conditionOf)).OfType<Expression>(),
        ];
        if (parts.Count == 0)
        {
            return null;
        }

        var body = parts.Aggregate(group.Join == QueryJoin.And ? Expression.AndAlso : Expression.OrElse);
        return group.Not ? Expression.Not(body) : body;
    }

    // Null for a condition still waiting for its value.
    internal static Expression? ConditionOf(GridFilter condition, Expression member)
    {
        var plain = Nullable.GetUnderlyingType(member.Type) ?? member.Type;
        var canBeNull = !member.Type.IsValueType || plain != member.Type;
        // A query read back from JSON holds JSON values, which take the property's type.
        condition = FilterJson.Typed(condition, plain);
        Expression? isNull = canBeNull ? Expression.Equal(member, Expression.Constant(null, member.Type)) : null;
        switch (condition.Operator)
        {
            case FilterOperator.IsEmpty:
                return member.Type == typeof(string) ? Expression.OrElse(isNull!, Expression.Equal(member,
                    Expression.Constant(""))) : isNull ?? Expression.Constant(false);
            case FilterOperator.IsNotEmpty:
                return Expression.Not(ConditionOf(condition with { Operator = FilterOperator.IsEmpty }, member)!);
            case FilterOperator.IsNoneOf:
                return ConditionOf(condition with { Operator = FilterOperator.IsAnyOf }, member) is { } any
                    ? Expression.Not(any) : null;
            case FilterOperator.Between:
                return EndsOf(condition, end => ConditionOf(end, member), Expression.AndAlso);
        }

        var values = condition.Values.Where(value => value is not (null or "")).Select(value => value!).ToList();
        if (values.Count == 0)
        {
            return null;
        }

        if (member.Type == typeof(string))
        {
            return condition.Operator == FilterOperator.IsAnyOf
                ? values.Select(value => TextOf(FilterOperator.EqualTo, member, isNull!, Lowered(value)))
                    .Aggregate(Expression.OrElse)
                : TextOf(condition.Operator, member, isNull!, Lowered(values[0]));
        }

        if (condition.Operator is FilterOperator.Contains or FilterOperator.DoesNotContain
            or FilterOperator.StartsWith or FilterOperator.EndsWith)
        {
            throw new NotSupportedException($"The \"{condition.Column}\" column holds {plain.Name} values, not text, "
                + $"so a query can't apply {condition.Operator} to it.");
        }

        // Text typed for a column of another type, such as a time or a number, is read as that type.
        values = [.. values.Select(value => value is not string text ? value
            : NumberTypes.IsNumber(plain)
                && decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number
            : FilterJson.TextValueOf(text, plain))];
        if (values.Any(value => value is string))
        {
            throw new NotSupportedException($"The \"{condition.Column}\" column holds {plain.Name} values, which a "
                + $"query can't read from the text of its {condition.Operator} condition.");
        }

        if ((plain == typeof(DateTime) || plain == typeof(DateTimeOffset)) && values[0] is DateOnly day)
        {
            return DayOf(condition.Operator, member, day);
        }

        if (NumberTypes.IsNumber(plain) && NumberTypes.IsWhole(plain))
        {
            return condition.Operator == FilterOperator.IsAnyOf
                ? values.Select(value => WholeOf(FilterOperator.EqualTo, member, isNull, value))
                    .Aggregate(Expression.OrElse)
                : WholeOf(condition.Operator, member, isNull, values[0]);
        }

        // Other numbers compare in their own type, since a double such as NaN can't convert to a decimal.
        if (NumberTypes.IsNumber(plain))
        {
            return Matching(condition.Operator, values, member, value =>
                Expression.Constant(plain == typeof(decimal) ? NumberTypes.ToDecimal(value)
                    : Convert.ChangeType(value, plain, CultureInfo.InvariantCulture), member.Type));
        }

        return Matching(condition.Operator, values, member, value =>
            Expression.Constant(plain.IsEnum ? Enum.ToObject(plain, value) : value, member.Type));
    }

    // A whole-number member compares in its own type, so an index can serve it. A bound with a fraction rounds to the
    // whole number that gives the same rows, and one past the type's range matches every row with a value or none.
    private static Expression WholeOf(FilterOperator op, Expression member, Expression? isNull, object value)
    {
        if (op == FilterOperator.NotEqualTo)
        {
            return Expression.Not(WholeOf(FilterOperator.EqualTo, member, isNull, value));
        }

        var plain = Nullable.GetUnderlyingType(member.Type) ?? member.Type;
        var (min, max) = NumberTypes.Limits(plain);
        // NaN sorts below every number, as the grid compares it in memory.
        var number = NumberTypes.TryToDecimal(value, out var exact) ? exact
            : Convert.ToDouble(value, CultureInfo.InvariantCulture) > 0 ? decimal.MaxValue : decimal.MinValue;
        var (floor, ceiling) = (decimal.Floor(number), decimal.Ceiling(number));
        Expression Every() => isNull is null ? Expression.Constant(true) : Expression.Not(isNull);
        Expression None() => Expression.Constant(false);
        Expression Bound(decimal bound) =>
            Expression.Constant(Convert.ChangeType(bound, plain, CultureInfo.InvariantCulture), member.Type);
        return op switch
        {
            FilterOperator.EqualTo => number != floor || number < min || number > max ? None()
                : Expression.Equal(member, Bound(number)),
            FilterOperator.LessThan => ceiling > max ? Every() : ceiling <= min ? None()
                : Expression.LessThan(member, Bound(ceiling)),
            FilterOperator.LessThanOrEqualTo => floor >= max ? Every() : floor < min ? None()
                : Expression.LessThanOrEqual(member, Bound(floor)),
            FilterOperator.GreaterThan => floor < min ? Every() : floor >= max ? None()
                : Expression.GreaterThan(member, Bound(floor)),
            FilterOperator.GreaterThanOrEqualTo => ceiling <= min ? Every() : ceiling > max ? None()
                : Expression.GreaterThanOrEqual(member, Bound(ceiling)),
            _ => throw new InvalidOperationException($"A query can't compare a value with {op}."),
        };
    }

    // A range is a condition on each end it has, and an item must meet both.
    private static TResult? EndsOf<TResult>(GridFilter range, Func<GridFilter, TResult?> conditionOf,
        Func<TResult, TResult, TResult> both) where TResult : class
    {
        var ends = range.Values.ToList();
        TResult? End(int at, FilterOperator op) => ends.ElementAtOrDefault(at) is { } value and not ""
            ? conditionOf(range with { Operator = op, Value = value }) : null;
        var (start, end) = (End(0, FilterOperator.GreaterThanOrEqualTo), End(1, FilterOperator.LessThanOrEqualTo));
        return start is null ? end : end is null ? start : both(start, end);
    }

    private static Expression Matching(FilterOperator op, List<object> values, Expression target,
        Func<object, Expression> constantOf) => op switch
    {
        FilterOperator.IsAnyOf => values.Select(value => (Expression)Expression.Equal(target, constantOf(value)))
            .Aggregate(Expression.OrElse),
        FilterOperator.EqualTo => Expression.Equal(target, constantOf(values[0])),
        FilterOperator.NotEqualTo => Expression.Not(Expression.Equal(target, constantOf(values[0]))),
        _ => Compare(op, target, constantOf(values[0])),
    };

    private static string Lowered(object value) => value.ToString()!.ToLower(CultureInfo.CurrentCulture);

    // Both sides go through ToLower, which a database can translate, and null text meets only the negative comparisons.
    private static Expression TextOf(FilterOperator op, Expression member, Expression isNull, string wanted)
    {
        var lowered = Expression.Call(member, typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!);
        Expression Call(string method) => Expression.Call(lowered,
            typeof(string).GetMethod(method, [typeof(string)])!, Expression.Constant(wanted));
        Expression Present(Expression test) => Expression.AndAlso(Expression.Not(isNull), test);
        return op switch
        {
            FilterOperator.Contains => Present(Call(nameof(string.Contains))),
            FilterOperator.DoesNotContain => Expression.OrElse(isNull, Expression.Not(Call(nameof(string.Contains)))),
            FilterOperator.StartsWith => Present(Call(nameof(string.StartsWith))),
            FilterOperator.EndsWith => Present(Call(nameof(string.EndsWith))),
            FilterOperator.NotEqualTo => Expression.OrElse(isNull,
                Expression.NotEqual(lowered, Expression.Constant(wanted))),
            _ => Present(Expression.Equal(lowered, Expression.Constant(wanted))),
        };
    }

    // A date and time is on a day when it's from that day's start up to the next day's, in UTC for one with an offset.
    private static Expression DayOf(FilterOperator op, Expression member, DateOnly day)
    {
        var withOffset = (Nullable.GetUnderlyingType(member.Type) ?? member.Type) == typeof(DateTimeOffset);
        Expression Start(DateOnly date) => Expression.Constant(withOffset
            ? new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            : (object)date.ToDateTime(TimeOnly.MinValue), member.Type);
        var next = day.AddDays(1);
        return op switch
        {
            FilterOperator.EqualTo => Expression.AndAlso(Expression.GreaterThanOrEqual(member, Start(day)),
                Expression.LessThan(member, Start(next))),
            FilterOperator.NotEqualTo => Expression.Not(DayOf(FilterOperator.EqualTo, member, day)),
            FilterOperator.LessThan => Expression.LessThan(member, Start(day)),
            FilterOperator.LessThanOrEqualTo => Expression.LessThan(member, Start(next)),
            FilterOperator.GreaterThan => Expression.GreaterThanOrEqual(member, Start(next)),
            _ => Expression.GreaterThanOrEqual(member, Start(day)),
        };
    }

    private static Expression Compare(FilterOperator op, Expression member, Expression value) => op switch
    {
        FilterOperator.LessThan => Expression.LessThan(member, value),
        FilterOperator.LessThanOrEqualTo => Expression.LessThanOrEqual(member, value),
        FilterOperator.GreaterThan => Expression.GreaterThan(member, value),
        FilterOperator.GreaterThanOrEqualTo => Expression.GreaterThanOrEqual(member, value),
        _ => throw new InvalidOperationException($"A query can't compare a value with {op}."),
    };
}
