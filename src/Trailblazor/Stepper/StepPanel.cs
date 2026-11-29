using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

// The stepper renders before its steps take new parameters, so a step re-renders its own panel when its content changes.
internal sealed class StepPanel : ComponentBase, IDisposable
{
    [Parameter, EditorRequired]
    public TbStep Step { get; set; } = null!;

    internal void Refresh() => StateHasChanged();

    /// <inheritdoc />
    protected override void OnParametersSet() => Step.PanelView = this;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<CascadingValue<TbStep>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<TbStep>.Value), Step);
        builder.AddComponentParameter(2, nameof(CascadingValue<TbStep>.IsFixed), true);
        builder.AddComponentParameter(3, nameof(CascadingValue<TbStep>.ChildContent), Step.ChildContent);
        builder.CloseComponent();
    }

    public void Dispose()
    {
        if (Step.PanelView == this)
        {
            Step.PanelView = null;
        }
    }
}
