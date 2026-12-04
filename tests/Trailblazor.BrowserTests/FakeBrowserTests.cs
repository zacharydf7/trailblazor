using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class FakeBrowserTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseFakeBrowserAsync();

    private static ILocator Eyedropper(IPage page) =>
        page.GetByRole(AriaRole.Button, new() { Name = "Pick a color from the screen" });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task UseFakeBrowser_ShouldRecordAClipboardWrite_WhenTheAppWritesAnItem(string browser)
    {
        var page = await OpenAsync(browser, "/examples/copy-button/basic");

        await page.EvaluateAsync("""
            () => navigator.clipboard.write([
                new ClipboardItem({ 'text/plain': new Blob(['Ridge loop'], { type: 'text/plain' }) })])
            """);

        Assert.Equal(["Ridge loop"], await page.Tb().Browser.CopiedAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CopyAsync_ShouldReturnTheResponse_WhenTheAiPromptCopiesIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/ai-prompt/basic");
        var prompt = page.Tb().AiPrompt("Ask about the ridge trail");
        await prompt.PromptAsync("What should I pack?");
        var answer = "Two liters of water, a rain shell and the map. The ridge has no shade after noon, so add a hat.";

        var copied = await prompt.CopyAsync();

        Assert.Equal(answer, copied);
        Assert.Equal([answer], await page.Tb().Browser.CopiedAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task UseFakeBrowser_ShouldLeaveDownloadsToPlaywright_WhenTheGridExports(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid/export");

        var download = await page.RunAndWaitForDownloadAsync(() => page.Tb().Menu("Export").ChooseAsync("CSV"));

        await using var stream = await download.CreateReadStreamAsync();
        using var reader = new StreamReader(stream);
        var headings = await reader.ReadLineAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Name,Region,Length in kilometers,Last hiked,Effort", headings);
        Assert.Empty(await page.Tb().Browser.SavesAsync());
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

        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();

        await Expect(page.GetByTestId("result")).ToHaveTextAsync("saved True");
        var save = Assert.Single(await page.Tb().Browser.SavesAsync());
        Assert.Equal(("notes.txt", "Pack water and a map."), (save.FileName, save.Text));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SetCancelsSave_ShouldTellTheAppTheSaveWasCanceled_WhenTheAppSaves(string browser)
    {
        var page = await OpenAsync(browser, "/browser");

        await page.Tb().Browser.SetCancelsSaveAsync(true);
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();

        await Expect(page.GetByTestId("result")).ToHaveTextAsync("saved False");
        Assert.Empty(await page.Tb().Browser.SavesAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SavesAsync_ShouldReadWhatTheDialogOffered_WhenTheAppSavesWithOptions(string browser)
    {
        var page = await OpenAsync(browser, "/browser");

        await page.GetByRole(AriaRole.Button, new() { Name = "Save a spreadsheet" }).ClickAsync();

        await Expect(page.GetByTestId("result")).ToHaveTextAsync("saved True");
        var save = Assert.Single(await page.Tb().Browser.SavesAsync());
        var type = Assert.Single(save.Types);
        Assert.Equal("Spreadsheet", type.Description);
        Assert.Equal([".csv"], type.Accept["text/csv"]);
        Assert.True(save.ExcludeAcceptAll);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task UseFakeBrowser_ShouldRecordEachFileSavedInTheFolder_WhenTheAppPicksOne(string browser)
    {
        var page = await OpenAsync(browser, "/browser");

        await page.GetByRole(AriaRole.Button, new() { Name = "Save to a folder" }).ClickAsync();

        await Expect(page.GetByTestId("result")).ToHaveTextAsync("saved in Exports");
        Assert.Equal([("one.txt", "Day one"), ("two.txt", "Day two")],
            (await page.Tb().Browser.FolderSavesAsync()).Select(save => (save.FileName, save.Text)));
        Assert.Empty(await page.Tb().Browser.SavesAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SetFolderName_ShouldNameTheFolderOrCancelIt_WhenSet(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        var saveToFolder = page.GetByRole(AriaRole.Button, new() { Name = "Save to a folder" });

        await page.Tb().Browser.SetFolderNameAsync("Trips");
        await saveToFolder.ClickAsync();
        await Expect(page.GetByTestId("result")).ToHaveTextAsync("saved in Trips");
        await page.Tb().Browser.SetFolderNameAsync(null);
        await saveToFolder.ClickAsync();

        await Expect(page.GetByTestId("result")).ToHaveTextAsync("can pick True, no folder");
        Assert.Equal(2, (await page.Tb().Browser.FolderSavesAsync()).Count);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Browser_ShouldThrow_WhenThePageHasNoFakeBrowser(string browser)
    {
        var page = await OpenAsync(browser, "/examples/copy-button/basic");
        // The fake was added only to the first page.
        var other = await page.Context.NewPageAsync();
        await other.GotoAsync(page.Url);

        await Assert.ThrowsAsync<InvalidOperationException>(() => other.Tb().Browser.CopiedAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SavesAsync_ShouldReadEveryByte_WhenTheFileIsNotText(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        byte[] bytes = [0, 127, 128, 233, 255];

        await page.EvaluateAsync("""
            async bytes => {
                const file = await showSaveFilePicker({ suggestedName: 'map.bin' });
                const writer = (await file.createWritable()).getWriter();
                await writer.write(new Uint8Array(bytes));
                await writer.close();
            }
            """, bytes.Select(value => (int)value).ToArray());

        var save = Assert.Single(await page.Tb().Browser.SavesAsync());
        Assert.Equal(("map.bin", "007F80E9FF"), (save.FileName, Convert.ToHexString(save.Content)));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CopyAsync_ShouldReturnNull_WhenThePageHasNoFakeBrowser(string browser)
    {
        var page = await OpenAsync(browser, "/examples/copy-button/basic");
        var other = await page.Context.NewPageAsync();
        await other.GotoAsync(page.Url);

        Assert.Null(await other.Tb().CopyButton().CopyAsync());
    }
}
