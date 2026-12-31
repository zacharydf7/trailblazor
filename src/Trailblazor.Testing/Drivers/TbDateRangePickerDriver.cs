using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Testing;

/// <summary>A <c>TbDateRangePicker</c>, found by its label.</summary>
public sealed class TbDateRangePickerDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbDateRangePickerDriver(Func<IElement> find, ScriptCalls scripts) : base(find) =>
        (_find, _scripts) = (find, scripts);

    /// <summary>The range the field holds; either end is null when it has none.</summary>
    public (DateOnly? Start, DateOnly? End) Range
    {
        get
        {
            var dates = (_find().GetAttribute("data-value") ?? throw new InvalidOperationException(
                "The date range picker doesn't report its range.")).Split('/');
            return (Dates.ReadIso(dates[0]), Dates.ReadIso(dates[1]));
        }
    }

    /// <summary>Whether the calendar is open.</summary>
    public bool IsOpen => Dates.IsOpen(StartBox());

    /// <summary>Opens the calendar, as clicking its button does, and the app's <c>OpenChanged</c> runs. The calendar is
    /// drawn once the field is first used, so open it before reading its days. An open calendar is left as it is. On a
    /// static page, or when the field is read-only or disabled, this throws.</summary>
    public async Task OpenAsync() => await Dates.SetOpenAsync(StartBox(), _scripts, true);

    /// <summary>Closes the calendar, as pressing Escape does, and the app's <c>OpenChanged</c> runs. A closed calendar
    /// is left as it is.</summary>
    public async Task CloseAsync() => await Dates.SetOpenAsync(StartBox(), _scripts, false);

    /// <summary>Types both dates in the field's own format and commits them, as typing in each box and leaving it does;
    /// null clears that end. On a static page, or when the field is read-only or disabled, this throws.</summary>
    public async Task ChooseAsync(DateOnly? start, DateOnly? end)
    {
        var group = _find();
        var format = group.GetAttribute("data-format");
        var culture = Dates.CultureOf(group);
        await EnterAsync(start?.ToString(format, culture) ?? "", end?.ToString(format, culture) ?? "");
    }

    /// <summary>Chooses the preset with this text, as clicking it in the calendar does. Throws for a preset the field
    /// doesn't have, on a static page, and when the field is read-only or disabled.</summary>
    public async Task ChoosePresetAsync(string label) =>
        await Dates.ChoosePresetAsync(StartBox(), label);

    /// <summary>Types this text in each box as it is and commits it, as typing in the box and leaving it does, so a
    /// test can enter text the field can't read and see its error; null leaves that box unchanged. On a static page,
    /// or when the field is read-only or disabled, this throws.</summary>
    public async Task EnterAsync(string? start, string? end)
    {
        Dates.ThrowIfStaticOrLocked(StartBox());
        foreach (var (part, text) in new[] { ("start-input", start), ("end-input", end) })
        {
            if (text is not null)
            {
                await _find().QuerySelector($"[data-part={part}]")!.ChangeAsync(new ChangeEventArgs { Value = text });
            }
        }
    }

    private IElement StartBox() => _find().QuerySelector("[data-part=start-input]")!;
}
