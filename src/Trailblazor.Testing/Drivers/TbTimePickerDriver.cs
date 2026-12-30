using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Testing;

/// <summary>A <c>TbTimePicker</c>, found by its label.</summary>
public sealed class TbTimePickerDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbTimePickerDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The time the field holds, or null when it has none.</summary>
    public TimeOnly? Value => (_find().GetAttribute("data-value") ?? _find().GetAttribute("value")) is
        { Length: > 0 } text
        ? TimeOnly.ParseExact(text, ["HH:mm", "HH:mm:ss", "HH:mm:ss.FFF"], CultureInfo.InvariantCulture) : null;

    /// <summary>Sets the time and commits it, as typing it in the box does; null clears it. A time the
    /// field can't take shows its error, as in a browser. On a static page, or when the field is read-only or
    /// disabled, this throws.</summary>
    public Task ChooseAsync(TimeOnly? time) =>
        // Both boxes read the time in 24-hour form, with seconds only when it has them.
        EnterAsync(time is { } chosen ? chosen.ToString(chosen.Second == 0 && chosen.Millisecond == 0 ? "HH:mm"
            : "HH:mm:ss.FFF", CultureInfo.InvariantCulture) : "");

    /// <summary>Types this text in the box as it is and commits it, as typing and leaving the box does, so a test can
    /// enter text the field can't read, such as <c>25:99</c>, and see its error. On a static page, or when the field is
    /// read-only or disabled, this throws.</summary>
    public async Task EnterAsync(string text)
    {
        var input = _find();
        Typing.ThrowIfLocked(input, "a time");
        if (input.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("This field is the browser's own time box on a static page, which "
                + "posts with its form; render it on an interactive page to choose a time.");
        }

        await input.ChangeAsync(new ChangeEventArgs { Value = text });
    }
}
