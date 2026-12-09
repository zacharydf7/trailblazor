using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbViewport</c>, found by its box's <c>Label</c>. Its controls are clicked as a pointer would; the
/// keys, the wheel and a drag need a browser.</summary>
public sealed class TbViewportDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;

    internal TbViewportDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll) =>
        (_find, _findAll) = (find, findAll);

    /// <summary>The viewport, around its surface and controls.</summary>
    public IElement Element => _find();

    /// <summary>The zoom, where 1 shows the content at its own size.</summary>
    public double Zoom => double.Parse(_find().GetAttribute("data-zoom")!, CultureInfo.InvariantCulture);

    /// <summary>The fit the zoom follows, or <see cref="ViewportFit.None"/>.</summary>
    public ViewportFit CurrentFit => Enum.Parse<ViewportFit>(_find().GetAttribute("data-fit")!);

    /// <summary>Clicks the zoom in button. Throws when the zoom is at its largest or the viewport shows no controls.
    /// </summary>
    public async Task ZoomInAsync() => await ZoomAsync("zoom-in");

    /// <summary>Clicks the zoom out button. Throws when the zoom is at its smallest or the viewport shows no
    /// controls.</summary>
    public async Task ZoomOutAsync() => await ZoomAsync("zoom-out");

    private Task ZoomAsync(string part)
    {
        var button = Control(part);
        return button.GetAttribute("aria-disabled") == "true"
            ? throw new InvalidOperationException("The viewport can't zoom any further that way.")
            : button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Picks <see cref="ViewportFit.Width"/> or <see cref="ViewportFit.Page"/> from the zoom menu.</summary>
    public async Task FitAsync(ViewportFit fit)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(fit, ViewportFit.None);
        var (trigger, list) = Menu();
        await TbMenuDriver.ClickAsync(trigger,
            list.QuerySelectorAll("[role=menuitemradio]")[fit == ViewportFit.Width ? 0 : 1]);
    }

    /// <summary>Picks Actual size from the zoom menu, which shows the content at 100%.</summary>
    public async Task ActualSizeAsync()
    {
        var (trigger, list) = Menu();
        await TbMenuDriver.ClickAsync(trigger, list.QuerySelector("[role=menuitem]")!);
    }

    private IElement Control(string part) => _find().QuerySelector($"[data-part=controls] [data-part={part}]")
        ?? throw new InvalidOperationException("The viewport shows no controls; set ShowControls.");

    private (IElement Trigger, IElement List) Menu()
    {
        var trigger = Control("zoom-menu").QuerySelector("[aria-haspopup=menu]")!;
        return (trigger, _findAll($"[id='{trigger.GetAttribute("aria-controls")}']").Single());
    }
}
