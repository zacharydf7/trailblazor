using System.Globalization;
using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class GridEditKeysTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private async Task<IPage> OpenReadyAsync(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        await Expect(GridRoot(page)).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    private static ILocator Grid(IPage page) => page.GetByRole(AriaRole.Grid, new() { Name = "Trail edits" });

    private static ILocator GridRoot(IPage page) => page.Locator("[data-part=grid]").Filter(new() { Has = Grid(page) });

    private static ILocator Cell(IPage page, int row, string column) =>
        Grid(page).Locator($"tr[data-key='{row}'] td[data-column={column}]");

    private static ILocator Saved(IPage page) =>
        page.GetByRole(AriaRole.Status, new() { Name = "Last cell saved", Exact = true });

    private static async Task StartEditAsync(ILocator cell)
    {
        await cell.ClickAsync();
        await cell.Page.Keyboard.PressAsync("F2");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldStartAnEditThatF2LeavesAlone_WhenPressedOnAnEditableCell(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var cell = Cell(page, 3, "Name");
        await cell.ClickAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(cell.Locator("input")).ToBeFocusedAsync();
        await cell.Locator("input").FillAsync("Fir Gap");
        await page.Keyboard.PressAsync("F2");
        // An F2 that started the edit again would have saved the text first, which Escape couldn't take back.
        await page.Keyboard.PressAsync("Escape");

        await Expect(cell).ToBeFocusedAsync();
        await Expect(cell).ToHaveTextAsync("Cedar Flats");
    }

    // A hotkey doesn't fire for a key whose default is prevented.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task F2_ShouldFireNoHotkey_WhenItStartsAnEdit(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var cell = Cell(page, 3, "Name");
        await page.EvaluateAsync("() => window.addEventListener('keydown', event => window.used = event.defaultPrevented)");

        await StartEditAsync(cell);

        await Expect(cell.Locator("input")).ToBeFocusedAsync();
        Assert.True(await page.EvaluateAsync<bool>("window.used"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldFollowTheLinkInsteadOfEditing_WhenAnEditableCellHoldsOne(string browser)
    {
        Assert.SkipWhen(Popped, LeavesThePage);
        var page = await OpenAsync(browser, "/grid-edit-keys");
        var link = page.GetByRole(AriaRole.Link, new() { Name = "Linked text" });
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Note links" });
        var editor = grid.GetByRole(AriaRole.Textbox);
        await Expect(page.Locator("[data-part=grid]").Filter(new() { Has = grid })).ToHaveAttributeAsync("data-ready", "");
        await link.FocusAsync();
        await page.Keyboard.PressAsync("F2");
        await Expect(editor).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(editor).ToHaveCountAsync(0);
        await link.FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(page).ToHaveURLAsync(new Regex("#followed$"));
        await Expect(editor).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CtrlEnter_ShouldBeLeftToThePage_WhenPressedOnAnEditableCell(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var cell = Cell(page, 3, "Name");
        await page.EvaluateAsync("() => window.addEventListener('keydown', event => window.used = event.defaultPrevented)");
        await cell.ClickAsync();

        await page.Keyboard.PressAsync("Control+Enter");

        Assert.False(await page.EvaluateAsync<bool>("window.used"));
        await Expect(cell.Locator("input")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EditButton_ShouldOpenTheRowsNameForEditing_WhenClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Trail names" });
        await Expect(page.Locator("[data-part=grid]").Filter(new() { Has = grid }))
            .ToHaveAttributeAsync("data-ready", "");
        var name = grid.Locator("tr[data-key='2'] td[data-column=Name]");

        await grid.GetByRole(AriaRole.Button, new() { Name = "Edit Eagle Ridge traverse" }).ClickAsync();

        await Expect(name.Locator("input")).ToBeFocusedAsync();
        await name.Locator("input").FillAsync("Eagle Ridge loop");
        await page.Keyboard.PressAsync("Enter");
        await Expect(name).ToHaveTextAsync("Eagle Ridge loop");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldStartTheEditWithWhatWasTyped_WhenPressedOnATextCell(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var cell = Cell(page, 3, "Name");
        await cell.ClickAsync();

        await page.Keyboard.TypeAsync("Fir Gap");

        await Expect(cell.Locator("input")).ToBeFocusedAsync();
        await Expect(cell.Locator("input")).ToHaveValueAsync("Fir Gap");
        await page.Keyboard.PressAsync("Enter");
        await Expect(cell).ToHaveTextAsync("Fir Gap");
        await Expect(Saved(page)).ToHaveTextAsync("Saved Name of Fir Gap.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldStartTheEditWithWhatWasTyped_WhenPressedOnANumberCell(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var cell = Cell(page, 1, "LengthKm");
        await cell.ClickAsync();

        await page.Keyboard.PressAsync("7");

        await Expect(cell.GetByRole(AriaRole.Spinbutton)).ToBeFocusedAsync();
        await Expect(cell.GetByRole(AriaRole.Spinbutton)).ToHaveValueAsync("7");
        await page.Keyboard.PressAsync("Enter");
        await Expect(cell).ToHaveTextAsync("7.0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldKeepAMinusSign_WhenTheNumberComesAfterTheFieldIsDrawn(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var cell = Cell(page, 1, "LengthKm");
        await cell.ClickAsync();

        await page.Keyboard.PressAsync("-");
        await Expect(cell.GetByRole(AriaRole.Spinbutton)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("5");

        await Expect(cell.GetByRole(AriaRole.Spinbutton)).ToHaveValueAsync("-5");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldStartTheEditWithTheAsciiDigit_WhenANumberCellGetsAnotherScripts(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var cell = Cell(page, 1, "LengthKm");
        await cell.ClickAsync();

        // Playwright presses only the keys of a US keyboard. Both are pressed before the server draws the editor.
        await cell.EvaluateAsync("""
            cell => ['٫', '٥'].forEach(key =>
                cell.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true })))
            """);

        await Expect(cell.GetByRole(AriaRole.Spinbutton)).ToHaveValueAsync(new Regex(@"^0?\.5$"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldJustOpenTheEdit_WhenTheCellsFieldTakesNoText(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var choice = Cell(page, 1, "Difficulty");
        var yesNo = Cell(page, 1, "Open");

        await choice.ClickAsync();
        await page.Keyboard.PressAsync("h");
        await Expect(choice.GetByRole(AriaRole.Combobox)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        // Focus comes back to the cell only after the server hears the render landed, which a slow link delays.
        await Expect(choice).ToBeFocusedAsync();
        await Expect(choice).ToHaveTextAsync("Easy");

        await yesNo.ClickAsync();
        await page.Keyboard.PressAsync("n");
        await Expect(yesNo.GetByRole(AriaRole.Checkbox)).ToBeFocusedAsync();
        await Expect(yesNo.GetByRole(AriaRole.Checkbox)).ToBeCheckedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldLeaveTheCellAlone_WhenAModifierIsHeld(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var cell = Cell(page, 3, "Name");
        await cell.ClickAsync();

        await page.Keyboard.PressAsync("Control+b");
        await page.Keyboard.PressAsync("Alt+b");

        // F2 makes a trip to the server, so an edit the keys had started would have opened by the time this one shows.
        await page.Keyboard.PressAsync("F2");
        await Expect(cell.Locator("input")).ToBeFocusedAsync();
        await Expect(cell.Locator("input")).ToHaveValueAsync("Cedar Flats");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldSelectTheRowAndNotEdit_WhenSpaceIsPressed(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var cell = Cell(page, 3, "Name");
        // A click could land on the pinned checkbox column if scrolling the cell into view put it underneath.
        await cell.FocusAsync();
        await Expect(cell.Locator("xpath=..")).ToHaveAttributeAsync("aria-selected", "false");

        await page.Keyboard.PressAsync(" ");

        await Expect(cell.Locator("xpath=..")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(cell.Locator("[data-part=editor]")).ToHaveCountAsync(0);
        await Expect(cell).ToBeFocusedAsync();
    }

    // Pressed as soon as the field is gone, before the server's own word on focus arrives a round trip later.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Arrow_ShouldMoveOnFromTheSavedCell_WhenPressedJustAfterEnter(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var name = Cell(page, 1, "Name");
        var edits = await SavesAsync(page);
        await StartEditAsync(name);
        await name.Locator("input").FillAsync("Pine loop");

        await page.Keyboard.PressAsync("Enter");
        await Expect(name.Locator("[data-part=editor]")).ToHaveCountAsync(0);
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(GridRoot(page)).ToHaveAttributeAsync("data-edits", $"{edits + 1}");

        await Expect(Cell(page, 2, "Name")).ToBeFocusedAsync();
        await Expect(name).ToHaveTextAsync("Pine loop");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldLeaveTheGrid_WhenPressedJustAfterEnter(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var name = Cell(page, 1, "Name");
        var edits = await SavesAsync(page);
        await StartEditAsync(name);
        await name.Locator("input").FillAsync("Pine loop");

        await page.Keyboard.PressAsync("Enter");
        await Expect(name.Locator("[data-part=editor]")).ToHaveCountAsync(0);
        await page.Keyboard.PressAsync("Tab");
        await Expect(GridRoot(page)).ToHaveAttributeAsync("data-edits", $"{edits + 1}");

        await Expect(Grid(page).Locator(":focus")).ToHaveCountAsync(0);
        await Expect(name).ToHaveTextAsync("Pine loop");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Click_ShouldKeepFocusWhereItLands_WhenItComesJustAfterEnter(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var name = Cell(page, 1, "Name");
        var length = Cell(page, 3, "LengthKm");
        var edits = await SavesAsync(page);
        await StartEditAsync(name);
        await name.Locator("input").FillAsync("Pine loop");

        await page.Keyboard.PressAsync("Enter");
        await Expect(name.Locator("[data-part=editor]")).ToHaveCountAsync(0);
        await length.ClickAsync();
        await Expect(GridRoot(page)).ToHaveAttributeAsync("data-edits", $"{edits + 1}");

        await Expect(length).ToBeFocusedAsync();
    }

    // How many edits the grid has ended, which counts one more once a save and the focus after it are done.
    private static async Task<int> SavesAsync(IPage page) =>
        int.Parse((await GridRoot(page).GetAttributeAsync("data-edits"))!, CultureInfo.InvariantCulture);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldSaveAndOpenTheNextCell_WhenPressedInACellsEdit(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var name = Cell(page, 3, "Name");
        var length = Cell(page, 3, "LengthKm");
        await StartEditAsync(name);
        await name.Locator("input").FillAsync("Fir Gap");

        await page.Keyboard.PressAsync("Tab");

        await Expect(length.GetByRole(AriaRole.Spinbutton)).ToBeFocusedAsync();
        await Expect(name).ToHaveTextAsync("Fir Gap");
        await Expect(Saved(page)).ToHaveTextAsync("Saved Name of Fir Gap.");
        await Expect(name.Locator("[data-part=editor]")).ToHaveCountAsync(0);
        await Expect(length.GetByRole(AriaRole.Spinbutton)).ToBeFocusedAsync();

        // The next save starts from the row as the last one left it.
        await length.GetByRole(AriaRole.Spinbutton).FillAsync("8");
        await page.Keyboard.PressAsync("Enter");
        await Expect(length).ToHaveTextAsync("8.0");
        await Expect(name).ToHaveTextAsync("Fir Gap");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldSaveAndOpenThePreviousCell_WhenPressedWithShift(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var name = Cell(page, 3, "Name");
        var length = Cell(page, 3, "LengthKm");
        await StartEditAsync(length);
        await length.GetByRole(AriaRole.Spinbutton).FillAsync("8");

        await page.Keyboard.PressAsync("Shift+Tab");

        await Expect(name.Locator("input")).ToBeFocusedAsync();
        await Expect(length).ToHaveTextAsync("8.0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldGoOnToTheNextRow_WhenPressedInARowsLastEditableCell(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await StartEditAsync(Cell(page, 1, "Open"));
        await Expect(Cell(page, 1, "Open").GetByRole(AriaRole.Checkbox)).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Tab");
        await Expect(Cell(page, 2, "Name").Locator("input")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Cell(page, 1, "Open").GetByRole(AriaRole.Checkbox)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldGoOnFromAChoice_WhenItsListIsClosed(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var choice = Cell(page, 1, "Difficulty");
        await StartEditAsync(choice);
        await Expect(choice.GetByRole(AriaRole.Combobox)).ToHaveAttributeAsync("data-ready", "");

        await page.Keyboard.PressAsync("Tab");

        await Expect(Cell(page, 1, "Open").GetByRole(AriaRole.Checkbox)).ToBeFocusedAsync();
        await Expect(choice.Locator("[data-part=editor]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellEdit_ShouldSaveAChoiceClickedInItsList_WhenTheListIsOpen(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var cell = Cell(page, 2, "Difficulty");

        await cell.DblClickAsync();
        // A click opens the editor's list only after its script attaches, which a slow link delays.
        await Expect(cell.GetByRole(AriaRole.Combobox)).ToHaveAttributeAsync("data-ready", "");
        await cell.GetByRole(AriaRole.Combobox).ClickAsync();
        await cell.GetByRole(AriaRole.Option, new() { Name = "Moderate" }).ClickAsync();

        await Expect(Saved(page)).ToHaveTextAsync("Saved Difficulty of Eagle Ridge traverse.");
        await Expect(cell).ToHaveTextAsync("Moderate");
        await Expect(Grid(page).Locator("tr[data-key='2']")).ToHaveAttributeAsync("aria-selected", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RowEdit_ShouldStayOpen_WhenTabMovesFromAFieldWithOnBlurToAnotherInTheRow(string browser)
    {
        var page = await OpenAsync(browser, "/grid-edit-keys");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Note rows" });
        await Expect(page.Locator("[data-part=grid]").Filter(new() { Has = grid }))
            .ToHaveAttributeAsync("data-ready", "");
        await grid.Locator("tr[data-key='1'] td[data-column=Text]").DblClickAsync();
        var text = grid.GetByRole(AriaRole.Textbox, new() { Name = "Row text" });
        await Expect(text).ToBeFocusedAsync();

        var tag = grid.Locator("tr[data-key='1'] td[data-column=Tag] input");

        await page.Keyboard.PressAsync("Tab");
        await Expect(tag).ToBeFocusedAsync();
        await Expect(page.GetByTestId("blurs")).ToHaveTextAsync("1");
        // If the Tab had started a save, it would land before Escape's own trip to the server does; with the edit still
        // open, Escape cancels it instead.
        await tag.FillAsync("Pass");
        await page.Keyboard.PressAsync("Escape");

        await Expect(grid.Locator("tr[data-key='1'] td[data-column=Tag]")).ToHaveTextAsync("Ridge");
        await Expect(page.GetByTestId("row-saves")).ToHaveTextAsync("0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RowEdit_ShouldKeepTheOldValues_WhenCancelIsPressedWhereButtonsTakeNoFocus(string browser)
    {
        var page = await OpenAsync(browser, "/grid-edit-keys");
        await MakeButtonsTakeNoFocusAsync(page);
        var rows = page.Tb().Grid("Note rows");
        var edit = await rows.EditRowAsync("Row text");

        await edit.Element.Locator("td[data-column=Tag] input").FillAsync("Pass");
        await edit.Element.GetByRole(AriaRole.Textbox, new() { Name = "Row text" }).FillAsync("New row text");
        await edit.CancelAsync();

        Assert.Equal(["Row text", "Ridge"], (await rows.RowsAsync())[0]);
        await Expect(page.GetByTestId("row-saves")).ToHaveTextAsync("0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RowEdit_ShouldSaveTheTypedText_WhenSaveIsPressedWhereButtonsTakeNoFocus(string browser)
    {
        var page = await OpenAsync(browser, "/grid-edit-keys");
        await MakeButtonsTakeNoFocusAsync(page);
        var rows = page.Tb().Grid("Note rows");
        var edit = await rows.EditRowAsync("Row text");

        // Focus stays in Row text, whose field commits its text on change, which it sends only as focus leaves it.
        await edit.Element.Locator("td[data-column=Tag] input").FillAsync("Pass");
        await edit.Element.GetByRole(AriaRole.Textbox, new() { Name = "Row text" }).FillAsync("New row text");
        await edit.SaveAsync();

        Assert.Equal(["New row text", "Pass"], (await rows.RowsAsync())[0]);
        await Expect(page.GetByTestId("row-saves")).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RowEdit_ShouldLineTheFieldsUpAtTheTop_WhenAFieldShowsAMessageUnderIt(string browser)
    {
        var page = await OpenAsync(browser, "/grid-edit-keys");
        var edit = await page.Tb().Grid("Note rows").EditRowAsync("Row text");
        var tag = edit.Element.Locator("td[data-column=Tag] input");

        await tag.FillAsync("A tag far too long");
        await tag.PressAsync("Enter");

        await Expect(edit.Element.GetByText("Keep tags to 12 letters.")).ToBeVisibleAsync();
        var textField = await edit.Element.Locator("td[data-column=Text] .tb-field").BoundingBoxAsync();
        var tagField = await edit.Element.Locator("td[data-column=Tag] .tb-field").BoundingBoxAsync();
        Assert.Equal(tagField!.Y, textField!.Y);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldSaveWhatWasTyped_WhenTheEditorsFieldCommitsOnChange(string browser)
    {
        var page = await OpenAsync(browser, "/grid-edit-keys");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Notes" });
        await Expect(page.Locator("[data-part=grid]").Filter(new() { Has = grid })).ToHaveAttributeAsync("data-ready", "");
        var text = grid.Locator("tr[data-key='1'] td[data-column=Text]");
        await text.DblClickAsync();
        await text.Locator("textarea").FillAsync("New text");

        await page.Keyboard.PressAsync("Tab");

        await Expect(grid.Locator("tr[data-key='1'] td[data-column=Tag] input")).ToBeFocusedAsync();
        await Expect(text).ToHaveTextAsync("New text");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldKeepTheEditOpenWithWhy_WhenTheValueFailsItsCheck(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var name = Cell(page, 3, "Name");
        await StartEditAsync(name);
        await name.Locator("input").FillAsync("");

        await page.Keyboard.PressAsync("Tab");

        await Expect(name).ToContainTextAsync("Give the trail a name.");
        await Expect(name.Locator("input")).ToBeFocusedAsync();
        await Expect(Cell(page, 3, "LengthKm").GetByRole(AriaRole.Spinbutton)).ToHaveCountAsync(0);
        await Expect(Saved(page)).ToHaveTextAsync("Nothing saved yet.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldSaveAndLeaveTheGrid_WhenPressedInTheLastEditableCell(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var last = Cell(page, 3, "Open");
        await StartEditAsync(last);
        await Expect(last.GetByRole(AriaRole.Checkbox)).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Tab");

        await Expect(last.Locator("[data-part=editor]")).ToHaveCountAsync(0);
        Assert.False(await Grid(page).EvaluateAsync<bool>("grid => grid.contains(document.activeElement)"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldSaveAndGoBackToItsCell_WhenShiftIsHeldInTheFirstEditableCell(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var first = Cell(page, 1, "Name");
        await StartEditAsync(first);
        await first.Locator("input").FillAsync("Pine Hollow");

        await page.Keyboard.PressAsync("Shift+Tab");

        await Expect(first).ToHaveTextAsync("Pine Hollow");
        await Expect(first).ToBeFocusedAsync();
    }
}
