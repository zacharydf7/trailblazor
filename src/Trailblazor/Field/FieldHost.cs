using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

// Content that isn't always drawn again when the app renders, such as a grid's row or a dialog's message. A field inside
// it asks to be drawn again once its ValueChanged has run, so it gets the app's value.
internal class FieldHost : ComponentBase
{
    private bool _asked;

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected virtual bool HasChanged => true;

    public void Render()
    {
        _asked = true;
        StateHasChanged();
        _asked = false;
    }

    protected sealed override bool ShouldRender() => _asked || HasChanged;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<CascadingValue<FieldHost>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<>.Value), this);
        builder.AddComponentParameter(2, nameof(CascadingValue<>.IsFixed), true);
        builder.AddComponentParameter(3, nameof(CascadingValue<>.ChildContent), ChildContent);
        builder.CloseComponent();
    }
}
