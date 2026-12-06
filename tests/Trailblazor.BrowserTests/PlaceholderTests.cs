namespace Trailblazor.BrowserTests;

public class PlaceholderTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Placeholder_ShouldTakeTheSelectsMutedTextColor_WhenATextFieldShowsOne(string browser)
    {
        var page = await OpenAsync(browser, "/placeholders");
        var input = page.GetByLabel("Trail");
        var select = page.Locator(".tb-select__placeholder");
        await Expect(select).ToHaveTextAsync("Any region");

        foreach (var theme in new[] { "light", "dark" })
        {
            await SetThemeAsync(page, theme);
            var placeholder = await input.EvaluateAsync<string[]>("""
                input => [getComputedStyle(input, '::placeholder').color, getComputedStyle(input, '::placeholder').opacity]
                """);
            var muted = await select.EvaluateAsync<string>("part => getComputedStyle(part).color");

            Assert.Equal([muted, "1"], placeholder);
            Assert.NotEqual(await input.EvaluateAsync<string>("input => getComputedStyle(input).color"), muted);
        }
    }
}
