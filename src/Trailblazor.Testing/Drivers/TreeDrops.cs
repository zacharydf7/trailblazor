using System.Globalization;
using AngleSharp.Dom;

namespace Trailblazor.Testing;

// Where a drag onto a row of a tree view or a tree grid drops, as their scripts work it out: the row's top edge,
// middle or bottom edge, split among the row's own places, or the tree's when the row lists none. Below an open row it
// goes above the first child, or into the row when that child doesn't allow Before. Null when there's no drop.
internal static class TreeDrops
{
    public static (IElement Row, TreeMovePosition Position)? Place(List<IElement> rows, IElement onto,
        TreeMovePosition gesture, string? treePlaces)
    {
        var places = PlacesOf(onto, treePlaces);
        if (places.Length == 0)
        {
            return null;
        }

        var at = gesture switch
        {
            TreeMovePosition.Before => 0.1,
            TreeMovePosition.After => 0.9,
            _ => 0.5,
        };
        var edge = places.Contains("inside") ? 0.25 : 0.5;
        var position = places.Contains("before") && at < edge ? TreeMovePosition.Before
            : places.Contains("after") && at >= 1 - edge ? TreeMovePosition.After
            : places.Contains("inside") ? TreeMovePosition.Inside
            : places.Contains("before") ? TreeMovePosition.Before : TreeMovePosition.After;
        var next = rows.ElementAtOrDefault(rows.IndexOf(onto) + 1);
        if (position != TreeMovePosition.After || onto.GetAttribute("aria-expanded") != "true" || next is null
            || Level(next) <= Level(onto))
        {
            return (onto, position);
        }

        return PlacesOf(next, treePlaces).Contains("before") ? (next, TreeMovePosition.Before)
            : places.Contains("inside") ? (onto, TreeMovePosition.Inside) : null;
    }

    // A drop on the bottom edge of the last row of an open row's branch, under the open row's indent, goes after the
    // open row when the last row takes an After drop and the open row allows one.
    public static (IElement Row, TreeMovePosition Position)? AfterBranch(List<IElement> rows, IElement onto,
        string? treePlaces)
    {
        var last = BranchEnd(rows, onto);
        var drop = Place(rows, last, TreeMovePosition.After, treePlaces);
        return last == onto || drop?.Position != TreeMovePosition.After
            || !PlacesOf(onto, treePlaces).Contains("after") ? drop : (onto, TreeMovePosition.After);
    }

    // The last row of the row's branch, or the row itself when no rows show inside it.
    public static IElement BranchEnd(List<IElement> rows, IElement row)
    {
        var last = rows.IndexOf(row);
        while (last + 1 < rows.Count && Level(rows[last + 1]) > Level(row))
        {
            last++;
        }

        return rows[last];
    }

    private static string[] PlacesOf(IElement row, string? treePlaces) =>
        (row.GetAttribute("data-move-positions") ?? treePlaces ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static int Level(IElement row) => int.Parse(row.GetAttribute("aria-level")!, CultureInfo.InvariantCulture);
}
