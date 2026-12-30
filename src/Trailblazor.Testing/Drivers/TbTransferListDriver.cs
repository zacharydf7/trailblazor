using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbTransferList</c>, found by its label.</summary>
public sealed class TbTransferListDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbTransferListDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The chosen items' text, in order.</summary>
    public IReadOnlyList<string> Chosen => new TbListBoxDriver(() => List("chosen")).Options;

    /// <summary>Marks the available items with this text, and no others, and moves them to the chosen list with its
    /// button. Throws when the transfer list is read-only.</summary>
    public async Task MoveAsync(params string[] items) => await MoveAsync("available", "move-chosen", items);

    /// <summary>Marks the chosen items with this text, and no others, and moves them back to the available list with
    /// its button. Throws when the transfer list is read-only.</summary>
    public async Task MoveBackAsync(params string[] items) => await MoveAsync("chosen", "move-available", items);

    /// <summary>Marks the chosen items with this text, and no others, and moves them up one place with the Move up
    /// button. Throws when the transfer list isn't <c>Reorderable</c> or is read-only, or when the items are at the top
    /// already.</summary>
    public async Task MoveUpAsync(params string[] items) => await MoveAsync("chosen", "move-up", items);

    /// <summary>Marks the chosen items with this text, and no others, and moves them down one place with the Move down
    /// button. Throws when the transfer list isn't <c>Reorderable</c> or is read-only, or when the items are at the
    /// bottom already.</summary>
    public async Task MoveDownAsync(params string[] items) => await MoveAsync("chosen", "move-down", items);

    // Items moved up or down stay marked, so the others are unmarked first.
    private async Task MoveAsync(string from, string button, string[] items)
    {
        var list = new TbListBoxDriver(() => List(from));
        if (list.Selected.Except(items).ToArray() is { Length: > 0 } others)
        {
            await list.UnchooseAsync(others);
        }

        await list.ChooseAsync(items);
        var move = _find().QuerySelector($"[data-part={button}]")
            ?? throw new InvalidOperationException("This transfer list isn't Reorderable.");
        if (move.HasAttribute("data-disabled"))
        {
            throw new InvalidOperationException($"\"{move.GetAttribute("aria-label")}\" is off: the transfer list is "
                + "read-only, or the items can't move further.");
        }

        if (move.GetAttribute("aria-busy") == "true")
        {
            throw new InvalidOperationException($"\"{move.GetAttribute("aria-label")}\" is still busy with the last "
                + "move, so it ignores clicks.");
        }

        await move.ClickAsync(new MouseEventArgs());
    }

    private IElement List(string part) => _find().QuerySelector($"[data-part={part}] [role=listbox]")
        ?? throw new InvalidOperationException("The transfer list isn't interactive yet.");
}
