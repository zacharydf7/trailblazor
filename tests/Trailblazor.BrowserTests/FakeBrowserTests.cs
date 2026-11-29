using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class FakeBrowserTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseFakeBrowserAsync();

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task UseFakeBrowser_ShouldRecordACopy_WhenTheContextHasNoClipboardPermission(string browser)
    {
        var page = await OpenAsync(browser, "/examples/copy-button/basic");
        var copy = page.Tb().CopyButton();

        await copy.CopyAsync();

        Assert.Equal(["dotnet add package Trailblazor"], await page.Tb().Browser.CopiedAsync());
        await Expect(copy.Element).ToHaveTextAsync("Copied");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Browser_ShouldThrow_WhenThePageHasNoFakeBrowser(string browser)
    {
        var page = await OpenAsync(browser, "/examples/copy-button/basic");
        // The fake was added to the first page alone.
        var other = await page.Context.NewPageAsync();
        await other.GotoAsync(page.Url);

        await Assert.ThrowsAsync<InvalidOperationException>(() => other.Tb().Browser.CopiedAsync());
    }
}
