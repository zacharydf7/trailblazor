using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>Drives a <c>TbOverlay</c>, found by its <c>aria-label</c> or as the only one.</summary>
public sealed class TbOverlayDriver
{
    private readonly Func<IReadOnlyList<IElement>> _find;
    private readonly string? _name;
    private readonly ScriptCalls _scripts;

    internal TbOverlayDriver(Func<IReadOnlyList<IElement>> find, string? name, ScriptCalls scripts) =>
        (_find, _name, _scripts) = (find, name, scripts);

    /// <summary>The overlay, while it's open.</summary>
    public IElement Element => Find();

    /// <summary>Whether the overlay is open, which is when it renders.</summary>
    public bool IsOpen => _find().Count > 0;

    /// <summary>Clicks the overlay outside its content, as a user does, which raises its <c>OnClick</c> and closes an
    /// overlay with <c>CloseOnClick</c>, and waits until the <c>OnClick</c>, and any close, have run. It throws for a
    /// closed overlay.</summary>
    public async Task ClickAsync() =>
        await Find().QuerySelector("[data-part=scrim]")!.ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Presses Escape, which closes an overlay with <c>CloseOnClick</c>, and waits until it has closed. It
    /// throws for a closed overlay, or one that Escape doesn't close.</summary>
    public async Task PressEscapeAsync()
    {
        var overlay = Find();
        var layer = overlay.HasAttribute("data-escape-closes")
            ? _scripts.Attached(() => _scripts.Layer(overlay),
                "The overlay's script hasn't attached, as it does once the overlay renders interactively.")
            : throw new InvalidOperationException(
                "Escape doesn't close this overlay; it closes one with CloseOnClick.");
        await _scripts.InvokeAsync(() => layer.OnDismissRequested(Trailblazor.Primitives.DismissReason.EscapeKey));
    }

    private IElement Find()
    {
        var overlays = _find();
        return overlays.Count == 1 ? overlays[0] : throw new InvalidOperationException(overlays.Count == 0
            ? _name is null ? "No overlay is open." : $"No overlay named \"{_name}\" is open."
            : $"{overlays.Count} overlays are open; name the one to use with its aria-label.");
    }
}
