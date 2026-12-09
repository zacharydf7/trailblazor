using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbCopyButton</c>, found by its words.</summary>
public sealed class TbCopyButtonDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbCopyButtonDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The copy button.</summary>
    public IElement Element => _find();

    /// <summary>How its last copy went, while it still shows it: <c>copied</c> or <c>failed</c>; <c>idle</c> before
    /// a copy and once the moment passes.</summary>
    public string State => _find().GetAttribute("data-state")!;

    /// <summary>Presses the button, which copies through the app's <c>IBrowserService</c>, and returns the text copied.
    /// With the kit's <see cref="FakeBrowserService"/>, <see cref="FakeBrowserService.Copied"/> lists it too. Returns
    /// null when nothing was copied or the app registered its own <c>IBrowserService</c>.</summary>
    public Task<string?> CopyAsync() => _scripts.CopiedByAsync(() => _find().ClickAsync(new MouseEventArgs()));
}
