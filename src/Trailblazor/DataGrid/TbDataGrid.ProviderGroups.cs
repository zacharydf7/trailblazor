using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor;

// A provider groups the rows itself, a level at a time: the grid asks for the top-level groups, then for an open
// group's inner groups or, innermost, its rows. Its groups start closed, since their rows aren't loaded until they
// open.
public partial class TbDataGrid<TItem>
{
    // Starts what is loaded when a provider's groups are.
    private const string GroupsLoad = "groups|";

    private List<GridGroup> _topGroups = [];
    private readonly Dictionary<GroupKey, GroupContents> _groupContents = [];
    private readonly HashSet<GroupKey> _openGroups = [];
    private readonly Dictionary<GroupKey, CancellationTokenSource> _groupLoads = [];

    // True while the open groups load again, when the lines don't yet tell how many pages there are.
    private bool _reloadsGroups;

    // Old contents stay in view until the group has loaded again.
    private sealed record GroupContents(List<GridGroup> Groups, List<TItem> Rows, bool Old = false);

    private bool ProvidesGroups => DataProvider is not null && AppliedGroups.Any();

    // A virtualized grid's groups load as a paged grid's do, and Virtualize draws the headings and open groups' rows
    // from memory. Until the columns arrive, the grid can't tell whether its Groups apply, so it waits as if they do.
    private bool VirtualizesGroups => Virtualize && DataProvider is not null
        && (ProvidesGroups || _groups.Count > 0 && _columns.Count == 0);

    private async Task ShowVirtualGroupsAsync(bool force)
    {
        if (ProvidesGroups)
        {
            await LoadGroupsAsync(force);
            return;
        }

        _loading = true;
        _showForColumns = RendererInfo.IsInteractive;
    }

    private GridRequest GroupRequest(GroupKey? key) => new(0, null, [.. _sorts])
    {
        Filters = [.. _filters],
        Search = SearchOrNull,
        SearchColumns = SearchedKeys,
        Query = _query,
        Aggregates = Aggregates,
        Groups = [.. AppliedGroups.Select(column => column.Key)],
        Group = PathOf(key),
    };

    private static List<object?> PathOf(GroupKey? key)
    {
        List<object?> path = [];
        for (var at = key; at is not null; at = at.Outer)
        {
            path.Insert(0, at.Value);
        }

        return path;
    }

    private void ShowProviderGroups()
    {
        var groups = AppliedGroups.ToList();
        List<GridLine> lines = [];
        void Add(List<GridGroup> level, int depth, GroupKey? outer)
        {
            var column = groups[depth];
            foreach (var group in level)
            {
                var key = new GroupKey(outer, column.Key, group.Value);
                var open = _openGroups.Contains(key);
                var heading = new GroupHeading(key, depth + 1, column.Heading, column.TextOf(group.Value), group.Count,
                    open, _groupLoads.ContainsKey(key), group.Totals, group.Value);
                lines.Add(new(default!, lines.Count, heading));
                if (!open || !_groupContents.TryGetValue(key, out var contents))
                {
                    continue;
                }

                if (depth + 1 < groups.Count)
                {
                    Add(contents.Groups, depth + 1, key);
                }
                else
                {
                    lines.AddRange(contents.Rows.Select(row => new GridLine(row, lines.Count)));
                }

                if (GroupTotals && HasTotals)
                {
                    lines.Add(new(default!, lines.Count, Totals: new(heading, group.Totals)));
                }
            }
        }

        if (groups.Count > 0)
        {
            Add(_topGroups, 0, null);
        }

        _matched = _topGroups.Sum(group => group.Count);
        _total = lines.Count;
        var page = Math.Min(_page, PageCount);
        if (!_reloadsGroups)
        {
            _page = page;
        }

        ShowLines(_pageSize is { } size ? [.. lines.Skip((page - 1) * size).Take(size)] : lines);
    }

    // The top-level groups load again as the sorts, filters or groups change, and the groups that were open load again
    // after them, outer ones first, so each inner one finds its outer group's list.
    private async Task LoadGroupsAsync(bool force)
    {
        var request = GroupRequest(null);
        _aggregatesAsked = AggregatesKey;
        var asked = $"{GroupsLoad}{string.Join(",", request.Groups)}|{string.Join(",", _sorts)}|{FiltersKey}|"
            + AggregatesKey;
        if (!force && asked == _loaded)
        {
            // Until the first groups arrive, there are no lines to count pages by, so the page is left alone.
            if (_topGroups.Count > 0)
            {
                ShowProviderGroups();
            }

            return;
        }

        _loaded = asked;
        _load?.Cancel();
        var load = _load = new CancellationTokenSource();
        _loading = true;
        _failed = false;
        GridResult<TItem>? result = null;
        var call = Telemetry.StartCall(TelemetryName, "load");
        try
        {
            result = await DataProvider!(request, load.Token);
            call?.Finish(load.IsCancellationRequested ? "canceled" : "succeeded", result.Groups.Count);
        }
        catch (Exception) when (load.IsCancellationRequested)
        {
            call?.Finish("canceled");
            return;
        }
        catch (Exception exception)
        {
            call?.Finish("failed", failure: exception);
            ForgetGroupContents();
            _topGroups = [];
            await ShowLoadFailedAsync(exception);
        }
        finally
        {
            if (_load == load)
            {
                _loading = false;
            }
        }

        if (result is null || load.IsCancellationRequested)
        {
            return;
        }

        KeepShownContents();
        _topGroups = [.. result.Groups];
        _totals = new(result.Totals);
        // The groups are counted as they show, not by a provider's count of rows.
        _uncounted = false;
        _reloadsGroups = true;
        foreach (var key in _openGroups.OrderBy(DepthOf).ToList())
        {
            await LoadGroupAsync(key);
            if (load.IsCancellationRequested)
            {
                return;
            }
        }

        _reloadsGroups = false;
        await ShowGroupsAsync();
        if (_total == 0)
        {
            Announcer.Polite(EmptyLabel);
        }
    }

