using System.Globalization;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbNumberField</c>, found by its label or a locator.</summary>
public sealed class TbNumberFieldLocator(ILocator scope, ILocator field) : TbFieldLocator
{
    private protected override ILocator Control => Input;

    private ILocator Input => @field.And(scope.Locator("input"));

    /// <summary>The text the field shows.</summary>
    public Task<string> TextAsync() => OnceFoundAsync(() => Input.InputValueAsync());

    /// <summary>The number the field holds, whatever culture and format show it, or null while it's empty or holds
    /// text that isn't a number.</summary>
    public async Task<decimal?> ValueAsync()
    {
        await FoundAsync();
        // A formatted field says its number in aria-valuenow; a plain number input holds it with a period.
        var input = Input;
        var number = await input.GetAttributeAsync("aria-valuenow")
            ?? (await input.GetAttributeAsync("type") == "number" ? await input.InputValueAsync() : null);
        return decimal.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    /// <summary>Types this text into the field and leaves it, which commits it, and waits until the app has it. A
    /// statically rendered field just gets the text. In a data grid's cell or row edit, it commits the text without
    /// leaving the field, since leaving would save the edit.</summary>
    public async Task EnterAsync(string text)
    {
        await FoundAsync();
        var input = Input;
        if (await input.GetAttributeAsync("data-static") is not null)
        {
            await input.FillAsync(text);
            return;
        }

        // A prerendered field is replaced once the page is interactive, and would lose the text.
        await Assertions.Expect(input).ToHaveAttributeAsync("data-ready", "");
        await Commit.WaitAsync(input, async () =>
        {
            var changes = await input.InputValueAsync() != text;
            await input.FillAsync(text);
            await FieldCommit.LeaveAsync(input);
            return changes;
        });
    }

    /// <summary>Clicks the field's increase button this many times, or its decrease button for a negative count, and
    /// waits until the app has each step. Stepping stops at <c>Min</c> or <c>Max</c>, where the button turns off. A
    /// read-only, disabled or statically rendered field throws, and so does one whose step buttons are hidden, by
    /// <c>HideStepButtons</c> or, once its script has measured it, by being too narrow for them. Type into those with
    /// <see cref="EnterAsync"/>.</summary>
    public async Task StepAsync(int count)
    {
        ArgumentOutOfRangeException.ThrowIfZero(count);
        await FoundAsync();
        var input = Input;
        if (await input.GetAttributeAsync("data-static") is not null || !await input.IsEditableAsync())
        {
            throw new InvalidOperationException("This field is read-only, disabled or static, so it can't be stepped.");
        }

        await Assertions.Expect(input).ToHaveAttributeAsync("data-ready", "");
        var button = input.Locator("xpath=ancestor::*[@data-part='control'][1]")
            .Locator(count < 0 ? "[data-part=decrement]" : "[data-part=increment]");
        for (var step = 0; step < Math.Abs(count); step++)
        {
            // The first step can show a clear button, which hides a narrow field's step buttons.
            if (!await button.IsVisibleAsync())
            {
                throw new InvalidOperationException("This field hides its step buttons; use EnterAsync instead.");
            }

            if (!await button.IsEnabledAsync())
            {
                return;
            }

            await Commit.WaitAsync(input, async () =>
            {
                await button.ClickAsync();
                return true;
            });
        }
    }
}
