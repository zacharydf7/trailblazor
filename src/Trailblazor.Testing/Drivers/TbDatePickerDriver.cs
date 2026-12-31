using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Testing;

/// <summary>A <c>TbDatePicker</c>, found by its label.</summary>
public sealed class TbDatePickerDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbDatePickerDriver(Func<IElement> find, ScriptCalls scripts) : base(find) =>
        (_find, _scripts) = (find, scripts);

    /// <summary>The date the field holds, or null when it has none.</summary>
    public DateOnly? Value
    {
        get
        {
            var input = _find();
            return Dates.ReadIso(input.GetAttribute(input.HasAttribute("data-static") ? "value" : "data-value"));
        }
    }

    /// <summary>Whether the calendar is open.</summary>
    public bool IsOpen => Dates.IsOpen(_find());

    /// <summary>Opens the calendar, as clicking its button does, and the app's <c>OpenChanged</c> runs. The calendar is
    /// drawn once the field is first used, so open it before reading its days. An open calendar is left as it is. On a
    /// static page, or when the field is read-only or disabled, this throws.</summary>
    public async Task OpenAsync() => await Dates.SetOpenAsync(_find(), _scripts, true);

    /// <summary>Closes the calendar, as pressing Escape does, and the app's <c>OpenChanged</c> runs. A closed calendar
    /// is left as it is.</summary>
    public async Task CloseAsync() => await Dates.SetOpenAsync(_find(), _scripts, false);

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
