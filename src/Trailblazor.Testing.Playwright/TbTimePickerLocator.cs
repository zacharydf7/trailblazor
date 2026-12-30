using System.Globalization;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbTimePicker</c>, found by its label or a locator.</summary>
public sealed class TbTimePickerLocator(ILocator scope, ILocator input) : TbFieldLocator
{
    private protected override ILocator Control => Input;

    /// <summary>The box the time is typed in, or the browser's own time box before the page is interactive.
    /// </summary>
    public ILocator Input => input.And(scope.Locator("input[data-part=input]"));

    /// <summary>Fills the time and leaves the box, which commits it, and waits until the app has it; null clears it. A
    /// statically rendered field gets the time without waiting for the app. A read-only or disabled field throws. In a
    /// data grid's cell or row edit, it commits the time without leaving the box, since leaving would save the edit.
    /// </summary>
    public async Task ChooseAsync(TimeOnly? time)
    {
        await FoundAsync();
        var input = Input;
        if (!await input.IsEditableAsync())
        {
            throw new InvalidOperationException(
                "This field is read-only or disabled, so a time can't be typed into it.");
        }

        // Both boxes read the time in 24-hour form, with seconds only when it has them.
        var text = time is { } chosen ? chosen.ToString(chosen.Second == 0 && chosen.Millisecond == 0 ? "HH:mm"
            : "HH:mm:ss.FFF", CultureInfo.InvariantCulture) : "";
        if (await input.GetAttributeAsync("data-static") is not null)
        {
            await input.FillAsync(text);
            return;
        }

        // A prerendered field is replaced once the page is interactive, and would lose the time.
        await Assertions.Expect(input).ToHaveAttributeAsync("data-ready", "");
        await Commit.WaitAsync(input, async () =>
        {
            // Only text the box doesn't show raises a change, and the box may leave out seconds, showing 09:30 for
            // 09:30:15, so a time it already shows is typed with them.
            var shown = await input.InputValueAsync();
            if (time is { } typed && shown == text)
            {
                text = typed.ToString("HH:mm:ss.FFF", CultureInfo.InvariantCulture);
            }

            await input.FillAsync(text);
            await FieldCommit.LeaveAsync(input);
            return shown != text;
        });
    }

    /// <summary>Types this text in the box as it is and leaves it, which commits it, and waits until the field has
    /// answered, so a test can enter text the field can't read, such as <c>25:99</c>, and see its error. A static page's
    /// field is the browser's own time box, which takes only times, so it throws, as a read-only or disabled one does.
    /// </summary>
    public async Task EnterAsync(string text)
    {
        await FoundAsync();
        var input = Input;
        if (await input.GetAttributeAsync("data-static") is not null)
        {
            throw new InvalidOperationException("This field renders as the browser's own time box on a static page, "
                + "which takes only times; render it on an interactive page to type text into it.");
        }

        if (!await input.IsEditableAsync())
        {
            throw new InvalidOperationException(
                "This field is read-only or disabled, so a time can't be typed into it.");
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

    /// <summary>The time the field holds, or null when it has none.</summary>
    public async Task<TimeOnly?> ValueAsync()
    {
        await FoundAsync();
        return (await Input.GetAttributeAsync("data-value") ?? await Input.InputValueAsync()) is { Length: > 0 } text
            ? TimeOnly.ParseExact(text, ["HH:mm", "HH:mm:ss", "HH:mm:ss.FFF"], CultureInfo.InvariantCulture) : null;
    }
}
