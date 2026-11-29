using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.BrowserTests.Host.PerPage;

// The client render mode a page and its layout's TbRoot share, from the page's ?host=.
public static class ClientHost
{
    public static IComponentRenderMode Mode(string? host) =>
        host == "auto" ? RenderMode.InteractiveAuto : RenderMode.InteractiveWebAssembly;
}
