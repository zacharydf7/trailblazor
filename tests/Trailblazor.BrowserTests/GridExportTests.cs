using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class GridExportTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // The page has other grids with an Export menu.
    private static async Task<IDownload> ExportAsync(IPage page, string item) =>
        await page.RunAndWaitForDownloadAsync(() => page.Tb().Menu(page.Locator("[data-part=grid]")
            .Filter(new() { Has = page.GetByLabel("Trail list", new() { Exact = true }) })
            .GetByRole(AriaRole.Button, new() { Name = "Export", Exact = true })).ChooseAsync(item));

    // WebKit on Linux suggests a file's name with each space turned into an underscore.
    private static string Named(string name, string browser) =>
        browser == "webkit" && OperatingSystem.IsLinux() ? name.Replace(' ', '_') : name;

    private static async Task<byte[]> ContentOf(IDownload download)
    {
        await using var stream = await download.CreateReadStreamAsync();
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);
        return copy.ToArray();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ExportMenu_ShouldDownloadTheFilteredRowsOfEveryPage_WhenCsvIsChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        await page.Tb().Grid("Trail list").FilterAsync("Region", "valley");

        var download = await ExportAsync(page, "CSV");

        Assert.Equal(Named("Trail list.csv", browser), download.SuggestedFilename);
        var lines = System.Text.Encoding.UTF8.GetString(await ContentOf(download)).TrimStart('\uFEFF').Split("\r\n");
        Assert.Equal("Name,Region,Length in kilometers,Last hiked,Effort", lines[0]);
        Assert.Equal(["Cedar Flats", "Fern Gully"], lines[1..^1].Select(line => line.Split(',')[0]));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ExportMenu_ShouldDownloadAWorkbook_WhenExcelIsChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");

        var download = await ExportAsync(page, "Excel");

        Assert.Equal(Named("Trail list.xlsx", browser), download.SuggestedFilename);
        Assert.Equal("PK"u8.ToArray(), (await ContentOf(download))[..2]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ExportMenu_ShouldDownloadAPdf_WhenPdfIsChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");

        var download = await ExportAsync(page, "PDF");

        Assert.Equal(Named("Trail list.pdf", browser), download.SuggestedFilename);
        Assert.Equal("%PDF-1.4"u8.ToArray(), (await ContentOf(download))[..8]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Print_ShouldShowTheRowsWithoutTheControls_WhenThePageIsPrinted(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var grid = page.Locator("[data-part=grid]")
            .Filter(new() { Has = page.GetByLabel("Trail list", new() { Exact = true }) });
        await Expect(grid.Locator("[data-part=pager]")).ToBeVisibleAsync();

        await page.EmulateMediaAsync(new() { Media = Media.Print });

        await Expect(grid.Locator("[data-part=toolbar]")).ToBeHiddenAsync();
        await Expect(grid.Locator("[data-part=pager]")).ToBeHiddenAsync();
        await Expect(grid.GetByRole(AriaRole.Row)).Not.ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Print_ShouldGrowAGridWithAHeightButKeepAVirtualizedOnesBox_WhenThePageIsPrinted(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        ILocator Box(string name) => page.Locator("[data-part=grid]")
            .Filter(new() { Has = page.GetByLabel(name, new() { Exact = true }) }).Locator("[data-part=scroll]");
        // The fade's attribute is set and read in one script, so the box's resize can't clear it in between.
        const string Read = "box => { box.setAttribute('data-more-right', ''); const style = getComputedStyle(box); "
            + "return [style.maxBlockSize, style.maskImage, getComputedStyle(box.querySelector('thead')).position]; }";

        await page.EmulateMediaAsync(new() { Media = Media.Print });

        Assert.Equal(["none", "none", "static"], await Box("Trail markers").EvaluateAsync<string[]>(Read));
        Assert.Equal("auto", await Box("Readings").EvaluateAsync<string>("box => getComputedStyle(box).overflowY"));
    }
}
