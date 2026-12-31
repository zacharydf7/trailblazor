using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

// Holds the place in a field where .NET 11's script puts its message. The form's rules are those of the places in the
// page, so the script never stops a submit without a message to show.
internal sealed class FormBrowserCheck : ComponentBase, IDisposable
{
    [Parameter, EditorRequired]
    public TbForm Form { get; set; } = default!;

    [Parameter, EditorRequired]
    public BrowserCheck Check { get; set; } = default!;

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized() => Form.Add(this);

    /// <inheritdoc />
    protected override void OnParametersSet() => Form.RefreshBrowserRules();

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, ChildContent);

    public void Dispose()
    {
        Form.Remove(this);
        Form.RefreshBrowserRules();
    }
}
