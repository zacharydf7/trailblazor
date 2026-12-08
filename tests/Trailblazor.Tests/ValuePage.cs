using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor.Tests;

// An app's page that keeps a value and gives it to a field, deciding in OnChange what becomes of each change.
internal sealed class ValuePage<TValue> : ComponentBase
{
    public TValue? Kept { get; set; }

    [Parameter]
    public TValue? Initial { get; set; }

    // What the page keeps, given what it has and what the user changed it to.
    [Parameter]
    public Func<TValue?, TValue?, TValue?> OnChange { get; set; } = (_, next) => next;

    [Parameter]
    public Action<ValuePage<TValue>, RenderTreeBuilder> Content { get; set; } = (_, _) => { };

    public EventCallback<TValue> Changed => EventCallback.Factory.Create<TValue>(this, Change);

    public void Give(TValue value)
    {
        Kept = value;
        StateHasChanged();
    }

    protected override void OnInitialized() => Kept = Initial;

    protected override void BuildRenderTree(RenderTreeBuilder builder) => Content(this, builder);

    private void Change(TValue value) => Kept = OnChange(Kept, value);
}
