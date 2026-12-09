using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Testing;

/// <summary>A <c>TbDateTimePicker</c>, found by its label.</summary>
public sealed class TbDateTimePickerDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbDateTimePickerDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The date and time the field holds, or null when it has none.</summary>
    public DateTime? Value
    {
        get
        {
            var picker = _find();
            var text = picker.HasAttribute("data-static") ? picker.GetAttribute("value")
                : picker.GetAttribute("data-value");
            return string.IsNullOrEmpty(text) ? null : DateTime.ParseExact(text,
                ["yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss"], CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Types the date in the field's own format and then the time, committing each as leaving its box does;
    /// null clears the date. On a static page, or when the field is read-only or disabled, this throws.</summary>
    public async Task ChooseAsync(DateTime? value)
    {
        var group = _find();
        await EnterAsync(value?.ToString(group.GetAttribute("data-format"), Dates.CultureOf(group)) ?? "");
        if (value is { } chosen)
        {
            await _find().QuerySelector("[data-part=time-input]")!.ChangeAsync(new ChangeEventArgs
            {
                Value = chosen.ToString(chosen.Second == 0 ? "HH:mm" : "HH:mm:ss", CultureInfo.InvariantCulture),
            });
        }
    }

    /// <summary>Types this text in the date box as it is and commits it, as leaving the box does, so a test can enter
    /// text the field can't read and see its error; the time is left unchanged. On a static page, or when the field
    /// is read-only or disabled, this throws.</summary>
    public async Task EnterAsync(string text)
    {
        var group = _find();
        var dateInput = group.QuerySelector("[data-part=date-input]")!;
        Dates.ThrowIfStaticOrLocked(group.HasAttribute("data-static") ? group : dateInput);
        await dateInput.ChangeAsync(new ChangeEventArgs { Value = text });
    }
}
