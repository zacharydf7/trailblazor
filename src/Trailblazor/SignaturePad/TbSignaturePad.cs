using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Internal.Events;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>A pad people sign by drawing with a mouse, pen or finger, with Undo and Clear buttons. They can type their
/// name instead, which is how to sign from the keyboard or with a screen reader. Its value is a <see cref="Signature"/>,
/// which <see cref="Signature.ToSvg"/> turns into an image, or null before anything is drawn or typed.</summary>
public partial class TbSignaturePad
{
    // On Blazor Server the browser could send anything, so the server caps the PNG well above what a real signature makes.
    private const long MaxPngSize = 10_000_000;

    private readonly PadSurface _surface = new();
    private readonly PadSurface _fullScreenSurface = new();
    private ElementReference _typedInput;
    private TbButton? _modeButton;
    private bool _typing;
    private bool _fullScreen;
    private int _openings;
    private bool _switching;
    private bool _disposed;

    /// <summary>The words the pad shows and reads out, in place of the app's own text.</summary>
    [Parameter]
    public SignaturePadLabels Labels { get; set; } = new();

    /// <summary>The pen's color on the pad and in <see cref="ToPngAsync"/>, such as a brand's ink. Give a plain CSS
    /// color, such as <c>#1F3A93</c>: a theme token or gradient shows on the pad but not in the image. Left null, the
    /// pad draws in the text color and the image in black.</summary>
    [Parameter]
    public string? StrokeColor { get; set; }

    /// <summary>How wide the pen draws, a positive number in the signature's space, on the pad and in
    /// <see cref="ToPngAsync"/>. Defaults to 3.</summary>
    [Parameter]
    public double StrokeWidth { get; set; } = Signature.DefaultStrokeWidth;

    /// <summary>The color behind the signature on the pad and in <see cref="ToPngAsync"/>, as a plain CSS color, as
    /// for <see cref="StrokeColor"/>. Left null, the pad shows the surface color and the image is transparent.
    /// </summary>
    [Parameter]
    public string? Background { get; set; }

    /// <summary>How high the space a new signature is drawn in is, beside its width of 600, which sets the pad's
    /// shape: 200 (the default) is 3:1, 300 is 2:1, 400 is 3:2 and 600 is square. A new signature keeps it as its
    /// <see cref="Signature.SpaceHeight"/>. A signature the pad is given shows in its own space, and strokes added to
    /// it go there too, until it's cleared. Must be positive.</summary>
    [Parameter]
    public double SpaceHeight { get; set; } = Signature.Height;

    /// <summary>Whether a Full screen button opens a dialog as big as the window to draw in, with Undo, Clear and
    /// Done, which gives a phone more room to sign. The dialog draws on the same signature, larger, in the same shape.
    /// The button is disabled while the pad is disabled or read-only or a name is typed, and the dialog closes when the
    /// pad switches to a typed name.</summary>
    [Parameter]
    public bool ShowFullScreen { get; set; }

    // The signature's own space while it has strokes, so they never move, or the pad's for a new one.
    private double ShownSpaceHeight => Value is { Strokes.Count: > 0 } signature ? signature.SpaceHeight : SpaceHeight;

    private string ViewBox => string.Create(CultureInfo.InvariantCulture, $"0 0 {Signature.Width} {ShownSpaceHeight}");

    // The pen and background the pad's surface draws with, which the stroke in progress takes too, and its shape.
    private string? SurfaceStyle => Styles.Join(StrokeColor is null ? null : $"color: {StrokeColor}",
        Background is null ? null : $"background: {Background}",
        StrokeWidth == Signature.DefaultStrokeWidth ? null : string.Create(CultureInfo.InvariantCulture,
            $"--_tb-signature-pad-stroke-width: {StrokeWidth}"),
        ShownSpaceHeight == Signature.Height ? null : string.Create(CultureInfo.InvariantCulture,
            $"--_tb-signature-pad-aspect: {Signature.Width / ShownSpaceHeight}"));

    private IReadOnlyList<SignatureStroke> Strokes => Value?.Strokes ?? [];

    private string SurfaceLabel => string.Format(CultureInfo.CurrentCulture, Strokes.Count == 0
        ? Labels.Blank ?? Localizer[TbStrings.SignaturePadBlank]
        : Labels.Drawn ?? Localizer[TbStrings.SignaturePadDrawn], ShownLabel ?? "");

    private string FullScreenText => Labels.FullScreen ?? Localizer[TbStrings.SignaturePadFullScreen];

    /// <summary>The signature as a PNG image the size of its space, 600 wide and its
    /// <see cref="Signature.SpaceHeight"/> high, drawn by the browser from <see cref="Signature.ToSvg"/> with the pad's
    /// <see cref="StrokeColor"/>, <see cref="StrokeWidth"/> and <see cref="Background"/>. Throws when nothing is drawn
    /// or typed, or when the PNG is larger than the 10 MB the pad reads, as for a dense signature in a very high
    /// space.</summary>
    public async Task<byte[]> ToPngAsync()
    {
        if (Value is not { IsEmpty: false } signature)
        {
            throw new InvalidOperationException("The signature pad holds no signature to turn into an image.");
        }

        var module = await Modules.ImportOnceAsync("./_content/Trailblazor/signature-pad.js");
        var svg = signature.ToSvg(StrokeColor ?? Signature.DefaultColor, StrokeWidth, Background);
        try
        {
            return await module.InvokeBlobAsync("toPng", MaxPngSize, CancellationToken.None, svg, Signature.Width,
                signature.SpaceHeight);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            throw new InvalidOperationException(
                $"The signature's PNG is larger than the {MaxPngSize:N0} bytes the signature pad reads.", exception);
        }
    }

