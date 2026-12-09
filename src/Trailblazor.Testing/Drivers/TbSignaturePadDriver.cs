using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Internal.Events;

namespace Trailblazor.Testing;

/// <summary>A <c>TbSignaturePad</c>, found by its label.</summary>
public sealed class TbSignaturePadDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbSignaturePadDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>Whether something is drawn or a name is typed.</summary>
    public bool IsSigned => _find().QuerySelector("[data-part=surface] > svg:not([data-part=draft]) > path") is not null
        || !string.IsNullOrWhiteSpace(_find().QuerySelector("[data-part=typed-name] input")?.GetAttribute("value"));

    /// <summary>Draws a stroke through these points, in the space the pad shows, 600 wide and as high as its
    /// <c>SpaceHeight</c> (200 by default), or as the signature it was given, as a pointer pressed on the first and
    /// lifted on the last would. Throws when the pad is switched to typing a name.</summary>
    public async Task DrawAsync(params (double X, double Y)[] points) =>
        await (_find().QuerySelector("[data-part=surface]")
            ?? throw new InvalidOperationException("The signature pad is set to typing a name, so it can't be drawn on."))
            .TriggerEventAsync("ontbsignaturestroke", new SignatureStrokeEventArgs
            {
                Points = [.. points.SelectMany(point => new[] { point.X, point.Y })],
            });

    /// <summary>Clicks Undo, which takes back the last stroke. Throws when there's nothing to take back or the pad is
    /// disabled or read-only.</summary>
    public async Task UndoAsync() => await Button("undo").ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Clicks Clear. Throws when there's nothing to clear or the pad is disabled or read-only.</summary>
    public async Task ClearAsync() => await Button("clear").ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Switches to typing a name if the pad isn't already, and types this one, which the pad takes as the
    /// field changes.</summary>
    public async Task TypeNameAsync(string name)
    {
        if (_find().QuerySelector("[data-part=type-name]")?.GetAttribute("aria-pressed") != "true")
        {
            await Button("type-name").ClickAsync(new MouseEventArgs { Detail = 1 });
        }

        await _find().QuerySelector("[data-part=typed-name] input")!.ChangeAsync(new ChangeEventArgs { Value = name });
    }

    private IElement Button(string part) =>
        _find().QuerySelector($"[data-part={part}]") is { } button && !button.HasAttribute("disabled")
            ? button : throw new InvalidOperationException($"The signature pad's {part} button is disabled.");
}
