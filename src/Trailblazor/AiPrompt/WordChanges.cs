using System.Text.RegularExpressions;

namespace Trailblazor;

internal enum WordChange
{
    Same,
    Removed,
    Added,
}

// The words an inline AI prompt's suggestion changed, so the original can show what goes and the suggestion what
// comes. Runs of spaces count as words, so the two texts read back whole from their parts.
internal static partial class WordChanges
{
    // Comparing every word of one text with every word of the other takes their product in steps, so past this many
    // steps, everything between the start and end the two texts share is marked changed as a whole.
    private const long MostSteps = 250_000;

    public static IReadOnlyList<(string Text, WordChange Change)> Between(string before, string after)
    {
        var old = Words(before);
        var @new = Words(after);
        var start = 0;
        while (start < old.Length && start < @new.Length && old[start] == @new[start])
        {
            start++;
        }

        var end = 0;
        while (end < old.Length - start && end < @new.Length - start && old[^(end + 1)] == @new[^(end + 1)])
        {
            end++;
        }

        var changes = new List<(string Text, WordChange Change)>();
        Add(changes, old[..start], WordChange.Same);
        var removed = old[start..^end];
        var added = @new[start..^end];
        if ((long)removed.Length * added.Length > MostSteps)
        {
            Add(changes, removed, WordChange.Removed);
            Add(changes, added, WordChange.Added);
        }
        else
        {
            Compare(changes, removed, added);
        }

        Add(changes, old[^end..], WordChange.Same);
        return changes;
    }

    // The longest series of words both texts keep in order, not necessarily side by side, built from the end; any
    // word not in it was removed or added.
    private static void Compare(List<(string Text, WordChange Change)> changes, string[] old, string[] @new)
    {
        var kept = new int[old.Length + 1, @new.Length + 1];
        for (var i = old.Length - 1; i >= 0; i--)
        {
            for (var j = @new.Length - 1; j >= 0; j--)
            {
                kept[i, j] = old[i] == @new[j] ? kept[i + 1, j + 1] + 1 : Math.Max(kept[i + 1, j], kept[i, j + 1]);
            }
        }

        var (at, to) = (0, 0);
        while (at < old.Length || to < @new.Length)
        {
            if (at < old.Length && to < @new.Length && old[at] == @new[to])
            {
                Add(changes, [old[at++]], WordChange.Same);
                to++;
            }
            else if (to == @new.Length || (at < old.Length && kept[at + 1, to] >= kept[at, to + 1]))
            {
                Add(changes, [old[at++]], WordChange.Removed);
            }
            else
            {
                Add(changes, [@new[to++]], WordChange.Added);
            }
        }
    }

    // Joins words onto the last part when it changed the same way, so a sentence rewritten whole is one mark.
    private static void Add(List<(string Text, WordChange Change)> changes, string[] words, WordChange change)
    {
        if (words.Length == 0)
        {
            return;
        }

        var text = string.Concat(words);
        if (changes.Count > 0 && changes[^1].Change == change)
        {
            changes[^1] = (changes[^1].Text + text, change);
        }
        else
        {
            changes.Add((text, change));
        }
    }

    private static string[] Words(string text) => [.. WordPattern().Matches(text).Select(match => match.Value)];

    [GeneratedRegex(@"\s+|\S+")]
    private static partial Regex WordPattern();
}
