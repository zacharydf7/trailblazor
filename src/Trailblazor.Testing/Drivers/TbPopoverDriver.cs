using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbPopover</c>, found by its trigger's name, or by its panel's name when it has no trigger.</summary>
public sealed class TbPopoverDriver
{
    private readonly string _name;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbPopoverDriver(string name, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts) =>
        (_name, _findAll, _scripts) = (name, findAll, scripts);

    /// <summary>The popover, around its trigger and panel.</summary>
    public IElement Element => Find(refuseDisabled: false).Panel.Closest(".tb-popover")!;

    /// <summary>Opens the popover, as clicking its trigger does, and returns its panel. bUnit's markup holds the panel
    /// whether it's open or not, so this tells a bound <c>Open</c> and the popover's telemetry that it opened. A
    /// disabled trigger throws, since a user can't open it, and so does a popover without a trigger, which the app
    /// opens.</summary>
    public async Task<IElement> OpenAsync()
    {
        await ToggleAsync(open: true);
        return Panel;
    }

    /// <summary>The popover's panel, open or not, to read what it holds without opening it. The panel renders while
    /// closed, so this reads what the markup holds, not what a user sees.</summary>
    public IElement Panel => Find(refuseDisabled: false).Panel;

    /// <summary>Closes the popover, as Escape does, which tells a bound <c>Open</c> that it closed.</summary>
    public Task CloseAsync() => ToggleAsync(open: false);

    private async Task ToggleAsync(bool open)
    {
        var (trigger, panel) = Find(refuseDisabled: open);
        if (trigger is null && open)
        {
            throw new InvalidOperationException($"The popover \"{_name}\" has no trigger, so open it as the app does, "
                + "then read its Panel.");
        }

        // A popover that attaches on first use does so when its trigger is first focused.
        if (trigger?.HasAttribute("data-attach-on-use") == true)
        {
            await trigger.FocusAsync(new FocusEventArgs());
        }

        if (panel.HasAttribute("data-reports-toggles"))
        {
            var events = _scripts.Attached(() => _scripts.Popover(panel.Id!),
                "The popover's script hasn't attached, as it does once the popover renders interactively.");
            await _scripts.InvokeAsync(() => events.OnToggle(open));
        }
    }

    // A popover without a trigger, such as one opened beside an anchor, goes by its panel's name.
    private (IElement? Trigger, IElement Panel) Find(bool refuseDisabled)
    {
        var panels = _findAll(".tb-popover > [data-part=panel]").Where(panel => Choices.NameOf(panel) == _name
            && !panel.ParentElement!.QuerySelectorAll("[aria-controls]")
                .Any(control => control.GetAttribute("aria-controls") == panel.Id)).ToList();
        if (panels.Count == 1)
        {
            return (null, panels[0]);
        }

        var trigger = PopoverTriggers.Find(_findAll, _name, "popover", refuseDisabled);
        return (trigger, _findAll($"[id='{trigger.GetAttribute("aria-controls")}']").Single());
    }
}
