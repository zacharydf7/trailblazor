using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Testing;

/// <summary>A <c>TbDatePicker</c>, found by its label.</summary>
public sealed class TbDatePickerDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbDatePickerDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The date the field holds, or null when it has none.</summary>
    public DateOnly? Value
    {
        get
        {
            var input = _find();
            return Dates.ReadIso(input.GetAttribute(input.HasAttribute("data-static") ? "value" : "data-value"));
        }
    }

    /// <summary>Types the date in the field's own format and commits it, as typing and leaving the field does; null
    /// clears it. A date the field can't take shows its error, as in a browser. On a static page, or when the field is
    /// read-only or disabled, this throws.</summary>
    public async Task ChooseAsync(DateOnly? date)
    {
        var input = _find();
        await EnterAsync(date?.ToString(input.GetAttribute("data-format"), Dates.CultureOf(input)) ?? "");
    }

    /// <summary>Chooses the preset with this text, as clicking it in the calendar does. Throws for a preset the field
    /// doesn't have or has turned off, on a static page, and when the field is read-only or disabled.</summary>
    public async Task ChoosePresetAsync(string label) => await Dates.ChoosePresetAsync(_find(), label);

    /// <summary>Types this text in the field as it is and commits it, as typing and leaving the field does, so a test
    /// can enter text the field can't read and see its error. On a static page, or when the field is read-only or
    /// disabled, this throws.</summary>
    public async Task EnterAsync(string text)
    {
        var input = _find();
        Dates.ThrowIfStaticOrLocked(input);
        await input.ChangeAsync(new ChangeEventArgs { Value = text });
    }
}
