namespace Trailblazor;

// What a flat list's CanMove says about the places an item's handle menu offers, asked as the menu opens, so the
// refused moves turn off when it draws again. The answers are dropped as it closes, so the next opening starts afresh
// and a late answer is ignored.
internal sealed class MoveMenuChecks
{
    // The item whose menu last opened, by its key, and the places refused to it, null until all of them are answered.
    private object? _key;
    private HashSet<int>? _refused;
    private int _openings;

    public bool Refuses(object key, int to) => Equals(_key, key) && _refused?.Contains(to) == true;

    // check is asked about the places Move up, Move down, Move to start and Move to end take the item at index, one at
    // a time, since an app's CanMove may not allow overlapping calls, so an opening that's closed or replaced stops.
    public async Task OpenChangedAsync(object key, int index, int count, bool open, Func<int, Task<MoveCheck>> check)
    {
        if (!open)
        {
            if (Equals(_key, key))
            {
                _key = null;
            }

            return;
        }

        (_key, _refused) = (key, null);
        var opening = ++_openings;
        var refused = new HashSet<int>();
        foreach (var to in new[] { index - 1, index + 1, 0, count - 1 }.Distinct())
        {
            var allowed = (await check(to)).Allowed;
            if (opening != _openings || !Equals(_key, key))
            {
                return;
            }

            if (!allowed)
            {
                refused.Add(to);
            }
        }

        _refused = refused;
    }
}
