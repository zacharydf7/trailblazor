using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Testing;

/// <summary>A <c>TbDateTimePicker</c>, found by its label.</summary>
public sealed class TbDateTimePickerDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbDateTimePickerDriver(Func<IElement> find, ScriptCalls scripts) : base(find) =>
        (_find, _scripts) = (find, scripts);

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

    /// <summary>Whether the calendar is open.</summary>
    public bool IsOpen => Dates.IsOpen(DateBox());

    /// <summary>Opens the calendar, as clicking its button does, and the app's <c>OpenChanged</c> runs. The calendar is
    /// drawn once the field is first used, so open it before reading its days. An open calendar is left as it is. On a
    /// static page, or when the field is read-only or disabled, this throws.</summary>
    public async Task OpenAsync() => await Dates.SetOpenAsync(DateBox(), _scripts, true);

    /// <summary>Closes the calendar, as pressing Escape does, and the app's <c>OpenChanged</c> runs. A closed calendar
    /// is left as it is.</summary>
    public async Task CloseAsync() => await Dates.SetOpenAsync(DateBox(), _scripts, false);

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

    /// <summary>Chooses the preset with this text, as clicking it in the calendar does. Throws for a preset the field
    /// doesn't have or has turned off, on a static page, and when the field is read-only or disabled.</summary>
    public async Task ChoosePresetAsync(string label) => await Dates.ChoosePresetAsync(DateBox(), label);

    /// <summary>Types this text in the date box as it is and commits it, as leaving the box does, so a test can enter
    /// text the field can't read and see its error; the time is left unchanged. On a static page, or when the field
    /// is read-only or disabled, this throws.</summary>
    public async Task EnterAsync(string text)
    {
        var dateInput = DateBox();
        Dates.ThrowIfStaticOrLocked(dateInput);
        await dateInput.ChangeAsync(new ChangeEventArgs { Value = text });
    }

    // On a static page, the browser's own date and time box stands in for it.
    private IElement DateBox() => _find() is var picker && picker.HasAttribute("data-static") ? picker
        : picker.QuerySelector("[data-part=date-input]")!;
}
