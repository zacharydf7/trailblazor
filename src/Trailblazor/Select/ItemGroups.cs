namespace Trailblazor;

// What a list's ItemGroup does to its items: each group's items are shown together, under one heading, in the order
// the groups first appear.
internal static class ItemGroups
{
    // The items reordered so each group's items are together, in their original order. Items with no group are a group
    // too.
    public static List<T> Order<T>(IEnumerable<T> items, Func<T, string?> group) =>
        [.. items.GroupBy(group).SelectMany(each => each)];
}
