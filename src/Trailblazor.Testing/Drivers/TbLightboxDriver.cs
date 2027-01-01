using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>An open <c>TbLightbox</c>, found by its title.</summary>
public sealed class TbLightboxDriver
{
    private readonly TbDialogDriver _dialog;

    internal TbLightboxDriver(TbDialogDriver dialog) => _dialog = dialog;

    /// <summary>The lightbox, while it's open.</summary>
    public IElement Element => Find();

    /// <summary>The shown image's position, from 0.</summary>
    public int ActiveIndex => int.Parse(Part("frame").GetAttribute("data-index")!, CultureInfo.InvariantCulture);

    /// <summary>The shown image's alt text.</summary>
    public string Alt => Part("image").GetAttribute("alt")!;

    /// <summary>The shown image's caption, or null when it has none.</summary>
    public string? Caption => Find().QuerySelector("[data-part=caption]")?.TextContent.Trim();

    /// <summary>The message shown in place of an image that failed to load, or null when there is none. bUnit loads no
    /// images, so raise the image's <c>onerror</c> event to see it.</summary>
    public string? Error => Find().QuerySelector("[data-part=error]")?.TextContent.Trim();

    /// <summary>The zoom, as a multiple of the size that fits the image to the window: 1 until zoomed in.</summary>
    public double Zoom => double.Parse(Part("stage").GetAttribute("data-zoom")!, CultureInfo.InvariantCulture);

    /// <summary>How far the image is turned clockwise, in degrees: 0, 90, 180 or 270.</summary>
    public int Rotation => 90 * int.Parse(Part("stage").GetAttribute("data-turns")!, CultureInfo.InvariantCulture);

    /// <summary>Shows the next image, as pressing Next does. On the last image of a lightbox that doesn't loop, Next
    /// is off, so this throws.</summary>
    public Task NextAsync() => PressAsync("next");

    /// <summary>Shows the previous image, as pressing Previous does. On the first image of a lightbox that doesn't
    /// loop, Previous is off, so this throws.</summary>
    public Task PreviousAsync() => PressAsync("previous");

    /// <summary>Zooms in one step, as pressing Zoom in does. At the closest zoom it's off, so this throws.</summary>
    public Task ZoomInAsync() => PressAsync("zoom-in");

    /// <summary>Zooms out one step, as pressing Zoom out does. At the fitted size it's off, so this throws.</summary>
    public Task ZoomOutAsync() => PressAsync("zoom-out");

    /// <summary>Turns the image a quarter turn counterclockwise, as pressing Rotate left does.</summary>
    public Task RotateLeftAsync() => PressAsync("rotate-left");

    /// <summary>Turns the image a quarter turn clockwise, as pressing Rotate right does.</summary>
    public Task RotateRightAsync() => PressAsync("rotate-right");

    /// <summary>Undoes zoom and rotation, as pressing Fit to window does. With neither, it's off, so this throws.
    /// </summary>
    public Task FitAsync() => PressAsync("fit");

    /// <summary>Closes the lightbox with Escape, as a keyboard user does, and waits for the app's <c>OpenChanged</c>
    /// to finish.</summary>
    public Task CloseAsync() => _dialog.CancelAsync();

    private async Task PressAsync(string part)
    {
        var button = Part(part);
        if (button.GetAttribute("aria-disabled") == "true" || button.HasAttribute("disabled"))
        {
            throw new InvalidOperationException($"The lightbox's {part} button is off right now, so it can't be pressed.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private IElement Part(string part) => Find().QuerySelector($"[data-part={part}]")
        ?? throw new InvalidOperationException($"The lightbox has no {part}; it shows only one image, or none.");

    private IElement Find() => _dialog.Find() is var dialog && dialog.ClassList.Contains("tb-lightbox") ? dialog
        : throw new InvalidOperationException("The open dialog isn't a lightbox; give the lightbox's title.");
}
