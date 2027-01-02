using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class SlowSaveTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellEdit_ShouldLeaveFocusInTheFieldTheUserMovedTo_WhenItsSaveEnds(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var cell = await SaveACellAsync(page);

        await page.GetByLabel("Notes").ClickAsync();
        await FinishAsync(page);

        await Expect(Grid(page)).ToHaveAttributeAsync("data-edits", "1");
        await Expect(cell).ToHaveTextAsync("Fir Gap");
        await Expect(page.GetByLabel("Notes")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellEdit_ShouldLeaveFocusOnTheCellTheUserMovedTo_WhenItsSaveEnds(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        await SaveACellAsync(page);
        var other = Grid(page).Locator("tr[data-key='2'] td[data-column=Name]");

        await other.ClickAsync();
        await FinishAsync(page);

        await Expect(Grid(page)).ToHaveAttributeAsync("data-edits", "1");
        await Expect(other).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellEdit_ShouldLeaveFocusInTheFieldTheUserMovedTo_WhenItWasCanceledDuringItsSave(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var cell = await SaveACellAsync(page);
        await page.Keyboard.PressAsync("Escape");
        await Expect(cell).ToBeFocusedAsync();

        await page.GetByLabel("Notes").ClickAsync();
        await FinishAsync(page);

        await Expect(cell).ToHaveTextAsync("Fir Gap");
        await Expect(Grid(page)).ToHaveAttributeAsync("data-edits", "2");
        await Expect(page.GetByLabel("Notes")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellEdit_ShouldLeaveFocusInTheFieldTheUserMovedTo_WhenTheRowsLoadAgainAfterIt(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var springs = page.Tb().Grid("Springs").Element;
        await Expect(springs).ToHaveAttributeAsync("data-ready", "");
        var cell = springs.Locator("td[data-column=Name]");
        await cell.ClickAsync();
        await page.Keyboard.PressAsync("F2");
        await cell.Locator("input").FillAsync("Warm spring");
        await page.Keyboard.PressAsync("Enter");
        await Expect(cell).ToBeFocusedAsync();

        await page.GetByLabel("Notes").ClickAsync();
        await FinishAsync(page);

        await Expect(cell).ToHaveTextAsync("Warm spring");
        await Expect(springs).ToHaveAttributeAsync("data-edits", "1");
        await Expect(page.GetByLabel("Notes")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NewRow_ShouldLeaveFocusInTheFieldTheUserMovedTo_WhenItsSaveEnds(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var huts = page.Tb().Grid("Huts");
        await huts.AddRowAsync();
        await Expect(huts.NewRow.Locator("input")).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Birch hut");
        await page.Keyboard.PressAsync("Enter");
        await Expect(huts.Element).ToHaveAttributeAsync("data-saving", "");

        await page.GetByLabel("Notes").ClickAsync();
        await FinishAsync(page);

        await Expect(huts.Element).ToHaveAttributeAsync("data-edits", "1");
        await Expect(huts.Element.Locator("tr[data-key='3']")).ToContainTextAsync("Birch hut");
        await Expect(page.GetByLabel("Notes")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NewRow_ShouldLeaveFocusInTheFieldTheUserMovedTo_WhenTheRowsLoadAgainAfterIt(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var wells = await AddAWellAsync(page);

        await page.GetByLabel("Notes").ClickAsync();
        await FinishAsync(page);

        await Expect(wells).ToHaveAttributeAsync("data-edits", "1");
        await Expect(wells.Locator("tr[data-key='3']")).ToContainTextAsync("Birch well");
        await Expect(page.GetByLabel("Notes")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NewRow_ShouldLeaveFocusOnTheCellTheUserMovedTo_WhenTheRowsLoadAgainAfterIt(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var wells = await AddAWellAsync(page);

        await page.Keyboard.PressAsync("ArrowDown");
        var moved = wells.Locator("tr[data-key='2'] td[data-column=Name]");
        await Expect(moved).ToBeFocusedAsync();
        await FinishAsync(page);

        await Expect(wells).ToHaveAttributeAsync("data-edits", "1");
        await Expect(moved).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NewRow_ShouldTakeFocus_WhenTheRowsLoadAgainAndTheUserHasNotMovedOn(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var wells = await AddAWellAsync(page);

        await SwitchWindowsAsync(wells.Locator("td:focus"));
        await FinishAsync(page);

        await Expect(wells.Locator("tr[data-key='3'] td[data-column=Name]")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NewRow_ShouldLeaveFocusAndTheScrollWhereTheUserIs_WhenAScrolledDownVirtualGridLoadsAgain(
        string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var rivers = page.Tb().Grid("Rivers");
        var box = page.GetByRole(AriaRole.Grid, new() { Name = "Rivers" }).Locator("xpath=..");
        await Expect(rivers.Element.Locator("tr[data-key='1']")).ToBeVisibleAsync();
        await Expect(rivers.Element).ToHaveAttributeAsync("data-ready", "");
        await box.EvaluateAsync("box => box.scrollTop = 3000");
        await Expect(rivers.Element.Locator("tr[data-key='1']")).ToHaveCountAsync(0);
        await rivers.AddRowAsync();
        await Expect(rivers.NewRow.Locator("input")).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Birch river");
        await page.Keyboard.PressAsync("Enter");
        await Expect(rivers.NewRow).ToHaveCountAsync(0);
        var scrolled = await box.EvaluateAsync<double>("box => box.scrollTop");

        await page.GetByLabel("Notes").ClickAsync();
        await FinishAsync(page);

        await Expect(rivers.Element).ToHaveAttributeAsync("data-edits", "1");
        await Expect(page.GetByLabel("Notes")).ToBeFocusedAsync();
        Assert.Equal(scrolled, await box.EvaluateAsync<double>("box => box.scrollTop"), 50.0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NewRow_ShouldLeaveFocusToAKeyStillOnItsWay_WhenTheRowsOfAVirtualizedGridLoadAgainAfterIt(
        string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var rivers = page.Tb().Grid("Rivers");
        await Expect(rivers.Element.Locator("tr[data-key='1']")).ToBeVisibleAsync();
        await rivers.AddRowAsync();
        await Expect(rivers.NewRow.Locator("input")).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Birch river");
        await page.Keyboard.PressAsync("Enter");
        await Expect(rivers.NewRow).ToHaveCountAsync(0);

        await page.Keyboard.PressAsync("Control+End");
        await Expect(rivers.Element.Locator("tr[data-key='1']")).ToHaveCountAsync(0);
        await FinishAsync(page);

        await Expect(rivers.Element).ToHaveAttributeAsync("data-edits", "1");
        await Expect(rivers.Element.Locator("tr[data-key='200'] td[data-column=Name]")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldLeaveFocusInTheFieldTheUserMovedTo_WhenTheRowsLoadAgainAfterIt(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var ponds = await AddAPondAsync(page);

        await page.GetByLabel("Notes").ClickAsync();
        await FinishAsync(page);

        await Expect(ponds).ToHaveAttributeAsync("data-edits", "1");
        await Expect(ponds.Locator("tr[data-key='3']")).ToContainTextAsync("Birch pond");
        await Expect(page.GetByLabel("Notes")).ToBeFocusedAsync();
    }

    // A click that finishes the save would count as something the user did, so this one finishes by itself.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldGiveFocusToTheNewRow_WhenTheRowsLoadAgainAndTheUserHasDoneNothing(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save?finishes");
        var ponds = await AddAPondAsync(page);

        await Expect(ponds.Locator("tr[data-key='3'] td[data-column=Name]")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Edit_ShouldStayOpen_WhenTheUserOnlySwitchesWindows(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var huts = page.Tb().Grid("Huts");
        await huts.AddRowAsync();
        var name = huts.NewRow.Locator("input");
        await Expect(name).ToBeFocusedAsync();

        await SwitchWindowsAsync(name);
        await page.Keyboard.TypeAsync("Birch hut");
        await SwitchWindowsAsync(name);
        await page.Keyboard.PressAsync("Enter");
        await Expect(huts.Element).ToHaveAttributeAsync("data-saving", "");
        await SwitchWindowsAsync(name);
        await FinishAsync(page);

        await Expect(huts.Element).ToHaveAttributeAsync("data-edits", "1");
        await Expect(huts.Element.Locator("tr[data-key='3'] td[data-column=Name]")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellEdit_ShouldGiveFocusBackToItsCell_WhenItsSaveEndsWithFocusStillInTheEdit(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var cell = await SaveACellAsync(page);

        await FinishAsync(page);

        await Expect(Grid(page)).ToHaveAttributeAsync("data-edits", "1");
        await Expect(cell).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InPlaceEditor_ShouldLeaveFocusInTheFieldTheUserMovedTo_WhenItsSaveEnds(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var camp = await EditAsync(page, "Camp", "South");
        var notes = page.GetByLabel("Notes");
        await page.Keyboard.PressAsync("Enter");
        await Expect(camp.Locator("[data-part=save]")).ToHaveAttributeAsync("aria-busy", "true");

        await notes.ClickAsync();
        await FinishAsync(page);
        await Expect(camp.Locator("[data-part=display]")).ToContainTextAsync("South");

        await page.Keyboard.TypeAsync("Bring rope", new() { Delay = 30 });
        await Expect(notes).ToHaveValueAsync("Bring rope");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InPlaceEditor_ShouldLeaveFocusInTheFieldTheUserMovedTo_WhenASlowCheckRefusesTheDraft(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var lake = await EditAsync(page, "Lake", "Echo");
        var notes = page.GetByLabel("Notes");
        await page.Keyboard.PressAsync("Enter");
        await Expect(lake.Locator("[data-part=save]")).ToHaveAttributeAsync("aria-busy", "true");

        await notes.ClickAsync();
        await FinishAsync(page);
        await Expect(lake).ToContainTextAsync("No such lake.");

        await page.Keyboard.TypeAsync("Bring rope", new() { Delay = 30 });
        await Expect(notes).ToHaveValueAsync("Bring rope");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InPlaceEditor_ShouldGiveFocusToItsValue_WhenASaveFromItsButtonEnds(string browser)
    {
        var page = await OpenAsync(browser, "/slow-save");
        var camp = await EditAsync(page, "Camp", "South");
        await camp.Locator("[data-part=save]").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(camp.Locator("[data-part=save]")).ToHaveAttributeAsync("aria-busy", "true");

        await FinishAsync(page);

        await Expect(camp.Locator("[data-part=display]")).ToBeFocusedAsync();
    }

    private static ILocator Grid(IPage page) => page.Tb().Grid("Trails").Element;

    // Presses Enter on a new name and returns its cell, with the save waiting for FinishAsync.
    private static async Task<ILocator> SaveACellAsync(IPage page)
    {
        await Expect(Grid(page)).ToHaveAttributeAsync("data-ready", "");
        var cell = Grid(page).Locator("tr[data-key='1'] td[data-column=Name]");
        await cell.ClickAsync();
        await page.Keyboard.PressAsync("F2");
        await cell.Locator("input").FillAsync("Fir Gap");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Grid(page)).ToHaveAttributeAsync("data-saving", "");
        return cell;
    }

    private static async Task<ILocator> EditAsync(IPage page, string label, string draft)
    {
        var editor = page.Tb().InPlaceEditor(label).Element;
        await Expect(editor).ToHaveAttributeAsync("data-ready", "");
        await editor.Locator("[data-part=display]").ClickAsync();
        var field = editor.GetByRole(AriaRole.Textbox, new() { Name = label });
        await Expect(field).ToBeFocusedAsync();
        await field.FillAsync(draft);
        return editor;
    }

    // Saves a new well and waits for its edit to end. The rows are still loading again then, until FinishAsync.
    private static async Task<ILocator> AddAWellAsync(IPage page)
    {
        var wells = page.Tb().Grid("Wells");
        await wells.AddRowAsync();
        await Expect(wells.NewRow.Locator("input")).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Birch well");
        await page.Keyboard.PressAsync("Enter");
        await Expect(wells.NewRow).ToHaveCountAsync(0);
        return wells.Element;
    }

    // Saves a new pond from the grid's form, whose rows then load again until FinishAsync.
    private static async Task<ILocator> AddAPondAsync(IPage page)
    {
        await page.Tb().Grid("Ponds").AddRowAsync();
        await Expect(page.GetByRole(AriaRole.Dialog).GetByLabel("Name")).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Birch pond");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
        return page.Tb().Grid("Ponds").Element;
    }

    // A click sent from script leaves focus where it is.
    private static Task FinishAsync(IPage page) =>
        page.GetByRole(AriaRole.Button, new() { Name = "Finish saving" }).DispatchEventAsync("click");
}
