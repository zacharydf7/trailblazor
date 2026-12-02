using System.Globalization;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbDurationField</c>, found by its label or a locator.</summary>
public sealed class TbDurationFieldLocator(ILocator scope, ILocator field) : TbFieldLocator
{
    private protected override ILocator Control => Input;

    private ILocator Input => @field.And(scope.Locator(".tb-duration-field input[data-part=input]"));

    /// <summary>The text the field shows, such as "2 h 30 min".</summary>
    public Task<string> TextAsync() => OnceFoundAsync(() => Input.InputValueAsync());

    /// <summary>The duration the field shows, rounded to the units it writes (the minute, or the second with
    /// <c>ShowSeconds</c>), or null while it's empty or holds text that isn't a duration.</summary>
    public async Task<TimeSpan?> ValueAsync()
    {
        await FoundAsync();
        // An interactive field gives its duration in whole seconds; a static one shows it as TimeSpan writes it.
        var input = Input;
        if (await input.GetAttributeAsync("role") == "spinbutton")
        {
            return long.TryParse(await input.GetAttributeAsync("aria-valuenow"), NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out var seconds) ? TimeSpan.FromSeconds(seconds) : null;
        }

        return TimeSpan.TryParse(await input.InputValueAsync(), CultureInfo.InvariantCulture, out var duration)
            ? duration : null;
    }

    /// <summary>Types this text into the field and leaves it, which commits it, and waits until the app has it: words
    /// such as "2 h 30 min" in the app's language, or "2:30", which the field reads in every language. A statically
    /// rendered field just gets the text and posts it with its form, so give it in TimeSpan's own form, such as
    /// "2:30". A read-only or disabled field throws.</summary>
    public async Task EnterAsync(string text)
    {
        await FoundAsync();
        var input = Input;
        if (!await input.IsEditableAsync())
        {
            throw new InvalidOperationException("This field is read-only or disabled, so it can't be typed into.");
        }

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

    /// <summary>Presses Up this many times, or Down for a negative count, and waits until the app has each step.
    /// Stepping stops at <c>Min</c> or <c>Max</c>. A read-only, disabled or statically rendered field throws; type
    /// into a static one with <see cref="EnterAsync"/>.</summary>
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
        for (var step = 0; step < Math.Abs(count); step++)
        {
            await Commit.WaitAsync(input, async () =>
            {
                await input.PressAsync(count < 0 ? "ArrowDown" : "ArrowUp");
                return true;
            });
        }
    }
}
