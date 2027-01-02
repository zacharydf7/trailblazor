using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>A form field that opens a tree of checkboxes under it for choosing several items from a hierarchy, such as
/// regions or folders, with an optional filter. The tree stays open while the user checks items.</summary>
public class TbMultiTreeSelect<TItem, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TKey>
    : TbTreeSelectBase<TItem, TKey, IReadOnlyList<TKey>> where TKey : notnull
{
    /// <summary>Checking an item checks the items inside it, and a parent shows whether all, some or none of them are
    /// checked. Defaults to true.</summary>
    [Parameter]
    public bool CascadeChecks { get; set; } = true;

    /// <summary>How many checked items the field names before it counts the rest, as in "Pine Hollow, Cedar Flats,
    /// Fern Gully, 4 more", which keeps the field and its accessible name short. Null names them all. Defaults to 3.
    /// </summary>
    [Parameter]
    public int? MaxShown { get; set; } = 3;

    /// <summary>The most items the user can choose: null, the default, sets no limit; set 1 or more. An item whose
    /// check would choose more, counting the items a cascading check brings with it, is disabled until another is
    /// unchecked, and reaching the limit is read out. A heading checked before its items load is unchecked again if
    /// they don't fit. Items a <see cref="TbSmartPaste"/> fills past the limit are left
    /// out. A value the app sets isn't held to it, so check the limit on the server too.</summary>
    [Parameter]
    public int? MaxSelected { get; set; }

    private protected override Func<TItem, bool>? TreeItemDisabled => MaxSelected is null ? ItemDisabled
        : item => ItemDisabled?.Invoke(item) == true || WouldPassLimit(item);

    private object? _limitFor;
    private HashSet<TKey> _limitKeys = [];
    private int _room;
    private int _parents;
    private readonly Dictionary<TKey, bool> _passes = [];

    // What the limit is judged against: the checked keys, the limit and the items loaded so far.
    private object LimitState => (CheckedKeys, MaxSelected, ByKey());

    // Checking an item can bring the items inside it and the parents above it, so the whole check is tried, once per
    // item for each LimitState, and only when the most it could bring doesn't fit the room left.
    private bool WouldPassLimit(TItem item)
    {
        var items = ByKey();
        if (!Equals(_limitFor, LimitState))
        {
            // The tree shows a parent checked once all its items are, though a value from outside leaves its key out.
            _limitKeys = [.. CheckedKeys];
            Cascade(_limitKeys, []);
            _room = MaxSelected!.Value - ValueOf(_limitKeys, items).Count;
            _parents = Known().Count(known => Inside(known).Any());
            _passes.Clear();
            _limitFor = LimitState;
        }

        var key = KeyOf(item);
        if (!_passes.TryGetValue(key, out var passes))
        {
            var most = CascadeChecks ? 1 + Walk(Inside(item)).Count() + _parents : 1;
            passes = !_limitKeys.Contains(key) && most > _room
                && ValueOf(WithChecked(_limitKeys, item), items).Count > MaxSelected;
            _passes[key] = passes;
        }

        return passes;
    }

    private protected override string? ValueText
    {
        get
        {
            if (Value is not { Count: > 0 } value)
            {
                return null;
            }

            var items = ByKey();
            var shown = value.Take(MaxShown ?? value.Count).Select(key => TextOf(key, items)).ToList();
            if (shown.Count < value.Count)
            {
                shown.Add(string.Format(CultureInfo.CurrentCulture, Labels.More ?? Localizer[TbStrings.TreeSelectMore],
                    value.Count - shown.Count));
            }

            return string.Join(", ", shown);
        }
    }

    // Like a reset, a clear forgets headings checked without changing the value.
    private protected override Task ClearValueAsync()
    {
        (_treeKeys, _treeValue) = ([], null);
        return SetValueAsync([]);
    }

    private protected override bool ChecksRows => true;

    private protected override IReadOnlyCollection<TKey> SelectedKeys => [];

    // The tree's checked keys, including headings ItemSelectable keeps out of the value, and the value they produced.
    // While Value is still that same list, the tree keeps these keys, so a heading stays checked and reaches items
    // that load later.
    private IReadOnlyCollection<TKey> _treeKeys = [];
    private IReadOnlyList<TKey>? _treeValue;

    private protected override IReadOnlyCollection<TKey> CheckedKeys =>
        ReferenceEquals(Value, _treeValue) ? _treeKeys : Value ?? [];

    private protected override bool CascadesChecks => CascadeChecks;

    private object? _rowsDrawnFor;

    // The tree reads TreeItemDisabled again only when told, and each check changes which items pass the limit.
    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender)
    {
        base.OnAfterRender(firstRender);
        if (MaxSelected is not null && Tree is { } tree && !Equals(_rowsDrawnFor, LimitState))
        {
            _rowsDrawnFor = LimitState;
            tree.RenderRows();
        }
    }

    // Items that load can push a parent above them past the limit, and a load alone doesn't render the select.
    private protected override void OnChildrenLoaded()
    {
        if (MaxSelected is not null)
        {
            StateHasChanged();
        }
    }

    // A heading checked without changing the value would otherwise stay checked through a form's reset.
    private protected override Task OnResetAsync()
    {
        (_treeKeys, _treeValue) = ([], null);
        return base.OnResetAsync();
    }

    private protected override bool PastesSeveral => true;

    // Smart paste starts from the tree's checked keys and leaves them for the tree, as a check does, so a heading
    // checked before its items loaded stays checked.
    private protected override IReadOnlyList<TKey> ChoosePasted(IReadOnlyList<object?> named,
        IReadOnlyList<object?> offered)
    {
        var items = ByKey();
        var keys = OptionValues.Pasted<TKey>(null, [.. CheckedKeys], [], offered).ToHashSet();
        Cascade(keys, []);
        foreach (var key in named.Cast<TKey>())
        {
            // Each named item is checked as a click would check it, and one that would pass the limit is left out.
            var next = WithChecked(keys, items[key]);
            if (MaxSelected is null || ValueOf(next, items).Count <= MaxSelected)
            {
                keys = next;
            }
        }

        var value = ValueOf(keys, items);
        (_treeKeys, _treeValue) = (keys, value);
        return value;
    }

    private HashSet<TKey> WithChecked(IEnumerable<TKey> keys, TItem item)
    {
        HashSet<TKey> next = [.. keys, KeyOf(item)];
        Cascade(next, [item]);
        return next;
    }

    // With cascading checks, as the tree checks: each item checked brings the enabled items inside it, and a parent is
    // checked only while every item inside it is.
    private void Cascade(HashSet<TKey> keys, IEnumerable<TItem> checkedItems)
    {
        if (!CascadeChecks)
        {
            return;
        }

        foreach (var item in checkedItems)
        {
            keys.UnionWith(Walk(Inside(item)).Where(inside => ItemDisabled?.Invoke(inside) != true).Select(KeyOf));
        }

        HashSet<TKey> seen = [.. Items.Select(KeyOf)];
        foreach (var item in Items)
        {
            InStep(item);
        }

        bool InStep(TItem item)
        {
            List<TItem> inside = [.. Inside(item).Where(child => seen.Add(KeyOf(child)))];
            if (inside.Count == 0)
            {
                return keys.Contains(KeyOf(item));
            }

            // ToList visits every item inside, even past an unchecked one, so parents deeper down are in step too.
            var all = inside.Select(InStep).ToList().All(isChecked => isChecked);
            if (all)
            {
                keys.Add(KeyOf(item));
            }
            else
            {
                keys.Remove(KeyOf(item));
            }

            return all;
        }
    }

    // The value for the tree's checked keys: those of the items in the tree, in its order, then keys whose items haven't
    // loaded or are gone. When ItemSelectable leaves out a heading, its key isn't part of the value.
    private IReadOnlyList<TKey> ValueOf(IReadOnlyCollection<TKey> keys, OrderedDictionary<TKey, TItem> items)
    {
        var chosen = keys.ToHashSet();
        var known = items.Where(pair => chosen.Contains(pair.Key) && ItemSelectable?.Invoke(pair.Value) != false);
        return [.. known.Select(pair => pair.Key), .. keys.Where(key => !items.ContainsKey(key)
            && !(_loaded.TryGetValue(key, out var gone) && ItemSelectable?.Invoke(gone) == false))];
    }

    // Checked in any order, the same keys are the same value.
    private protected override bool SameValue(IReadOnlyList<TKey>? value, IReadOnlyList<TKey>? other) =>
        SameItems(value, other, null);

    // When ItemSelectable leaves out a heading, its checkbox still checks the rows inside it.
    private protected override async Task CheckedAsync(IReadOnlyCollection<TKey> keys)
    {
        var items = ByKey();
        var value = ValueOf(keys, items);
        var before = Value?.Count ?? 0;
        // The items that load inside a checked heading are all checked, which can pass the limit: the heading is
        // unchecked instead.
        var refused = MaxSelected is int limit && value.Count > limit && before <= limit;
        if (refused)
        {
            HashSet<TKey> kept = [.. CheckedKeys];
            Cascade(kept, []);
            (keys, value) = (kept, ValueOf(kept, items));
        }

        // Checking a heading whose items haven't loaded changes the tree's keys but not the value.
        if (SameValue(value, Value ?? []))
        {
            value = Value!;
        }

        (_treeKeys, _treeValue) = (keys, value);
        var reached = refused || (MaxSelected is int most && value.Count >= most && before < most);
        await SetValueAsync(value);
        StateHasChanged();
        if (reached)
        {
            Announcer.Polite(string.Format(CultureInfo.CurrentCulture,
                Labels.LimitReached ?? Localizer.Plural(TbStrings.MultiSelectLimitReached, MaxSelected!.Value),
                MaxSelected));
        }
    }
}
