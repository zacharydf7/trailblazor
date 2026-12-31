namespace Trailblazor.PdfViewer.Contract;

/// <summary>
/// Drives the test host, either in a real browser or rendered in bUnit with a fake viewer, so that one scenario can
/// run against both and show that the fake behaves like the real viewer.
/// </summary>
public interface IViewerDriver
{
    /// <summary>
    /// Opens the three-page letter.pdf in the layout the scenario runs in, with extra query options such as
    /// <c>confirmDraw=true</c>. Each page's text is "Page 1 sample text" and so on.
    /// </summary>
    Task OpenAsync(string options = "");

    /// <summary>Clicks one of the test host's own controls by its test ID.</summary>
    Task ClickAsync(string testId);

    Task WaitForToolAsync(PdfTool tool, string? kind = null);

    /// <summary>Draws a rectangle, and returns the ID of the region or draft it made.</summary>
    Task<string> DrawAsync(PageRect rect);

    Task DragRegionByAsync(string id, double deltaX, double deltaY);

    Task ClickRegionAsync(string id);

    Task ClickEmptyPageAsync();

    /// <summary>Focuses a region and presses Delete.</summary>
    Task PressDeleteAsync(string id);

    /// <summary>Focuses a region and presses Enter.</summary>
    Task PressSelectAsync(string id);

    /// <summary>Waits until one of the test host's controls shows this text.</summary>
    Task ExpectTextAsync(string testId, string text);

    Task ExpectCountsAsync(int regions, int drafts);
}

/// <summary>Scenarios that must play out the same in a browser and with the fake viewer.</summary>
public static class ViewerContract
{
    private static readonly PageRect Drawn = new(120, 160, 180, 160);

