using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Testing;

/// <summary>A <c>TbTreeSelect</c> or <c>TbMultiTreeSelect</c>, found by its label. Items are named by their path of
/// texts from a root, such as <c>("North ridge", "Pine Hollow")</c>.</summary>
public sealed class TbTreeSelectDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;

    internal TbTreeSelectDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll) : base(find) =>
        (_find, _findAll) = (find, findAll);

    /// <summary>The text the field shows for its value, or null while it shows its placeholder.</summary>
    public string? Text => _find().QuerySelector("[data-part=value]") is { } value
        && !value.ClassList.Contains("tb-select__placeholder") ? value.TextContent.Trim() : null;

    /// <summary>Opens the rows above the item at this path and chooses it, as clicking it does.</summary>
    public async Task ChooseAsync(params string[] path) => await Tree().SelectAsync(path);

    /// <summary>Opens the rows above the item at this path, and reads its text and whether it's disabled and chosen,
    /// which in a multi tree select means checked. A disabled or read-only tree select throws, since it has no tree to
    /// read.</summary>
    public async Task<OptionInfo> OptionAsync(params string[] path)
    {
        var tree = Tree();
        await tree.ExpandAsync(path[..^1]);
        var row = tree.Item(path);
        return new(path[^1], Choices.IsDisabled(row), Choices.IsChosen(row));
    }

    /// <summary>Opens the rows above the item at this path and, unless it is checked already, checks it in a multi
    /// tree select as clicking its box does.</summary>
    public async Task CheckAsync(params string[] path) => await SetCheckedAsync(path, true);

    /// <summary>Opens the rows above the item at this path and, unless it is unchecked already, unchecks it in a
    /// multi tree select as clicking its box does.</summary>
    public async Task UncheckAsync(params string[] path) => await SetCheckedAsync(path, false);

    /// <summary>Types this text in the field's filter box, as the user does, so the tree shows what matches.</summary>
    public async Task FilterAsync(string text) => await (Panel().QuerySelector("[data-part=filter]")
        ?? throw new InvalidOperationException("This tree select has no filter box; set Filterable to add one."))
        .InputAsync(new ChangeEventArgs { Value = text });

    private async Task SetCheckedAsync(string[] path, bool check)
    {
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
