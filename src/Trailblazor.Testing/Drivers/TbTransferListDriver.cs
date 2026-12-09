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

    /// <summary>Marks the available items with this text and moves them to the chosen list with its button.</summary>
    public async Task MoveAsync(params string[] items) => await MoveAsync("available", "move-chosen", items);

    /// <summary>Marks the chosen items with this text and moves them back to the available list with its button.
    /// </summary>
    public async Task MoveBackAsync(params string[] items) => await MoveAsync("chosen", "move-available", items);

    private async Task MoveAsync(string from, string button, string[] items)
    {
        await new TbListBoxDriver(() => List(from)).ChooseAsync(items);
        await _find().QuerySelector($"[data-part={button}]")!.ClickAsync(new MouseEventArgs());
    }

    private IElement List(string part) => _find().QuerySelector($"[data-part={part}] [role=listbox]")
        ?? throw new InvalidOperationException("The transfer list isn't interactive yet.");
}