    private static readonly Dictionary<string, Func<IViewerDriver, Task>> Scenarios = new()
    {
        ["DrawWithKindedTool"] = async driver =>
        {
            await driver.OpenAsync();
            await ChooseDrawToolAsync(driver);
            var id = await driver.DrawAsync(Drawn);
            await driver.ExpectTextAsync("last-change", $"Added User {id}");
            await driver.ExpectTextAsync("last-kind", "heading");
            await driver.ExpectCountsAsync(regions: 1, drafts: 0);
        },
        ["KeepConfirmedDraft"] = async driver =>
        {
            await driver.OpenAsync("confirmDraw=true");
            await ChooseDrawToolAsync(driver);
            var id = await driver.DrawAsync(Drawn);
            await driver.ExpectCountsAsync(regions: 0, drafts: 1);
            await driver.ClickAsync("dialog-save");
            await driver.ExpectCountsAsync(regions: 1, drafts: 0);
            await driver.ExpectTextAsync("last-change", $"Added User {id}");
        },
        ["DiscardCanceledDraft"] = async driver =>
        {
            await driver.OpenAsync("confirmDraw=true");
            await ChooseDrawToolAsync(driver);
            await driver.DrawAsync(Drawn);
            await driver.ClickAsync("dialog-cancel");
            await driver.ExpectCountsAsync(regions: 0, drafts: 0);
            await driver.ExpectTextAsync("last-change", "");
        },
        ["DrawToolMovesRegionItIsPressedOn"] = async driver =>
        {
            await driver.OpenAsync();
            await driver.ClickAsync("add-region");
            await driver.ExpectTextAsync("last-change", "Added Api code-1");
            await ChooseDrawToolAsync(driver);
            await driver.DragRegionByAsync("code-1", 40, 20);
            await driver.ExpectTextAsync("last-change", "Updated User code-1");
            await driver.ExpectTextAsync("selected-region", "code-1");
            await driver.ExpectCountsAsync(regions: 1, drafts: 0);
        },
        ["DragSelectsAndMoves"] = async driver =>
        {
            await driver.OpenAsync();
            await driver.ClickAsync("add-region");
            await driver.ExpectTextAsync("last-change", "Added Api code-1");
            await driver.DragRegionByAsync("code-1", 40, 20);
            await driver.ExpectTextAsync("last-change", "Updated User code-1");
            await driver.ExpectTextAsync("selected-region", "code-1");
        },
        ["ClickSelectsThenClears"] = async driver =>
        {
            await driver.OpenAsync();
            await driver.ClickAsync("add-region");
            await driver.ClickRegionAsync("code-1");
            await driver.ExpectTextAsync("selected-ids", "code-1");
            await driver.ClickEmptyPageAsync();
            await driver.ExpectTextAsync("selected-region", "none");
            await driver.ExpectTextAsync("selected-ids", "");
        },
        ["DeleteKeyAsksApplication"] = async driver =>
        {
            await driver.OpenAsync("confirmDelete=true");
            await driver.ClickAsync("add-region");
            await driver.PressDeleteAsync("code-1");
            await driver.ExpectTextAsync("confirm-delete", "Delete code-1");
            await driver.ExpectCountsAsync(regions: 1, drafts: 0);
            await driver.ClickAsync("confirm-delete");
            await driver.ExpectCountsAsync(regions: 0, drafts: 0);
        },
        ["KeysSelectAndDeleteWithDrawTool"] = async driver =>
        {
            await driver.OpenAsync();
            await driver.ClickAsync("add-region");
            await driver.ExpectTextAsync("last-change", "Added Api code-1");
            await ChooseDrawToolAsync(driver);
            await driver.PressSelectAsync("code-1");
            await driver.ExpectTextAsync("selected-region", "code-1");
            await driver.PressDeleteAsync("code-1");
            await driver.ExpectTextAsync("last-change", "Removed User code-1");
            await driver.ExpectTextAsync("selected-region", "none");
            await driver.ExpectCountsAsync(regions: 0, drafts: 0);
        },
        ["NudgeFromCodeIsUserChange"] = async driver =>
        {
            await driver.OpenAsync();
            await driver.ClickAsync("add-region");
            await driver.ClickRegionAsync("code-1");
            await driver.ExpectTextAsync("selected-region", "code-1");
            await driver.ClickAsync("nudge-right");
            await driver.ExpectTextAsync("last-change", "Updated User code-1");
        },
        ["SearchStepsThroughMatchesAndWraps"] = async driver =>
        {
            await driver.OpenAsync();
            await driver.ClickAsync("search-sample");
            await driver.ExpectTextAsync("search-result", "1 of 3 on page 1");
            await driver.ClickAsync("next-match");
            await driver.ExpectTextAsync("search-result", "2 of 3 on page 2");
            await driver.ClickAsync("previous-match");
            await driver.ExpectTextAsync("search-result", "1 of 3 on page 1");
            await driver.ClickAsync("previous-match");
            await driver.ExpectTextAsync("search-result", "3 of 3 on page 3");
            await driver.ClickAsync("clear-search");
            await driver.ExpectTextAsync("search-result", "none");
        },
        ["BoundSelectionSelectsAddedRegion"] = async driver =>
        {
            await driver.OpenAsync();
            await driver.ClickAsync("add-selected-region");
            await driver.ExpectTextAsync("selected-ids", "code-1");
        },
    };

    /// <summary>Each scenario in each layout.</summary>
    public static TheoryData<string, PdfLayout> Cases =>
        [.. Scenarios.Keys.SelectMany(name => Enum.GetValues<PdfLayout>().Select(layout => (name, layout)))];

    /// <summary>The test host's query option for a layout.</summary>
    public static string LayoutOption(PdfLayout layout) =>
        layout == PdfLayout.SinglePage ? "layout=single-page" : "layout=continuous";

    public static Task RunAsync(string name, IViewerDriver driver) => Scenarios[name](driver);

    /// <summary>The test host's draw tool gives its regions the kind "heading".</summary>
    private static async Task ChooseDrawToolAsync(IViewerDriver driver)
    {
        await driver.ClickAsync("tool-draw");
        await driver.WaitForToolAsync(PdfTool.DrawRectangle, "heading");
    }
}
