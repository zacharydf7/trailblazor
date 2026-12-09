using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbNavMenu</c>, found by its navigation landmark's name.</summary>
public sealed class TbNavMenuDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbNavMenuDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The menu's list.</summary>
    public IElement Element => _find();

    /// <summary>The text of the link marked as the current page, or null when none is. A link stays current on the
    /// pages under its address, so when several are current, it's the one with the longest address.</summary>
    public string? Current => _find().QuerySelectorAll("[data-part=link][aria-current=page]")
        .MaxBy(link => link.GetAttribute("href")!.Length)?.QuerySelector(":scope > [data-part=label]") is { } label
            ? Choices.NameOf(label) : null;

    /// <summary>Follows the link with this text, through the groups named before it, as in
    /// <c>FollowAsync("Settings", "Profile")</c>. Each closed group opens as clicking it does, then the link's click
    /// runs and the test's <c>NavigationManager</c> goes to its address, unless it opens a new tab. Throws for a link
    /// in a closed group the path doesn't name, a closed group on a static page, which can't open, or a disabled link
    /// or group.</summary>
    public async Task FollowAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        await OpenAsync(path[..^1]);
        var link = Only(Within(path[..^1]), "[data-part=link]", path[^1], "links");
        if (link.Closest("[data-part=group-items][hidden]") is not null)
        {
            throw InClosedGroup(path[^1]);
        }

        if (link.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException($"The link \"{path[^1]}\" is disabled.");
        }

        await link.ClickAsync(new MouseEventArgs { Detail = 1 });
        _scripts.Follow(link);
    }

    /// <summary>Whether the group at the end of this path is open, as in <c>IsExpanded("Settings", "Advanced")</c>.
    /// The groups before it are left as they are.</summary>
    public bool IsExpanded(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        return Only(Within(path[..^1]), "[data-part=group-toggle]", path[^1], "groups")
            .GetAttribute("aria-expanded") == "true";
    }

    /// <summary>Opens each closed group on this path, as in <c>ExpandAsync("Settings", "Advanced")</c>. Each opens as
    /// clicking it does, and the app's <c>ExpandedChanged</c> runs. Throws for a group in a closed group the path
    /// doesn't name, a closed group on a static page, or a disabled group.</summary>
    public async Task ExpandAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        await OpenAsync(path);
    }

    /// <summary>Closes the group at the end of this path, if it's open, as clicking it does, and the app's
    /// <c>ExpandedChanged</c> runs. The groups before it open first, as <c>ExpandAsync</c> opens them. Throws for a
    /// group in a closed group the path doesn't name, or on a static page for a group it would have to open or close.
    /// </summary>
    public async Task CollapseAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        await OpenAsync(path[..^1]);
        var toggle = VisibleToggle(path);
        if (toggle.GetAttribute("aria-expanded") == "true")
        {
            await ToggleAsync(toggle, path[^1], false);
        }
    }

    private static InvalidOperationException InClosedGroup(string item) => new($"\"{item}\" is in a closed group; "
        + "name the groups that contain it earlier in the path.");

    private async Task OpenAsync(string[] groups)
    {
        for (var depth = 1; depth <= groups.Length; depth++)
        {
            var toggle = VisibleToggle(groups[..depth]);
            if (toggle.GetAttribute("aria-expanded") != "true")
            {
                await ToggleAsync(toggle, groups[depth - 1], true);
            }
        }
    }

    // The button of the group at the end of the path, which mustn't be in a closed group the path doesn't name.
    private IElement VisibleToggle(string[] path)
    {
        var toggle = Only(Within(path[..^1]), "[data-part=group-toggle]", path[^1], "groups");
        return toggle.Closest("[data-part=group-items][hidden]") is null ? toggle : throw InClosedGroup(path[^1]);
    }

    private async Task ToggleAsync(IElement toggle, string group, bool expanded)
    {
        if (toggle.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException($"The group \"{group}\" is disabled.");
        }

        if (_find().HasAttribute("data-static"))
        {
            throw new InvalidOperationException($"On a static page the group \"{group}\" doesn't "
                + $"{(expanded ? "open" : "close")}; render the page interactively to use it.");
        }

        // In a row, the browser opens and closes a group's popup and the popover script reports it; bUnit has neither,
        // so this reports it the same way.
        if (toggle.HasAttribute("popovertarget"))
        {
            var events = RowGroup(toggle);
            if (expanded)
            {
                // Opening one popup closes the one open before, as the browser does.
                foreach (var open in _find().QuerySelectorAll("[popovertarget][aria-expanded=true]"))
                {
                    var before = RowGroup(open);
                    await _scripts.InvokeAsync(() => before.OnToggle(false));
                }
            }

            await _scripts.InvokeAsync(() => events.OnToggle(expanded));
            return;
        }

        await toggle.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // The events the popover script calls back as a row's group opens and closes.
    private PopoverEvents RowGroup(IElement toggle) => _scripts.Attached(
        () => _scripts.Popover(toggle.GetAttribute("aria-controls")!),
        "The nav menu's popup script hasn't attached, as it does once the menu renders interactively.");

    // The menu, or the links of the group the path ends at. Found again for each step, since opening a group renders
    // new markup.
    private IElement Within(string[] groups)
    {
        var within = _find();
        foreach (var group in groups)
        {
            within = Only(within, "[data-part=group-toggle]", group, "groups").ParentElement!
                .QuerySelector(":scope > [data-part=group-items]")!;
        }

        return within;
    }

    // A match at this level wins over same-labeled ones in nested groups, so a label repeated deeper doesn't hide it.
    private static IElement Only(IElement within, string selector, string text, string kind)
    {
        var found = within.QuerySelectorAll(selector)
            .Where(part => Choices.NameOf(part.QuerySelector("[data-part=label]")!) == text).ToList();
        var own = found.Where(part => part.Closest("ul") == within).ToList();
        found = own.Count > 0 ? own : found;
        return found.Count == 1 ? found[0] : throw new InvalidOperationException(found.Count == 0
            ? $"The nav menu has no {kind[..^1]} that reads \"{text}\"." : $"{found.Count} {kind} read \"{text}\".");
    }
}
