using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbDurationField</c>, found by its label.</summary>
public sealed class TbDurationFieldDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbDurationFieldDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The text the field shows, such as "2 h 30 min".</summary>
    public string? Text => _find().GetAttribute("value");

    /// <summary>The duration the field shows, rounded to the units it writes (the minute, or the second with
    /// <c>ShowSeconds</c>), or null while it's empty or holds text that isn't a duration.</summary>
    public TimeSpan? Value
    {
        get
        {
            // An interactive field gives its duration in whole seconds; a static one shows it as TimeSpan writes it.
            var input = _find();
            if (input.GetAttribute("role") == "spinbutton")
            {
                return long.TryParse(input.GetAttribute("aria-valuenow"), NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out var seconds) ? TimeSpan.FromSeconds(seconds) : null;
            }

            return TimeSpan.TryParse(input.GetAttribute("value"), CultureInfo.InvariantCulture, out var duration)
                ? duration : null;
        }
    }

    /// <summary>Types this text into the field and commits it, as typing and then leaving the field does: words such
    /// as "2 h 30 min" in the app's language, or "2:30", which the field reads in every language. Text that isn't a
    /// duration shows the field's error, as in a browser. On a static page, or when the field is read-only or
    /// disabled, this throws.</summary>
    public async Task EnterAsync(string text)
    {
        var input = InteractiveInput();
        await input.ChangeAsync(new ChangeEventArgs { Value = text });
        await LeaveAsync();
    }

    /// <summary>Presses Up this many times, or Down for a negative count, as stepping with the arrow keys does.
    /// Stepping stops at <c>Min</c> or <c>Max</c>, as in a browser. On a static page, or when the field is read-only
    /// or disabled, this throws.</summary>
    public async Task StepAsync(int count)
    {
        ArgumentOutOfRangeException.ThrowIfZero(count);
        InteractiveInput();
        for (var step = 0; step < Math.Abs(count); step++)
        {
            await _find().KeyDownAsync(new KeyboardEventArgs { Key = count < 0 ? "ArrowDown" : "ArrowUp" });
        }
    }

    private IElement InteractiveInput()
    {
        var input = _find();
        Typing.ThrowIfLocked(input, "a duration");
        return input.HasAttribute("data-static") ? throw new InvalidOperationException("This field is a text box on "
            + "a static page, which posts with its form; render it on an interactive page to enter or step a "
            + "duration.") : input;
    }
}
