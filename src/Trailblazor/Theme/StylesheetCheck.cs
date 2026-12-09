using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Looks once, as the page becomes interactive, for another stylesheet whose unlayered rules override Trailblazor's,
// and for --tb- names that aren't Trailblazor's, and tells the developer in the browser's console. On a page that never
// becomes interactive, it leaves a mark asking Trailblazor's script to check instead. TbRoot renders it. C#, so it
// can stay internal.
internal sealed class StylesheetCheck : ComponentBase
{
    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private IOptions<TrailblazorOptions> Options { get; set; } = default!;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        // A prerender of an interactive check has a render mode, and checks once it's interactive.
        if (AssignedRenderMode is null && !RendererInfo.IsInteractive
            && (Options.Value.WarnAboutUnlayeredStyles || Options.Value.WarnAboutUnknownTokens))
        {
            builder.OpenElement(0, "template");
            builder.AddAttribute(1, "data-tb-check-unlayered", Options.Value.WarnAboutUnlayeredStyles ? "" : null);
            builder.AddAttribute(2, "data-tb-check-tokens", Options.Value.WarnAboutUnknownTokens ? "" : null);
            builder.CloseElement();
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var (unlayered, tokens) = (Options.Value.WarnAboutUnlayeredStyles, Options.Value.WarnAboutUnknownTokens);
        if (!firstRender || !RendererInfo.IsInteractive || !(unlayered || tokens))
        {
            return;
        }

        try
        {
            var module = await Modules.ImportAsync("./_content/Trailblazor/stylesheet-check.js");
            if (unlayered)
            {
                await module.InvokeVoidAsync("checkStylesheets");
            }

            if (tokens)
            {
                await module.InvokeVoidAsync("checkTokens");
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the page with it.
        }
    }
}
