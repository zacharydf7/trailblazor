using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor.PdfViewer;

// One page in the side panel: a button with its image, once the browser has drawn it, and its number. A C# class
// rather than a .razor file, so it can stay internal.
internal sealed class PdfViewerThumbnail : ComponentBase
{
    private string? _url;
    private (int Page, PageRotation? Rotation, int Colors) _loaded;

    [Parameter] public int Page { get; set; }

    [Parameter, EditorRequired] public required string Name { get; set; }

    [Parameter] public bool Current { get; set; }

    [Parameter, EditorRequired] public required Func<int, Task<string?>> Load { get; set; }

    [Parameter] public EventCallback OnChoose { get; set; }

    /// <summary>The rotation set for the page, which the image is drawn at; a new one draws it again.</summary>
    [Parameter] public PageRotation? Rotation { get; set; }

    /// <summary>A number that changes with the colors the pages show in, which draws the image again.</summary>
    [Parameter] public int Colors { get; set; }

    protected override async Task OnParametersSetAsync()
    {
        var wanted = (Page, Rotation, Colors);
        if (_loaded != wanted)
        {
            _loaded = wanted;
            _url = null;
            var url = await Load(Page);
            if (_loaded == wanted)
            {
                _url = url;
            }
        }
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "button");
        builder.AddAttribute(1, "type", "button");
        builder.AddAttribute(2, "class", "tb-pdf-thumbnail");
        builder.AddAttribute(3, "data-part", "thumbnail");
        builder.AddAttribute(4, "data-page-number", Page);
        builder.AddAttribute(5, "aria-label", Name);
        builder.AddAttribute(6, "aria-current", Current ? "page" : null);
        builder.AddAttribute(7, "onclick", OnChoose);
        builder.OpenElement(8, "span");
        builder.AddAttribute(9, "class", "tb-pdf-thumbnail__image");
        if (_url is not null)
        {
            builder.OpenElement(10, "img");
            builder.AddAttribute(11, "src", _url);
            builder.AddAttribute(12, "alt", "");
            builder.CloseElement();
        }
        builder.CloseElement();
        builder.OpenElement(13, "span");
        builder.AddAttribute(14, "class", "tb-pdf-thumbnail__number");
        builder.AddAttribute(15, "aria-hidden", "true");
        builder.AddContent(16, Page);
        builder.CloseElement();
        builder.CloseElement();
    }
}
