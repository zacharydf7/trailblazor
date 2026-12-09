using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

// The header actions of content in a TbDialogContentHost, which has no header. Its own component, since rendering the
// content again would fill the actions again, endlessly. C#, so it can stay internal.
internal sealed class DialogHostActions : ComponentBase, IDisposable
{
    [Parameter, EditorRequired]
    public DialogReference Dialog { get; set; } = default!;

    protected override void OnInitialized() => Dialog.HeaderContentChanged += OnChanged;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (Dialog.HeaderActions.Content is { } actions)
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "data-part", "header-actions");
            builder.AddAttribute(2, "class", "tb-dialog__header-actions");
            builder.AddContent(3, actions);
            builder.CloseElement();
        }
    }

    private void OnChanged() => InvokeAsync(StateHasChanged);

    public void Dispose() => Dialog.HeaderContentChanged -= OnChanged;
}
