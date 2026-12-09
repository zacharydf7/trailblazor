using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>The page's <c>TbBackToTop</c>.</summary>
public sealed class TbBackToTopDriver
{
    private readonly Func<IElement> _find;

    internal TbBackToTopDriver(Func<IElement> find) => _find = find;

    /// <summary>The back to top, around its button.</summary>
    public IElement Element => _find();

    /// <summary>Presses the button, or the first button of the app's own <c>ChildContent</c>. In bUnit it is there
    /// whether or not the page has scrolled, since only a browser scrolls.</summary>
    public async Task ClickAsync() =>
        await _find().QuerySelector("[data-part=button], button")!.ClickAsync(new MouseEventArgs { Detail = 1 });
}
