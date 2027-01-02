using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Trailblazor.Primitives;

/// <summary>Finds the page's order for items that register themselves. Those directly in the component's markup
/// register in that order, but one that another component or a later render brings registers last, so the page is asked
/// where it sits.</summary>
internal sealed class MarkupOrder<TItem>(Func<TItem, ElementReference> element)
{
    private bool _ended;
    private bool _asking;

    /// <summary>True from the time an item comes late until <see cref="AskAsync"/> has the answer.</summary>
    public bool Unknown { get; private set; }

    public void Add(List<TItem> items, TItem item)
    {
        Unknown |= _ended && items.Count > 0;
        items.Add(item);
    }

    /// <summary>Goes right after the markup that brings the items, in the same component. The fragment runs before any
    /// of them come, and the mark in it renders once those directly in the markup have. OnAfterRender would be a round
    /// trip later on Blazor Server, and work queued for after the render would make a test's click right after it
    /// wait.</summary>
    public RenderFragment End(List<TItem> items) => builder =>
    {
        _ended = items.Count > 0;
        Action reached = () => _ended = true;
        builder.OpenComponent<EndMark>(0);
        builder.AddComponentParameter(1, nameof(EndMark.Reached), reached);
        builder.CloseComponent();
    };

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

    private sealed class EndMark : ComponentBase
    {
        [Parameter]
        public Action Reached { get; set; } = default!;

        protected override void OnParametersSet() => Reached();
    }
}