    /// <inheritdoc />
    public override async ValueTask FocusAsync(bool preventScroll = false)
    {
        if (_typing)
        {
            await _typedInput.FocusAsync(preventScroll);
        }
        else if (_modeButton is not null)
        {
            await _modeButton.FocusAsync(preventScroll);
        }
    }

    // The group has no one control, so a link to it points at the group, which keeps an id it was given.
    private string GroupId => GivenId ?? FieldId;

    private protected override string ControlId => GroupId;

    // Nothing drawn or typed counts as missing when a signature is required.
    private protected override bool IsMissing(Signature? value) => value is null || value.IsEmpty;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(SpaceHeight, 0, nameof(SpaceHeight));
        base.OnParametersSet();
        // A signature the app gives the pad shows as it was made: a typed name in the name field, strokes on the pad.
        // While the toggle's ValueChanged runs, the app may render the old signature, which mustn't undo the switch.
        if (!_switching && Value is { IsEmpty: false } signature)
        {
            _typing = IsTyped(signature);
        }

        // A typed name has nothing to draw on, so the full-screen dialog closes for one.
        _fullScreen &= !_typing && ShowFullScreen;
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        await AttachAsync(_surface);
        await AttachAsync(_fullScreenSurface);
    }

    // Typing takes the pad's surface away, and closing the dialog takes the dialog's, so the script goes with them.
    private bool IsShown(PadSurface surface) => !_typing && (surface == _surface || _fullScreen);

    private async Task AttachAsync(PadSurface surface)
    {
        if (surface.Handle is { } stale && !IsShown(surface))
        {
            surface.Handle = null;
            await stale.DisposeHandleAsync();
        }

        if (!IsShown(surface) || surface.Handle is not null || surface.Attaching || surface.Element.Id is null
            || _disposed || !RendererInfo.IsInteractive)
        {
            return;
        }

        // A render during the awaits below would otherwise attach the script a second time.
        surface.Attaching = true;
        try
        {
            var module = await Modules.ImportAsync("./_content/Trailblazor/signature-pad.js");
            var handle = await module.InvokeAsync<IJSObjectReference?>("createSignaturePad", surface.Element);
            if (handle is null)
            {
                return;
            }

            if (_disposed || !IsShown(surface))
            {
                await handle.DisposeHandleAsync();
                return;
            }

            surface.Handle = handle;
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the pad went with it.
        }
        finally
        {
            surface.Attaching = false;
        }
    }

    private Task AddStrokeAsync(SignatureStrokeEventArgs args)
    {
        if (CantChange || ReadOnly || args.Points.Length < 2)
        {
            return Task.CompletedTask;
        }

        var space = ShownSpaceHeight;
        List<SignaturePoint> points = [];
        for (var at = 0; at + 1 < args.Points.Length; at += 2)
        {
            points.Add(new(Math.Clamp(args.Points[at], 0, Signature.Width), Math.Clamp(args.Points[at + 1], 0, space)));
        }

        Telemetry.Used(TelemetryName, "draw");
        return SetValueAsync(new Signature([.. Strokes, new SignatureStroke(points)]) { SpaceHeight = space },
            edit: ValueEdit.Uncounted);
    }

    private Task UndoAsync(MouseEventArgs args)
    {
        Telemetry.Clicked(TelemetryName, args, "undo");
        return SetValueAsync(Strokes.Count <= 1 ? null
            : new Signature([.. Strokes.Take(Strokes.Count - 1)]) { SpaceHeight = ShownSpaceHeight },
            edit: ValueEdit.Uncounted);
    }

    private Task ClearAsync(MouseEventArgs args)
    {
        Telemetry.Clicked(TelemetryName, args, "clear");
        return SetValueAsync(null, edit: ValueEdit.Uncounted);
    }

    private void SetFullScreen(bool open)
    {
        if (open && !_fullScreen)
        {
            _openings++;
            Telemetry.Used(TelemetryName, "enter_full_screen");
        }

        _fullScreen = open;
    }

    // Switching between drawing and typing starts the signature over, so it's never both at once.
    private async Task ToggleTypingAsync(MouseEventArgs args)
    {
        _typing = !_typing;
        Telemetry.Clicked(TelemetryName, args, _typing ? "type" : "draw_instead");
        _switching = true;
        try
        {
            await SetValueAsync(null, edit: ValueEdit.Uncounted);
        }
        finally
        {
            _switching = false;
        }

        // An app that kept its signature keeps the mode it was made in.
        if (Value is { IsEmpty: false } kept)
        {
            _typing = IsTyped(kept);
        }
    }

    private static bool IsTyped(Signature signature) =>
        signature.Strokes.Count == 0 && !string.IsNullOrWhiteSpace(signature.TypedName);

    private Task TypeAsync(ChangeEventArgs args) =>
        SetValueAsync(args.Value is string { Length: > 0 } name && !string.IsNullOrWhiteSpace(name)
            ? new Signature([], name) { SpaceHeight = SpaceHeight } : null);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        // Blazor calls only DisposeAsync when both exist, so the field's own cleanup has to run from here.
        Dispose();
        _disposed = true;
        foreach (var surface in new[] { _surface, _fullScreenSurface })
        {
            if (surface.Handle is not null)
            {
                await surface.Handle.DisposeHandleAsync();
            }
        }
    }

    // A drawing area and the script attached to it: the pad's own, or the full-screen dialog's.
    private sealed class PadSurface
    {
        public ElementReference Element;
        public IJSObjectReference? Handle;
        public bool Attaching;
    }
}
