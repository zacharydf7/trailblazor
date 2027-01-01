using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

// Waits for the marks that say a component takes clicks and keys.
internal static class Ready
{
    private const string MarkedNearby = """
        ([element]) => {
            const marks = '[data-ready], [data-attach-on-use]';
            if (!element || element.matches(marks)) {
                return [];
            }

            const describe = (marked, place) => {
                const name = [...marked?.classList ?? []].find(name => name.startsWith('tb-'));
                return marked ? [`${marked.localName}${name ? `.${name}` : ''} ${place} it does`] : [];
            };
            return [...describe(element.querySelector(marks), 'inside'), ...describe(element.closest(marks), 'around')];
        }
        """;

    // A component a helper finds without listing the names of its kind. A hotkey's marker is never visible,
    // and neither is a closed palette's.
    public static Task FoundAsync(ILocator element, WaitForSelectorState state = WaitForSelectorState.Visible) =>
        VersionHint.WaitAsync(element.Page, () => element.WaitForAsync(new() { State = state }));

    // A component's script sets data-ready once it has attached, or the server once it handles events. A hotkey's holds
    // its keys.
    public static Task MarkedAsync(ILocator element, string mark = "") => VersionHint.WaitAsync(element.Page,
        () => Assertions.Expect(element).ToHaveAttributeAsync("data-ready", mark));

    // A button or link counts its clicks once the page is interactive.
    public static Task CountsClicksAsync(ILocator button) => VersionHint.WaitAsync(button.Page,
        () => Assertions.Expect(button).ToHaveAttributeAsync("data-clicks", new Regex(@"^\d+$")));

    // A date field gives its format once the box that reads typed dates is there.
    public static Task ReadsDatesAsync(ILocator field) => VersionHint.WaitAsync(field.Page,
        () => Assertions.Expect(field).ToHaveAttributeAsync("data-format", new Regex(".+")));

    // A trigger that waits for its first use, such as a move handle's menu, is marked once interactive and starts its
    // script on focus; blurring first makes sure a trigger that already has focus fires a focus event.
    public static Task StartedAsync(ILocator element) => VersionHint.WaitAsync(element.Page, async () =>
    {
        await element.Locator("xpath=self::*[@data-ready or @data-attach-on-use]")
            .WaitForAsync(new() { State = WaitForSelectorState.Attached });
        if (await element.GetAttributeAsync("data-attach-on-use") is not null)
        {
            // Focusing one that is still hidden, as in a tab panel that is opening, does nothing.
            await element.WaitForAsync();
            await element.BlurAsync();
            await element.FocusAsync();
        }

        // Any value counts, as a hotkey's keys do.
        await Assertions.Expect(element.Locator("xpath=self::*[@data-ready]")).ToBeAttachedAsync();
    });

    // Waits for the element a test gives, which may not be the one in its component that gets the mark.
    public static async Task GivenAsync(ILocator element)
    {
        try
        {
            await StartedAsync(element);
        }
        catch (TimeoutException error)
        {
            string[] marked;
            try
            {
                // A page that is stuck or loading has nothing to read, and the failure shouldn't wait for it.
                marked = await element.EvaluateAllAsync<string[]>(MarkedNearby).WaitAsync(TimeSpan.FromSeconds(2));
            }
            catch (Exception failure) when (failure is TimeoutException or PlaywrightException)
            {
                marked = [];
            }

            if (marked.Length == 0)
            {
                throw;
            }

            throw new TimeoutException($"{error.Message} The element given never gets data-ready, but "
                + $"{string.Join(", and ", marked)}. Give the element of the component to wait for.", error);
        }
    }
}
