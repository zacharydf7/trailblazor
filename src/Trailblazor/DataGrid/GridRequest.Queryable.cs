using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;

namespace Trailblazor;

public sealed partial record GridRequest
{
    internal const string FindsMembers =
        "Finds by reflection the members that the request's column keys name, which trimming may have removed.";

    internal const string MakesGenericMethods =
        "Makes LINQ's generic methods for each member's type at run time, to sort and group by it.";

    /// <summary>The rows that meet the request's <see cref="Filters"/>, <see cref="Search"/> and <see cref="Query"/>,
    /// in the order of its <see cref="Sorts"/> and then of <paramref name="key"/>, so rows that tie keep their places
    /// from one page to the next. It builds the query from expressions an EF Core provider translates to SQL. Each
    /// column key is a key in <paramref name="columns"/> when it's given, or else a path of public properties or
    /// fields from <typeparamref name="T"/>, such as <c>Trail</c> or <c>Shipping.City</c>, the key a
    /// <see cref="TbColumn{TItem, TValue}.Field"/> gives its column. A key it can't find throws an
    /// <see cref="InvalidOperationException"/> that names the column. Without <paramref name="columns"/>, a key can
    /// reach any public member path of <typeparamref name="T"/>, so an API that takes requests from a client should
    /// pass <paramref name="columns"/> or apply the request to a projection that holds only the grid's fields. A
    /// column's <see cref="TbColumnBase{TItem}.SortBy"/>, <see cref="TbColumnBase{TItem}.FilterBy"/> and
    /// <see cref="TbColumnBase{TItem}.GroupBy"/>, and grouping by a formatted column's text, aren't applied: the key
    /// reads its member's own value, so map such a column in <paramref name="columns"/> to the value it needs, such as
    /// a date column grouped by day to <c>hike => hike.Start.Date</c>. Text compares in lower case, and text typed for
    /// a column of another type, such as a time or a <see cref="Guid"/>, is read as that type; a text comparison on
    /// such a column, or on one whose type can't be read from text, throws a <see cref="NotSupportedException"/>. A
    /// date matches a <see cref="DateTime"/> anywhere on that day, or a <see cref="DateTimeOffset"/> anywhere on that
    /// day in UTC. A database reads a path through a missing object, such as <c>Shipping.City</c> without a
    /// <c>Shipping</c>, as null, but rows in memory throw there, unlike with <see cref="QueryGroup.ToExpression{T}"/>.
    /// Only a member that can itself be null is ever empty, so <c>IsEmpty</c> on an <c>int</c> there finds no rows.
    /// The search looks in the <see cref="SearchColumns"/> that hold text. Paging and groups are left to the caller, or
    /// to <see cref="ToResultAsync{T, TKey}"/>.</summary>
    /// <param name="rows">The rows to filter and sort, such as an EF Core <c>DbSet</c>.</param>
    /// <param name="key">The rows' key, such as <c>hike => hike.Id</c>, which is the last sort.</param>
    /// <param name="columns">The member each column key reads, by key. When given, it lists the only keys the
    /// request may name.</param>
    [RequiresUnreferencedCode(FindsMembers)]
    [RequiresDynamicCode(MakesGenericMethods)]
    public IQueryable<T> ApplyTo<T, TKey>(IQueryable<T> rows, Expression<Func<T, TKey>> key,
        IReadOnlyDictionary<string, Expression<Func<T, object?>>>? columns = null)
    {
        var query = new GridQuery<T>(columns);
        return query.Sorted(this, query.Filtered(this, rows), key);
    }

    /// <summary>The <see cref="GridResult{TItem}"/> for this request, from rows such as an EF Core <c>DbSet</c>, for a
    /// <see cref="TbDataGrid{TItem}.DataProvider"/>. It applies the request as <see cref="ApplyTo{T, TKey}"/> does.
    /// Asked for a level of <see cref="Groups"/>, it gives each group's value and count, in the order of their values,
    /// reversed when a sort on the column is descending; asked for a group's rows, it gives them all. Otherwise it
    /// gives the page from <see cref="StartIndex"/> and the count of every row that meets the filters. The delegates
    /// run the queries, so they can be EF Core's async methods: <c>rows => rows.CountAsync(cancel)</c>,
    /// <c>rows => rows.ToListAsync(cancel)</c> and <c>groups => groups.ToListAsync(cancel)</c>. Its column keys work
    /// as <see cref="ApplyTo{T, TKey}"/>'s do: without <paramref name="columns"/>, a key can reach any public member
    /// path of <typeparamref name="T"/>, so an API that takes requests from a client should pass
    /// <paramref name="columns"/> or give it a projection that holds only the grid's fields, and a column's
    /// <see cref="TbColumnBase{TItem}.SortBy"/>, <see cref="TbColumnBase{TItem}.FilterBy"/> and
    /// <see cref="TbColumnBase{TItem}.GroupBy"/>, and grouping by a formatted column's text, aren't applied. It doesn't
    /// work out <see cref="Aggregates"/>; add them to the result with <c>with { Totals = ... }</c>.</summary>
    /// <param name="rows">The rows to give from, such as an EF Core <c>DbSet</c>.</param>
    /// <param name="key">The rows' key, such as <c>hike => hike.Id</c>, which is the last sort.</param>
    /// <param name="countAsync">Counts the rows of a query.</param>
    /// <param name="listAsync">Runs a query for rows.</param>
    /// <param name="listGroupsAsync">Runs a query for groups. Needed only when the request asks for a level of
    /// <see cref="Groups"/>; without it, such a request throws.</param>
    /// <param name="columns">The member each column key reads, by key. When given, it lists the only keys the
    /// request may name.</param>
    [RequiresUnreferencedCode(FindsMembers)]
    [RequiresDynamicCode(MakesGenericMethods)]
    public async Task<GridResult<T>> ToResultAsync<T, TKey>(IQueryable<T> rows, Expression<Func<T, TKey>> key,
        Func<IQueryable<T>, Task<int>> countAsync, Func<IQueryable<T>, Task<List<T>>> listAsync,
        Func<IQueryable<GridGroup>, Task<List<GridGroup>>>? listGroupsAsync = null,
        IReadOnlyDictionary<string, Expression<Func<T, object?>>>? columns = null)
    {
        var query = new GridQuery<T>(columns);
        var filtered = query.InGroup(this, query.Filtered(this, rows));
        if (Group.Count < Groups.Count)
        {
            var column = Groups[Group.Count];
            var listed = listGroupsAsync ?? throw new InvalidOperationException(
                $"The request asks for the groups of the \"{column}\" column; pass listGroupsAsync to list them.");
            var groups = await listed(query.GroupsOf(filtered, column));
            var descending = Sorts.Any(sort => sort.Column == column && sort.Direction == SortDirection.Descending);
            return new([], null)
            {
                Groups = descending ? [.. groups.OrderByDescending(group => group.Value, Comparer<object?>.Default)]
                    : [.. groups.OrderBy(group => group.Value, Comparer<object?>.Default)],
            };
        }

        var total = await countAsync(filtered);
        var page = query.Sorted(this, filtered, key).Skip(StartIndex);
        return new(await listAsync(Count is { } count ? page.Take(count) : page), total);
    }
}
