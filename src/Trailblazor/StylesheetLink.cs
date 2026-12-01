using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

// Links the stylesheet a heavy component keeps apart from trailblazor.css, ahead of the component's content, so the
// browser loads it with the component, before the interactive script runs, and Chrome and Safari paint nothing after it
// until it applies. A C# class with a For helper rather than a Razor tag, so it can stay internal.
internal sealed class StylesheetLink : ComponentBase, IDisposable
{
    // The stylesheet's file name, without its extension.
    [Parameter, EditorRequired]
    public string Name { get; set; } = "";

    [Inject]
    private StylesheetLinks Links { get; set; } = default!;

    // Razor only finds public components by tag.
    public static RenderFragment For(string name) => builder =>
    {
        builder.OpenComponent<StylesheetLink>(0);
        builder.AddComponentParameter(1, nameof(Name), name);
        builder.CloseComponent();
    };

    protected override void OnInitialized()
    {
        if (RendererInfo.IsInteractive)
        {
            Links.Add(this);
        }
    }

    internal void TakeOver() => StateHasChanged();

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (Links.IsLinkedBy(this, RendererInfo.IsInteractive))
        {
            builder.OpenElement(0, "link");
            builder.AddAttribute(1, "rel", "stylesheet");
            builder.AddAttribute(2, "href", Assets[$"_content/Trailblazor/{Name}.css"]);
            // component-stylesheets.js keeps a copy of it in the page's head.
            builder.AddAttribute(3, "data-tb-stylesheet", "");
            builder.CloseElement();
        }
    }

    public void Dispose() => Links.Remove(this);
}
