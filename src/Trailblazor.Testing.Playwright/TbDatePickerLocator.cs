using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbDatePicker</c>, found by its label or a locator.</summary>
public sealed class TbDatePickerLocator(ILocator scope, ILocator input) : TbFieldLocator
{
    private protected override ILocator Control => Input;

    /// <summary>The box the date is typed in.</summary>
    public ILocator Input => input.And(scope.Locator("input"));

    /// <summary>Types the date in the field's own format and waits until the field has taken it and, for a date in
    /// another month, until the app's <c>MonthChanged</c> has run; null clears it. A statically rendered field gets it
    /// in the browser's own date box.</summary>
    public async Task ChooseAsync(DateOnly? date)
    {
        await FoundAsync();
        if (await Input.GetAttributeAsync("data-static") is not null)
        {
            await Input.FillAsync(date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "");
            return;
        }

        // A prerendered field is replaced once the page is interactive, so the typing waits for the box that reads it.
        await Assertions.Expect(Input).ToHaveAttributeAsync("data-format", new Regex(".+"));
        var format = await Input.GetAttributeAsync("data-format");
        var culture = GregorianCulture.Named(await Input.GetAttributeAsync("data-culture"));
        var text = date?.ToString(format, culture) ?? "";
        // Text the box already holds raises no change for the app to answer.
        await Commit.WaitAsync(Input, async () =>
        {
            var changes = await Input.InputValueAsync() != text;
            await Input.FillAsync(text);
            await Input.PressAsync("Tab");
            return changes;
        });
        // With Pick the field holds the month's or year's first day, or Min, so only the part typed is compared.
        var held = date?.ToString(await Input.GetAttributeAsync("data-pick") switch
        {
            "month" => "yyyy-MM",
            "year" => "yyyy",
            _ => "yyyy-MM-dd",
        }, CultureInfo.InvariantCulture);
        await Assertions.Expect(Input).ToHaveAttributeAsync("data-value",
            held is null ? new Regex("^$") : new Regex($"^{held}"));
    }

    /// <summary>Opens the calendar, clicks the preset with this text and waits until the field has taken it, the app's
    /// <c>ValueChanged</c> has run and the calendar has closed. Throws for a preset that is turned off, for a statically
    /// rendered field, and for a read-only or disabled one.</summary>
    public Task ChoosePresetAsync(string label) => OnceFoundAsync(() => Dates.ChoosePresetAsync(Input, label));

    /// <summary>Types this text in the field as it is, leaves the field and waits until the field has taken it, so a
    /// test can enter text the field can't read and see its error. For a date in another month, it also waits until
    /// the app's <c>MonthChanged</c> has run. A statically rendered field, whose date box is the browser's own, throws,
    /// and so does a read-only or disabled one.</summary>
    public Task EnterAsync(string text) => OnceFoundAsync(() => Dates.EnterAsync(Input, text,
        () => Assertions.Expect(Input).ToHaveAttributeAsync("data-format", new Regex(".+"))));

    /// <summary>The date the field holds, or null when it has none. For a statically rendered field, this reads the
    /// browser's own date box.</summary>
    public async Task<DateOnly?> ValueAsync()
    {
        await FoundAsync();
        if (await Input.GetAttributeAsync("data-static") is not null)
        {
            return ReadIso(await Input.InputValueAsync());
        }

        // A prerendered field has no value of its own to report until the page is interactive.
        await Assertions.Expect(Input).ToHaveAttributeAsync("data-format", new Regex(".+"));
        return ReadIso(await Input.GetAttributeAsync("data-value")
            ?? throw new InvalidOperationException("This date picker doesn't report its date."));
    }

    internal static DateOnly? ReadIso(string? text) => string.IsNullOrEmpty(text) ? null
        : DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}

internal static class Dates
{
    // The preset is clicked in the calendar of the field the box is in.
    public static async Task ChoosePresetAsync(ILocator box, string label)
    {
        if (await box.GetAttributeAsync("data-static") is not null)
        {
            throw new InvalidOperationException("This field renders as the browser's own date box on a static page, "
                + "which has no presets; render it on an interactive page to choose one.");
        }

        if (!await box.IsEditableAsync())
        {
            throw new InvalidOperationException(
                "This field is read-only or disabled, so a preset can't be chosen.");
        }

        var control = box.Locator("xpath=ancestor::*[@data-part='control'][1]");
        var preset = control.Locator("[data-part=preset]").Filter(new() { HasTextRegex = Lookup.Whole(label) });
        // A prerendered field has no presets until the page is interactive.
        await Assertions.Expect(preset).ToHaveCountAsync(1);
        if (await preset.IsDisabledAsync())
        {
            throw new InvalidOperationException($"The preset \"{label}\" is turned off, since the field's limits, "
                + "such as Min and Max, rule it out.");
        }

        if (!await preset.IsVisibleAsync())
        {
            // A calendar opened before its script is ready wouldn't close once the preset is chosen.
            var trigger = control.Locator("[data-part=trigger]");
            await Assertions.Expect(trigger).ToHaveAttributeAsync("data-ready", "");
            await trigger.ClickAsync();
        }

        await Commit.WaitAsync(box, async () =>
        {
            await preset.ClickAsync();
            return true;
        });
        await Assertions.Expect(preset).ToBeHiddenAsync();
    }

    // The field is ready once it reads typed text, which each field shows its own way.
    public static async Task EnterAsync(ILocator box, string text, Func<Task> ready)
    {
        if (await box.GetAttributeAsync("data-static") is not null)
        {
            throw new InvalidOperationException("This field renders as the browser's own date box on a static page, "
                + "which takes only dates; render it on an interactive page to type text into it.");
        }

        if (!await box.IsEditableAsync())
        {
            throw new InvalidOperationException(
                "This field is read-only or disabled, so a date can't be typed into it.");
        }

        // A prerendered field is replaced once the page is interactive, and would lose the text.
        await ready();
        await Commit.WaitAsync(box, async () =>
        {
            var changes = await box.InputValueAsync() != text;
            await box.FillAsync(text);
            await box.PressAsync("Tab");
            return changes;
        });
    }
}
