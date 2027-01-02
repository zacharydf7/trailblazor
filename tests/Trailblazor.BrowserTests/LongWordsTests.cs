namespace Trailblazor.BrowserTests;

public class LongWordsTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Messages_ShouldBreakAWordToFit_WhenItIsLongerThanALine(string browser)
    {
        var page = await OpenAsync(browser, "/long-words", new()
        {
            ViewportSize = new() { Width = 320, Height = 800 }, ReducedMotion = ReducedMotion.Reduce,
        });

        await ShouldFitAsync(".tb-alert__content", ".tb-banner__message", ".tb-empty-state", ".tb-field__helper",
            ".tb-field__error");

        await Button("Hint").FocusAsync();
        await ShouldFitAsync(".tb-tooltip:popover-open");

        await Button("About").ClickAsync();
        await ShouldFitAsync(".tb-popover__panel:popover-open");
        await page.Keyboard.PressAsync("Escape");

        await Button("Toast").ClickAsync();
        await ShouldFitAsync(".tb-toast__body");

        await Button("Delete").ClickAsync();
        await ShouldFitAsync(".tb-dialog__title", ".tb-dialog__message");
        await page.Keyboard.PressAsync("Escape");

        await Button("Details").ClickAsync();
        await ShouldFitAsync(".tb-dialog__body");

        ILocator Button(string name) => page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

        async Task ShouldFitAsync(params string[] parts)
        {
            foreach (var part in parts)
            {
                var box = page.Locator(part);
                await Expect(box).ToBeVisibleAsync();
                await Expect(box).ToContainTextAsync("annual_report");
                Assert.True(await box.EvaluateAsync<bool>("""
                    box => box.scrollWidth <= box.clientWidth && box.getBoundingClientRect().right <= innerWidth
                    """), $"{part} overflows its box or runs past the page's edge.");
            }
        }
    }
}
