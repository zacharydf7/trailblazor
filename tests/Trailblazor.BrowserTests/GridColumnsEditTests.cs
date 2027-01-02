using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The grid has an editable column, twenty that aren't, another editable one, twenty more, and the last editable one.
public class GridColumnsEditTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldReachEveryFieldAndTheRowsButtons_WhenTheirColumnsAreOutOfView(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await StartEditAsync(page, "Name");

        await page.Keyboard.PressAsync("Tab");
        await Expect(Field(page, "Crew")).ToBeFocusedAsync();
        await Expect(Field(page, "Crew")).ToBeInViewportAsync(new() { Ratio = 1 });
        await page.Keyboard.TypeAsync("Kim");
        await page.Keyboard.PressAsync("Tab");
        await Expect(Field(page, "Camp")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(Row(page).Locator("[data-part=row-save]")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Tab");
        await Expect(Field(page, "Name")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(Cell(page, "Name")).ToBeFocusedAsync();
        await page.Locator("[data-part=scroll]").EvaluateAsync("box => box.scrollLeft = 21 * 160");
        await Expect(Cell(page, "Crew")).ToHaveTextAsync("Kim");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldShowAndFocusTheFieldToFix_WhenItsColumnIsOutOfView(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await StartEditAsync(page, "Name");
        await Field(page, "Name").FillAsync("Ridge camp");

        await page.Keyboard.PressAsync("Enter");

        await Expect(Field(page, "Crew")).ToBeFocusedAsync();
        await Expect(Cell(page, "Crew").GetByText("Name the crew.")).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scroll_ShouldKeepTheEditAndItsFocus_WhenTheFieldGoesOutOfView(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await StartEditAsync(page, "Name");
        await Field(page, "Name").FillAsync("Ridge");

        await page.Locator("[data-part=scroll]").EvaluateAsync("box => box.scrollLeft = 30 * 160");
        await Expect(page.Locator("th[data-column=b8]")).ToHaveCountAsync(1);
        await Expect(page.Locator("th[data-column=a0]")).ToHaveCountAsync(0);

        await Expect(Field(page, "Name")).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync(" camp");
        await Expect(Field(page, "Name")).ToHaveValueAsync("Ridge camp");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AddRowAsync_ShouldFocusTheNewRowsFirstField_WhenItsColumnIsOutOfView(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.Locator("[data-part=scroll]").EvaluateAsync("box => box.scrollLeft = 30 * 160");
        await Expect(page.Locator("th[data-column=Name]")).ToHaveCountAsync(0);

        var grid = page.Tb().Grid("Stations");
        await grid.AddRowAsync();

        await Expect(grid.NewRow.Locator("td[data-column=Name] input")).ToBeFocusedAsync();
        await Expect(grid.NewRow.Locator("td[data-column=Name] input")).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldEditTheNextEditableCell_WhenItsColumnIsOutOfViewInAGridThatEditsByCell(string browser)
    {
        var page = await OpenReadyAsync(browser, "?cells=true");
        await StartEditAsync(page, "Name");

        await page.Keyboard.PressAsync("Tab");

        await Expect(Field(page, "Crew")).ToBeFocusedAsync();
        await Expect(Field(page, "Crew")).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldGiveFocusBackToTheCell_WhenItHasScrolledOutOfView(string browser)
    {
        var page = await OpenReadyAsync(browser, "?cells=true");
        await StartEditAsync(page, "Name");
        await Field(page, "Name").FillAsync("Ridge camp");
        await page.Locator("[data-part=scroll]").EvaluateAsync("box => box.scrollLeft = 30 * 160");
        await Expect(page.Locator("th[data-column=a0]")).ToHaveCountAsync(0);

        await page.Keyboard.PressAsync("Enter");

        await Expect(Cell(page, "Name")).ToBeFocusedAsync();
        await Expect(Cell(page, "Name")).ToHaveTextAsync("Ridge camp");
        await Expect(Cell(page, "Name")).ToBeInViewportAsync();
    }

    private async Task<IPage> OpenReadyAsync(string browser, string query = "")
    {
        var page = await OpenAsync(browser, "/grid-columns-edit" + query);
        await Expect(page.Locator("[data-part=grid]")).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    private static ILocator Row(IPage page) => page.Locator("tr[data-key='1']");

    private static ILocator Cell(IPage page, string column) => Row(page).Locator($"td[data-column={column}]");

    private static ILocator Field(IPage page, string column) => Cell(page, column).Locator("input");

    private static async Task StartEditAsync(IPage page, string column)
    {
        await Cell(page, column).ClickAsync();
        await page.Keyboard.PressAsync("F2");
        await Expect(Field(page, column)).ToBeFocusedAsync();
    }
}
