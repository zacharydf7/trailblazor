using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbTreeSelect</c> or <c>TbMultiTreeSelect</c>, found by its label. Items are named by their path of
/// texts from a root, such as <c>("North ridge", "Pine Hollow")</c>.</summary>
public sealed class TbTreeSelectDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbTreeSelectDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts)
        : base(find) => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The text the field shows for its value, or null while it shows its placeholder.</summary>
    public string? Text => _find().QuerySelector("[data-part=value]") is { } value
        && !value.ClassList.Contains("tb-select__placeholder") ? value.TextContent.Trim() : null;

    /// <summary>Whether the tree is open.</summary>
    public bool IsOpen => _find().HasAttribute("data-open");

    /// <summary>Opens the tree, as a click on the field does, and the app's <c>OpenChanged</c> runs. An open tree is
    /// left as it is. A disabled or read-only tree select throws, since it has no tree to open.</summary>
    public async Task OpenAsync()
    {
        _ = Panel();
        await SetOpenAsync(true);
    }

    /// <summary>Closes the tree, as pressing Escape does, and the app's <c>OpenChanged</c> runs. A closed tree is left
    /// as it is.</summary>
    public Task CloseAsync() => SetOpenAsync(false);

    /// <summary>Opens the tree as <see cref="OpenAsync"/> does, opens the rows above the item at this path, and chooses
    /// it, as clicking it does. That closes a <c>TbTreeSelect</c>'s tree; a <c>TbMultiTreeSelect</c> toggles the item's
    /// check and stays open.</summary>
    public async Task ChooseAsync(params string[] path)
    {
        await OpenAsync();
        await Tree().SelectAsync(path);
    }

    /// <summary>Opens the tree and the rows above the item at this path, and reads its text and whether it's disabled
    /// and chosen, which in a multi tree select means checked. A tree that was closed is closed again. A disabled or
    /// read-only tree select throws, since it has no tree to read.</summary>
    public async Task<OptionInfo> OptionAsync(params string[] path)
    {
        var open = IsOpen;
        await OpenAsync();
        var tree = Tree();
        await tree.ExpandAsync(path[..^1]);
        var row = tree.Item(path);
        var option = new OptionInfo(path[^1], Choices.IsDisabled(row), Choices.IsChosen(row));
        if (!open)
        {
            await CloseAsync();
        }

        return option;
    }

    /// <summary>Opens the tree, checks the item at this path in a multi tree select, as clicking its box does, unless
    /// it is checked already, and closes the tree again.</summary>
    public async Task CheckAsync(params string[] path) => await SetCheckedAsync(path, true);

    /// <summary>Opens the tree, unchecks the item at this path in a multi tree select, as clicking its box does, unless
    /// it is unchecked already, and closes the tree again.</summary>
    public async Task UncheckAsync(params string[] path) => await SetCheckedAsync(path, false);

    /// <summary>Opens the tree and types this text in its filter box, as the user does, so the tree shows what matches.
    /// The tree stays open, so its items can then be chosen.</summary>
    public async Task FilterAsync(string text)
    {
        await OpenAsync();
        await (Panel().QuerySelector("[data-part=filter]")
            ?? throw new InvalidOperationException("This tree select has no filter box; set Filterable to add one."))
            .InputAsync(new ChangeEventArgs { Value = text });
    }

    /// <summary>Clears the field with its clear button, as a user does. A tree select that isn't <c>Clearable</c>, has
    /// nothing chosen, or is read-only or disabled has no clear button, so this throws, as it does on a static page.
    /// </summary>
    public async Task ClearAsync()
    {
        var clear = _find().Closest(".tb-field")?.QuerySelector("[data-part=clear]") ?? throw new
            InvalidOperationException("The tree select has no clear button; make it Clearable, choose an item first, and "
                + "leave it editable.");
        await clear.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private async Task SetOpenAsync(bool open)
    {
        if (IsOpen == open)
        {
            return;
        }

        var panel = _find().GetAttribute("aria-controls")!;
        var events = _scripts.Attached(() => _scripts.Popover(panel),
            "The tree select's script hasn't attached, as it does once the tree select renders interactively.");
        await _scripts.InvokeAsync(() => events.OnToggle(open));
    }

    private async Task SetCheckedAsync(string[] path, bool check)
    {
        await OpenAsync();
        var tree = Tree();
        await tree.ExpandAsync(path[..^1]);
        // A partly checked row checks everything under it first, so unchecking it takes a second click.
        for (var clicks = 0; tree.Item(path).GetAttribute("aria-checked") != (check ? "true" : "false"); clicks++)
        {
            if (clicks == 2)
            {
                throw new InvalidOperationException($"The row at {string.Join(" > ", path)} can't be checked or "
                    + "unchecked.");
            }

            await tree.CheckAsync(path);
        }

        await CloseAsync();
    }

    // A disabled field's tree can't be used, and a read-only field has none.
    private IElement Panel()
    {
        var trigger = _find();
        return trigger.HasAttribute("disabled") || trigger.GetAttribute("aria-disabled") == "true" ? throw Closed()
            : _findAll($"[id='{trigger.GetAttribute("aria-controls")}']").SingleOrDefault() ?? throw Closed();

        static InvalidOperationException Closed() =>
            new("This tree select is disabled or read-only, so its tree can't be used.");
    }

    private TbTreeDriver Tree() => new(() => Panel().QuerySelector(".tb-tree")
        ?? throw new InvalidOperationException("This tree select's tree isn't there."));
}
