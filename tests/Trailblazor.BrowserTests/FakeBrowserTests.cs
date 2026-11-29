using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class FakeBrowserTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseFakeBrowserAsync();

    private static ILocator Eyedropper(IPage page) =>
        page.GetByRole(AriaRole.Button, new() { Name = "Pick a color from the screen" });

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
    public async Task SetPickedColor_ShouldGiveTheEyedropperThatColor_WhenTheEyedropperIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/color-picker/palette");

        await page.Tb().Browser.SetPickedColorAsync("#336699");
        await Eyedropper(page).ClickAsync();

        await Expect(page.GetByText("Trail marker value: #336699")).ToBeVisibleAsync();
        Assert.Equal("#336699", await page.Tb().ColorPicker("Trail marker").ValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task UseFakeBrowser_ShouldCancelTheEyedropper_WhenNoColorIsSet(string browser)
    {
        var page = await OpenAsync(browser, "/examples/color-picker/palette");
        const string Open = "() => new EyeDropper().open().then(result => result.sRGBHex, error => error.name)";

        var first = await page.EvaluateAsync<string>(Open);
        await page.Tb().Browser.SetPickedColorAsync("#336699");
        await page.Tb().Browser.SetPickedColorAsync(null);
        var second = await page.EvaluateAsync<string>(Open);

        Assert.Equal<string[]>(["AbortError", "AbortError"], [first, second]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task UseFakeBrowser_ShouldRecordTheSavedFile_WhenTheAppSaves(string browser)
    {
        var page = await OpenAsync(browser, "/browser");

        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();

        await Expect(page.GetByTestId("result")).ToHaveTextAsync("saved True");
        var save = Assert.Single(await page.Tb().Browser.SavesAsync());
        Assert.Equal(("notes.txt", "Pack water and a map."), (save.FileName, save.Text));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SetCancelsSave_ShouldTellTheAppTheSaveWasCanceled_WhenTheAppSaves(string browser)
    {
        var page = await OpenAsync(browser, "/browser");

        await page.Tb().Browser.SetCancelsSaveAsync(true);
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();

        await Expect(page.GetByTestId("result")).ToHaveTextAsync("saved False");
        Assert.Empty(await page.Tb().Browser.SavesAsync());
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
