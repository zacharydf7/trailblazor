namespace Trailblazor.BrowserTests;

public class BlobStreamTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Read(IPage page) => page.GetByRole(AriaRole.Status, new() { Name = "Read", Exact = true });

    // The host keeps Blazor Server's default limit of 32 KB for a message from the browser.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InvokeBlobAsync_ShouldReadAFiveMegabyteBlob_WhenOnTheServerOrInWebAssembly(string browser)
    {
        foreach (var mode in new[] { "server", "webassembly" })
        {
            var page = await OpenAsync(browser, $"/blob-stream?mode={mode}");

            await page.GetByRole(AriaRole.Button, new() { Name = "Read", Exact = true }).ClickAsync();

            await Expect(Read(page)).ToHaveTextAsync("5000000 bytes, in order", new() { Timeout = 30_000 });
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InvokeBlobAsync_ShouldRefuseTheBlob_WhenLargerThanAllowed(string browser)
    {
        var page = await OpenAsync(browser, "/blob-stream?mode=server");

        await page.GetByRole(AriaRole.Button, new() { Name = "Read over the limit" }).ClickAsync();

        await Expect(Read(page)).ToHaveTextAsync("refused");
    }
}
