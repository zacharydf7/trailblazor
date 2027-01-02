using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Trailblazor.Primitives;

/// <summary>Finds the page's order for items that register themselves. Those of one render register in that order, but
/// one that a later render adds registers last, so the page is asked where it sits.</summary>
internal sealed class MarkupOrder<TItem>(Func<TItem, ElementReference> element)
{
    private bool _rendered;
    private bool _asking;

    /// <summary>True from the time an item comes late until <see cref="AskAsync"/> has the answer.</summary>
    public bool Unknown { get; private set; }

    public void Add(List<TItem> items, TItem item)
    {
        if (items.Count == 0)
        {
            _rendered = false;
            _ = NoteRenderedAsync();
        }

        items.Add(item);
        Unknown |= _rendered;
    }

    /// <summary>Notes that the app's markup renders again, so the items it brings now may belong before the ones that
    /// are there. Data that loads during the first render gets here before the renderer's queue does.</summary>
    public void NoteRender(List<TItem> items) => _rendered |= items.Count > 0;

    // The renderer's queue gets to this once the render that brought the first items is done. OnAfterRender would be a
    // round trip later on Blazor Server, and items that came meanwhile would count as the first ones.
    private async Task NoteRenderedAsync()
    {
        await Task.Yield();
        _rendered = true;
    }

    /// <summary>The items in the page's order, or null when they're in it already or the page can't say. Also null while
    /// an earlier call waits for the page, and then the order is still <see cref="Unknown"/>.</summary>
    public async Task<List<TItem>?> AskAsync(JsModuleLoader modules, List<TItem> items)
    {
        if (_asking)
        {
            return null;
        }

        _asking = true;
        try
        {
            var module = await modules.ImportAsync("./_content/Trailblazor/markup-order.js");
            List<TItem> asked;
            int[]? order;
            do
            {
                asked = [.. items];
                order = await module.InvokeAsync<int[]?>("orderOf", asked.Select(element).ToArray());
            }
            while (order is not null && !asked.SequenceEqual(items));

            Unknown = false;
            // A test's loose JS runtime answers null, which leaves the order as it is.
            var ordered = order?.Select(index => asked[index]).ToList();
            return ordered is null || ordered.SequenceEqual(items) ? null : ordered;
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the items went with it.
            return null;
        }
        finally
        {
            _asking = false;
        }
    }
}