    private static int DepthOf(GroupKey key) => key.Outer is null ? 1 : DepthOf(key.Outer) + 1;

    // A group's contents load when it opens. Closing it cancels them, and a failed load closes it again, so opening it
    // tries again. A group the rows no longer hold, as after a filter, closes.
    private async Task LoadGroupAsync(GroupKey key)
    {
        if (_disposed || _groupContents.TryGetValue(key, out var shown) && !shown.Old || _groupLoads.ContainsKey(key)
            || !_openGroups.Contains(key))
        {
            return;
        }

        var listed = key.Outer is null ? _topGroups
            : _groupContents.TryGetValue(key.Outer, out var outer) ? outer.Groups : null;
        if (listed?.Exists(group => Equals(group.Value, key.Value)) != true)
        {
            _openGroups.Remove(key);
            _groupContents.Remove(key);
            return;
        }

        using var cancel = new CancellationTokenSource();
        _groupLoads[key] = cancel;
        ShowProviderGroups();
        StateHasChanged();
        var call = Telemetry.StartCall(TelemetryName, "load");
        try
        {
            var result = await DataProvider!(GroupRequest(key), cancel.Token);
            if (!cancel.IsCancellationRequested)
            {
                HashSet<object> rowKeys = [.. result.Items.Select(KeyOf)];
                // A row that moved here leaves the group it was in, if that one is yet to load again.
                foreach (var old in _groupContents.Values.Where(contents => contents.Old))
                {
                    old.Rows.RemoveAll(row => rowKeys.Contains(KeyOf(row)));
                }

                CloseGroupsWith(rowKeys, onlyHidden: true);
                _groupContents[key] = new([.. result.Groups], [.. result.Items]);
                ThrowIfGroupsShareARow();
            }

            call?.Finish(cancel.IsCancellationRequested ? "canceled" : "succeeded",
                result.Groups.Count + result.Items.Count);
        }
        catch (Exception) when (cancel.IsCancellationRequested)
        {
            call?.Finish("canceled");
        }
        catch (Exception exception)
        {
            call?.Finish("failed", failure: exception);
            if (exception is RepeatedKeyException clash)
            {
                CloseGroupsWith([clash.Key]);
            }

            _openGroups.Remove(key);
            _groupContents.Remove(key);
            Announcer.Polite(LoadFailedLabel);
            Telemetry.Failed(TelemetryName, AriaLabel, "load", exception);
            await OnLoadFailed.InvokeAsync(exception);
        }
        finally
        {
            // A canceled load was let go when it was canceled, and a new one may have taken its place.
            if (_groupLoads.TryGetValue(key, out var current) && current == cancel)
            {
                _groupLoads.Remove(key);
            }
        }

        // Whatever canceled the load has drawn the groups since.
        if (!_disposed && !cancel.IsCancellationRequested)
        {
            await ShowGroupsAsync();
            StateHasChanged();
        }
    }

    // Groups load at different times, so a row that moved in between can be in two.
    private void ThrowIfGroupsShareARow()
    {
        if (_groupContents.Values.SelectMany(contents => contents.Rows).GroupBy(KeyOf)
            .FirstOrDefault(rows => rows.Count() > 1) is { } clash)
        {
            throw SameKey(clash.Key, clash.First(), clash.ElementAt(1), "If both are the same row, it moved from one "
                + "group to another between their loads, and opening the groups again shows where it is. Otherwise, "
                + $"give the grid a {nameof(KeySelector)} that gives each item a different key, such as its id.");
        }
    }

    // Closes the groups that hold any of the rows, or only those that aren't on screen, to load their rows again when
    // they next open.
    private void CloseGroupsWith(HashSet<object> rowKeys, bool onlyHidden = false)
    {
        foreach (var group in _groupContents.Where(group => !(onlyHidden && IsShown(group.Key))
            && group.Value.Rows.Exists(row => rowKeys.Contains(KeyOf(row)))).Select(group => group.Key).ToList())
        {
            _groupContents.Remove(group);
            _openGroups.Remove(group);
        }
    }

    private bool IsShown(GroupKey group) => _openGroups.Contains(group) && (group.Outer is null || IsShown(group.Outer));

    private async Task ToggleGroupAsync(GroupKey key, MouseEventArgs args)
    {
        if (!ProvidesGroups)
        {
            Telemetry.Clicked(TelemetryName, args, IsGroupOpen(key) ? "collapse" : "expand");
            FlipGroup(key);
            Arrange(force: true);
            return;
        }

        var open = _openGroups.Add(key);
        Telemetry.Clicked(TelemetryName, args, open ? "expand" : "collapse");
        if (!open)
        {
            _openGroups.Remove(key);
            if (_groupLoads.Remove(key, out var loading))
            {
                loading.Cancel();
            }
        }

        ShowProviderGroups();
        if (open)
        {
            await LoadGroupAsync(key);
        }
    }

    // Open groups keep their old contents while they load again, so the page and the scroll stay where they are.
    private void KeepShownContents()
    {
        CancelGroupLoads();
        foreach (var (key, contents) in _groupContents.ToList())
        {
            if (IsShown(key))
            {
                _groupContents[key] = contents with { Old = true };
            }
            else
            {
                _groupContents.Remove(key);
            }
        }
    }

    private void ForgetGroupContents()
    {
        CancelGroupLoads();
        _groupContents.Clear();
    }

    private void CancelGroupLoads()
    {
        foreach (var loading in _groupLoads.Values)
        {
            loading.Cancel();
        }

        _groupLoads.Clear();
    }
}
