using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

// Puts a static form's rules in the page for .NET 11's script. It's a component of its own because the fields render
// after the form does, and each one that does renders this again.
internal sealed class FormBrowserRules : ComponentBase
{
    [Parameter, EditorRequired]
    public TbForm Form { get; set; } = default!;

    internal void Refresh() => StateHasChanged();

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (Form.BrowserRules() is { } rules)
        {
            builder.OpenElement(0, "blazor-client-validation-data");
            builder.AddAttribute(1, "data-rules", rules);
            builder.CloseElement();
        }
    }
}
