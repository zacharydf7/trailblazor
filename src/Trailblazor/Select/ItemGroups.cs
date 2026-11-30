namespace Trailblazor;

// What a list's ItemGroup does to its items: each group's items are shown together, under one heading, in the order
// the groups first appear.
internal static class ItemGroups
{
    // The items with each group's together, keeping their order within it. Items with no group are a group too.
    public static List<T> Order<T>(IEnumerable<T> items, Func<T, string?> group) =>
        [.. items.GroupBy(group).SelectMany(each => each)];

    // Each run of neighboring items in the same group, with that group's name, or null for items with none.
    public static IEnumerable<(string? Group, List<T> Items)> Runs<T>(IEnumerable<T> items, Func<T, string?> group)
    {
        List<T>? run = null;
        string? name = null;
        foreach (var item in items)
        {
            var next = group(item);
            if (run is not null && next != name)
            {
                yield return (name, run);
                run = null;
            }

            run ??= [];
            name = next;
            run.Add(item);
        }

        if (run is not null)
        {
            yield return (name, run);
        }
    }
}
