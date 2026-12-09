using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Internal.Events;

namespace Trailblazor.Testing;

/// <summary>A <c>TbNumberField</c>, found by its label.</summary>
public sealed class TbNumberFieldDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbNumberFieldDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The text the field shows.</summary>
    public string? Text => _find().GetAttribute("value");

    /// <summary>The number the field holds, whatever culture and format show it, or null while it's empty or holds
    /// text that isn't a number.</summary>
    public decimal? Value
    {
        get
        {
            // A formatted field says its number in aria-valuenow; a plain number input holds it with a period.
            var input = _find();
            var number = input.GetAttribute("aria-valuenow")
                ?? (input.GetAttribute("type") == "number" ? input.GetAttribute("value") : null);
            return decimal.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                ? value : null;
        }
    }

    /// <summary>Types this text into the field and commits it, as typing and then leaving the field does. Text that
    /// isn't a number shows the field's error, as in a browser. A read-only or disabled field throws, since a user
    /// can't type into it.</summary>
    public async Task EnterAsync(string text)
    {
        // A plain number box reads what was typed through its own event; a formatted one is a text box.
        var input = _find();
        Typing.ThrowIfLocked(input, "a number");
        await (input.GetAttribute("role") == "spinbutton" ? input.ChangeAsync(new ChangeEventArgs { Value = text })
            : input.TriggerEventAsync("ontbnumberchange", new NumberChangeEventArgs { Value = text }));
        await LeaveAsync();
    }

    /// <summary>Clicks the field's increase button this many times, or its decrease button for a negative count.
    /// Stepping stops at <c>Min</c> or <c>Max</c>, where the button turns off, as in a browser. A read-only or disabled
    /// field throws, and so does one with <c>HideStepButtons</c>; type into that one with <see cref="EnterAsync"/>.
    /// </summary>
    public async Task StepAsync(int count)
    {
        ArgumentOutOfRangeException.ThrowIfZero(count);
        var part = count < 0 ? "decrement" : "increment";
        if (Locks.IsLocked(_find()))
        {
            throw new InvalidOperationException("This field is read-only or disabled, so it can't be stepped.");
        }

        for (var step = 0; step < Math.Abs(count); step++)
        {
            var button = _find().Closest("[data-part=control]")?.QuerySelector($"[data-part={part}]")
                ?? throw new InvalidOperationException("This field hides its step buttons; use EnterAsync instead.");
            await button.ClickAsync(new MouseEventArgs());
        }
    }
}
