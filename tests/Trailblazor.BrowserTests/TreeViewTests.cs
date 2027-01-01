using System.Text.RegularExpressions;
using Deque.AxeCore.Playwright;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class TreeViewTests(BrowserFixture fixture) : TreeViewKeysTests(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Check_ShouldFadeWithItsText_WhenItsRowIsDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view/checkboxes");
        var faded = await page.EvaluateAsync<string>(
            "() => getComputedStyle(document.documentElement).getPropertyValue('--tb-disabled-opacity').trim()");

        await Expect(Check("Trail closures")).ToHaveCSSAsync("opacity", faded);
        await Expect(Check("Weather alerts")).ToHaveCSSAsync("opacity", "1");

        ILocator Check(string row) => page.Locator($"[data-part=item][data-text='{row}'] > .tb-tree__check");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TreeLocator_ShouldFindTheTreeAndReturn_WhenItHasNoRowsToExpand(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");

        await page.Tb().Tree("Closed regions").ExpandAllAsync();

        await Expect(page.GetByRole(AriaRole.Group, new() { Name = "Closed regions" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Mouse_ShouldSelectOnClickAndActivateOnDoubleClick_WhenUsed(string browser)
    {
        var page = await OpenTreeAsync(browser);

        await Row(page, "North").Locator("[data-part=toggle]").ClickAsync();
        await Expect(Row(page, "North")).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.GetByTestId("selected")).ToBeEmptyAsync();
        await Row(page, "Pass").ClickAsync();
        await Expect(page.GetByTestId("selected")).ToHaveTextAsync("6");
        await Row(page, "Ridge").DblClickAsync();

        await Expect(page.GetByTestId("activated")).ToHaveTextAsync("Ridge");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Row_ShouldOpenAndClose_WhenARowWithChildrenIsDoubleClickedInATreeWithNoOnActivate(string browser)
    {
        var page = await OpenTreeAsync(browser);
        var north = Row(page, "North", "Outline");

        await north.DblClickAsync();
        await Expect(north).ToHaveAttributeAsync("aria-expanded", "true");
        await north.DblClickAsync();

        await Expect(north).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Row_ShouldStayAsItIs_WhenItsOnActivateOpensADialogThatIsCanceled(string browser)
    {
        var page = await OpenTreeAsync(browser);
        var north = Row(page, "North", "Editable");
        var cancel = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Edit North" })
            .GetByRole(AriaRole.Button, new() { Name = "Cancel" });
        await north.Locator("[data-part=toggle]").ClickAsync();
        await Expect(north).ToHaveAttributeAsync("aria-expanded", "true");

        // The dialog keeps the app's handler waiting, and the row is the same before and after its answer.
        await north.DblClickAsync();
        await Expect(cancel).ToBeVisibleAsync();
        await Expect(north).ToHaveAttributeAsync("aria-expanded", "true");
        await cancel.ClickAsync();
        await Expect(cancel).ToBeHiddenAsync();
        await Expect(north).ToHaveAttributeAsync("aria-expanded", "true");

        await north.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(cancel).ToBeVisibleAsync();
        await cancel.ClickAsync();
        await Expect(cancel).ToBeHiddenAsync();
        await Expect(north).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Row(page, "Ridge", "Editable")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EndSlot_ShouldKeepItsClicksFromTheRow_WhenAButtonInItIsPressed(string browser)
    {
        var page = await OpenTreeAsync(browser);

        await Row(page, "South").GetByRole(AriaRole.Button, new() { Name = "Info" }).ClickAsync();

        await Expect(page.GetByTestId("info")).ToHaveTextAsync("South");
        await Expect(page.GetByTestId("selected")).ToBeEmptyAsync();
        await Expect(Row(page, "South")).ToHaveAttributeAsync("aria-selected", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Rows_ShouldHighlightNoText_WhenDoubleClickedOrShiftClicked(string browser)
    {
        var page = await OpenTreeAsync(browser);

        await Row(page, "South", "Places").DblClickAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => document.getSelection().isCollapsed"));
        await Row(page, "North", "Gear").ClickAsync();
        await Row(page, "South", "Gear").ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
        await Expect(page.GetByTestId("gear")).ToHaveTextAsync("1, 4");

        Assert.True(await page.EvaluateAsync<bool>("() => document.getSelection().isCollapsed"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Expand_ShouldShowLoadingThenTheChildren_WhenTheyLoadLazily(string browser)
    {
        var page = await OpenTreeAsync(browser);

        await Row(page, "Archive", "Remote").Locator("[data-part=toggle]").ClickAsync();

        await Expect(Tree(page, "Remote").Locator("[data-part=loading]")).ToBeVisibleAsync();
        await Expect(Row(page, "2026", "Remote")).ToBeVisibleAsync();
        await Expect(Tree(page, "Remote").Locator("[data-part=loading]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldExpandSelectCheckAndUncheckByPath_WhenGivenTheRowsTexts(string browser)
    {
        var page = await OpenAsync(browser, "/tree-view");

        await page.Tb().Tree("Places").SelectAsync("North", "Ridge", "Summit");
        await page.Tb().Tree("Gear").CheckAsync("South", "Lake");
        await page.Tb().Tree("Gear").CheckAsync("South", "Lake");
        await Expect(page.GetByTestId("checked")).ToHaveTextAsync("4, 5");
        await page.Tb().Tree("Gear").UncheckAsync("South");
        await page.Tb().Tree("Remote").ExpandAsync("Archive");

        await Expect(page.GetByTestId("selected")).ToHaveTextAsync("3");
        await Expect(page.GetByTestId("checked")).ToHaveTextAsync("");
        await Expect(await page.Tb().Tree("Remote").ItemAsync("Archive", "2025")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldNeverUndoItsOwnPress_WhenADisabledRowKeepsTheParentPartlyChecked(string browser)
    {
        var page = await OpenAsync(browser, "/tree-view");
        var locked = page.Tb().Tree("Locked");

        await locked.CheckAsync("North", "Fern");
        await locked.UncheckAsync("North");
        await Expect(page.GetByTestId("unlocked")).ToHaveTextAsync("");
        await Assert.ThrowsAnyAsync<PlaywrightException>(() => locked.CheckAsync("North"));

        await Expect(page.GetByTestId("unlocked")).ToHaveTextAsync("creek, fern");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ExpandAsync_ShouldReturn_WhenALazyRowLoadsNoChildren(string browser)
    {
        var page = await OpenAsync(browser, "/tree-view");
        var remote = page.Tb().Tree("Remote");

        await remote.ExpandAsync("Empty box");

        Assert.Null(await (await remote.ItemAsync("Empty box")).GetAttributeAsync("aria-expanded"));
        await Expect(await remote.ItemAsync("Archive")).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ExpandAllAsync_ShouldOpenTheOtherRows_WhenALazyRowLoadsNoChildren(string browser)
    {
        var page = await OpenAsync(browser, "/tree-view");
        var remote = page.Tb().Tree("Remote");

        await remote.ExpandAllAsync();

        Assert.Null(await (await remote.ItemAsync("Empty box")).GetAttributeAsync("aria-expanded"));
        Assert.Equal(["Archive", "2025", "2026", "Empty box"], await remote.TextsAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldCollapseAndActivateByPath_WhenGivenTheRowsTexts(string browser)
    {
        var page = await OpenAsync(browser, "/tree-view");
        var places = page.Tb().Tree("Places");
        await places.ExpandAsync("North");

        await places.CollapseAsync("North");
        var collapsed = await places.TextsAsync();
        await places.ActivateAsync("North", "Ridge", "Summit");

        Assert.Equal(["North", "South"], collapsed);
        await Expect(page.GetByTestId("activated")).ToHaveTextAsync("Summit");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldStartPathsInsideTheRow_WhenGivenABranch(string browser)
    {
        var page = await OpenAsync(browser, "/tree-view");
        var places = page.Tb().Tree("Places");
        var north = places.Branch("North");

        await north.ExpandAllAsync();
        var opened = await places.TextsAsync();
        await places.ExpandAsync("South");
        await north.Branch("Ridge").SelectAsync("Summit");
        var summit = await (await north.RowAsync("Summit")).GetAttributeAsync("data-key");
        await north.CollapseAsync("Ridge");

        Assert.Equal(["North", "Ridge", "Summit", "Pass", "South"], opened);
        Assert.Equal("3", summit);
        await Expect(page.GetByTestId("selected")).ToHaveTextAsync("3");
        await Assert.ThrowsAsync<InvalidOperationException>(() => north.RowAsync("Lake"));
        Assert.Equal(["Ridge", "Pass"], await north.TextsAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldHaveNoAccessibilityViolations_WhenOpenSelectedAndChecked(string browser)
    {
        var page = await OpenTreeAsync(browser);
        await page.Tb().Tree("Places").SelectAsync("North", "Pass");
        await page.Tb().Tree("Gear").CheckAsync("North", "Pass");

        var result = await page.RunAxe(AxeTests.WcagAA);

        Assert.Empty(result.Violations.Select(violation =>
            $"{violation.Id}: {string.Join(", ", violation.Nodes.Select(node => node.Target))}"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TreeExample_ShouldShowOnlyMatchingTrails_WhenSearchTextIsTyped(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");

        await page.GetByLabel("Find a trail").PressSequentiallyAsync("cedar");

        await Expect(Row(page, "Cedar Flats", "Trails by region")).ToBeVisibleAsync();
        await Expect(Row(page, "Pine Hollow loop", "Trails by region")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldOutlineTheSelectedRowInTheHighlight_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view", new() { ForcedColors = ForcedColors.Active });
        var row = Row(page, "Pine Hollow loop", "Trails by region");

        await row.ClickAsync();

        await Expect(row).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(row).ToHaveCSSAsync("outline-style", "solid");
        await Expect(row).ToHaveCSSAsync("outline-color", await SystemColorAsync(page, "Highlight"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ItemEnd_ShouldTakeTabAndKeepItsPressFromTheRow_WhenTheTemplateFillsItWithAButton(string browser)
    {
        var page = await OpenAsync(browser, "/tree-item-end");
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Camps" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        await tree.Locator("[role=treeitem][data-text='Pine']").FocusAsync();

        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Visit Pine" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(tree.Locator("[data-text='Pine'] [data-part=text]")).ToHaveTextAsync("Pine (1)");
        await Expect(page.GetByTestId("selected")).ToBeEmptyAsync();
        // Only the focused row's end controls are tab stops, so the next Tab leaves the tree.
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "After" })).ToBeFocusedAsync();
    }

    // 320 pixels is the narrowest common phone. The fixture has no CSS of its own, so the tree's styles alone fit it.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ItemEnd_ShouldCutAValueShortAndKeepEditingOnScreen_WhenAnInPlaceEditorIsInARowOnAPhone(
        string browser)
    {
        var page = await OpenAsync(browser, "/tree-end-editor",
            new() { ViewportSize = new() { Width = 320, Height = 640 } });
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Camps" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        var editor = page.Tb().InPlaceEditor("Spring note");
        await Expect(editor.Element).ToHaveAttributeAsync("data-ready", "");
        await page.EvaluateAsync("() => document.fonts.ready");
        var spring = tree.Locator("[role=treeitem][data-text='Spring']");
        var value = editor.Element.Locator("[data-part=display]");

        Assert.Equal("", await tree.EvaluateAsync<string>(RowsOffTheScreenOrOverlapping, true));
        Assert.True(await value.EvaluateAsync<bool>("value => value.scrollWidth > value.clientWidth"),
            "The long value should be cut short.");
        await Expect(value).ToHaveAccessibleNameAsync(new Regex("north switchbacks before dark"));

        await spring.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(value).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        var field = page.GetByRole(AriaRole.Textbox, new() { Name = "Spring note" });
        await Expect(field).ToBeFocusedAsync();

        Assert.Equal("", await tree.EvaluateAsync<string>(RowsOffTheScreenOrOverlapping, true));
        Assert.True((await field.BoundingBoxAsync())!.Width >= 80, "The field should keep room to type in.");
        var remove = (await spring.GetByRole(AriaRole.Button, new() { Name = "Remove Spring" }).BoundingBoxAsync())!;
        var handle = (await spring.Locator("[data-part=handle]").BoundingBoxAsync())!;
        Assert.True(handle.Y < remove.Y + remove.Height, "The move handle should stay beside the row's end.");

        // With room to spare, a short value shows in full and its hover box still stops before its row's Remove button.
        await page.Keyboard.PressAsync("Escape");
        await Expect(value).ToBeFocusedAsync();
        await page.SetViewportSizeAsync(1280, 640);
        Assert.Equal("", await tree.EvaluateAsync<string>(RowsOffTheScreenOrOverlapping, true));
        var lake = page.Tb().InPlaceEditor("Lake note").Element.Locator("[data-part=display]");
        Assert.True(await lake.EvaluateAsync<bool>("value => value.scrollWidth <= value.clientWidth"),
            "The short value should show in full.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ItemEnd_ShouldKeepAnEditedRowOnItsLineWithoutOverlaps_WhenTheTreeIsVirtualizedOnAPhone(
        string browser)
    {
        var page = await OpenAsync(browser, "/tree-end-editor",
            new() { ViewportSize = new() { Width = 320, Height = 640 } });
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Sites" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        var editor = page.Tb().InPlaceEditor("Ford note");
        await Expect(editor.Element).ToHaveAttributeAsync("data-ready", "");
        var ford = tree.Locator("[role=treeitem][data-text='Ford']");

        await ford.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Ford note" })).ToBeFocusedAsync();

        // The row overflows sideways within the tree, which scrolls, so only overlaps are checked.
        Assert.Equal(72, (await ford.BoundingBoxAsync())!.Height, 0.5);
        var content = (await ford.Locator("[data-part=content]").BoundingBoxAsync())!;
        var end = (await ford.Locator("[data-part=end]").BoundingBoxAsync())!;
        Assert.True(end.X >= content.X + content.Width - 0.5, "The end should stay on the row's line.");
        Assert.Equal("", await tree.EvaluateAsync<string>(RowsOffTheScreenOrOverlapping, false));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ItemEnd_ShouldFocusTheFieldAndMakeTheRowTheTabStop_WhenAnInPlaceEditorIsClickedInAnotherRow(
        string browser)
    {
        var page = await OpenAsync(browser, "/tree-end-editor");
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Camps" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        var editor = page.Tb().InPlaceEditor("Lake note");
        await Expect(editor.Element).ToHaveAttributeAsync("data-ready", "");
        var lake = tree.Locator("[role=treeitem][data-text='Lake']");
        var value = editor.Element.Locator("[data-part=display]");
        await Expect(lake).ToHaveAttributeAsync("tabindex", "-1");

        await value.ClickAsync();
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Lake note" })).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Tab");
        await Expect(lake.GetByRole(AriaRole.Button, new() { Name = "Save" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(value).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(lake).ToBeFocusedAsync();
        await Expect(tree.Locator("[role=treeitem][tabindex='0']")).ToHaveCountAsync(1);
    }

    // Safari doesn't focus a clicked button, so the click is sent without moving focus.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ItemEnd_ShouldFocusTheField_WhenAnInPlaceEditorIsClickedInAnotherRowWhereButtonsTakeNoFocus(
        string browser)
    {
        var page = await OpenAsync(browser, "/tree-end-editor");
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Camps" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        var editor = page.Tb().InPlaceEditor("Lake note");
        await Expect(editor.Element).ToHaveAttributeAsync("data-ready", "");
        var lake = tree.Locator("[role=treeitem][data-text='Lake']");

        await editor.Element.Locator("[data-part=display]").DispatchEventAsync("click");
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Lake note" })).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Tab");
        await Expect(lake.GetByRole(AriaRole.Button, new() { Name = "Save" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ItemEnd_ShouldTabFromAMenusItemToTheRowsNextControl_WhenTheMenuIsClickedOpenInAnotherRow(
        string browser)
    {
        var page = await OpenAsync(browser, "/tree-end-controls");
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Camps" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        var cedar = tree.Locator("[role=treeitem][data-text='Cedar']");

        await cedar.GetByRole(AriaRole.Button, new() { Name = "Actions for Cedar" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Rename" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(cedar.GetByRole(AriaRole.Button, new() { Name = "Move Cedar" })).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Rename" })).ToBeHiddenAsync();
    }

    // A disabled select renders tabindex="-1", and Blazor changes it to 0 when the select is enabled.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ItemEnd_ShouldPutAnEnabledSelectInTheTabOrder_WhenItWasDisabledWhenTheTreeFirstSawIt(
        string browser)
    {
        var page = await OpenAsync(browser, "/tree-end-controls");
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Camps" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        var pine = tree.Locator("[role=treeitem][data-text='Pine']");
        var size = page.GetByRole(AriaRole.Combobox, new() { Name = "Pine size" });
        await Expect(pine).ToHaveAttributeAsync("tabindex", "0");
        await Expect(size).ToHaveAttributeAsync("tabindex", "-1");

        await page.GetByRole(AriaRole.Button, new() { Name = "Enable size" }).ClickAsync();
        await Expect(size).ToHaveAttributeAsync("tabindex", "0");
        await pine.FocusAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(size).ToBeFocusedAsync();
    }

    // Disabled, the select renders tabindex="-1" again, the value the tree gave it in a row that isn't the stop.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ItemEnd_ShouldKeepASelectOutOfTheTabOrder_WhenItIsDisabledAgainWhileItsRowIsNotTheTabStop(
        string browser)
    {
        var page = await OpenAsync(browser, "/tree-end-controls");
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Camps" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        var pine = tree.Locator("[role=treeitem][data-text='Pine']");
        var size = page.GetByRole(AriaRole.Combobox, new() { Name = "Pine size" });
        await page.GetByRole(AriaRole.Button, new() { Name = "Enable size" }).ClickAsync();
        await Expect(size).ToHaveAttributeAsync("tabindex", "0");

        await tree.Locator("[role=treeitem][data-text='Cedar']").FocusAsync();
        await Expect(size).ToHaveAttributeAsync("tabindex", "-1");
        await page.GetByRole(AriaRole.Button, new() { Name = "Disable size" }).ClickAsync();
        await Expect(size).ToHaveAttributeAsync("aria-disabled", "true");
        await pine.FocusAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(page.Tb().InPlaceEditor("Pine beds").Element.Locator("[data-part=display]")).ToBeFocusedAsync();
        await Expect(size).ToHaveAttributeAsync("tabindex", "-1");
    }

    // A number field keeps its step buttons out of the tab order, and the tree's tab stop row leaves them out.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ItemEnd_ShouldFocusTheInputAndTabPastTheStepButtons_WhenANumbersEditorIsClickedInAnotherRow(
        string browser)
    {
        var page = await OpenAsync(browser, "/tree-end-controls");
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Camps" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        var beds = page.Tb().InPlaceEditor("Cedar beds");
        await Expect(beds.Element).ToHaveAttributeAsync("data-ready", "");
        var input = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Cedar beds" });

        await beds.Element.Locator("[data-part=display]").ClickAsync();
        await Expect(input).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("8");
        await Expect(input).ToHaveValueAsync("8");

        await page.Keyboard.PressAsync("Tab");
        await Expect(beds.Element.GetByRole(AriaRole.Button, new() { Name = "Save" })).ToBeFocusedAsync();
        await Expect(beds.Element.Locator("[data-part=decrement]")).ToHaveAttributeAsync("tabindex", "-1");
    }

    // The grid keeps its own single tab stop among its cells, in the tab order only while its row is the tree's.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ItemEnd_ShouldLeaveAGridOneTabStopAmongItsCells_WhenTheGridIsInARowsEnd(string browser)
    {
        var page = await OpenTreeEndGridAsync(browser);
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Camps" });
        var pine = tree.Locator("[role=treeitem][data-text='Pine']");
        var pineSites = page.Locator("table[aria-label='Pine sites']");
        var cedarSites = page.Locator("table[aria-label='Cedar sites']");
        var pick = pineSites.GetByRole(AriaRole.Button, new() { Name = "Pick site 1" });
        await Expect(cedarSites.Locator("[tabindex='0']")).ToHaveCountAsync(0);

        await pine.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(pineSites.Locator("thead th").First).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(pick).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(pine.GetByRole(AriaRole.Button, new() { Name = "Book Pine" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(pick).ToBeFocusedAsync();
        await Expect(pineSites.Locator("[tabindex='0']")).ToHaveCountAsync(1);

        await pine.FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(tree.Locator("[role=treeitem][data-text='Cedar']")).ToBeFocusedAsync();
        await Expect(pineSites.Locator("[tabindex='0']")).ToHaveCountAsync(0);
        await Expect(cedarSites.Locator("[tabindex='0']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ItemEnd_ShouldPutAPlainTablesButtonsInTheTabOrder_WhenTheTableIsInTheTabStopRow(string browser)
    {
        var page = await OpenTreeEndGridAsync(browser);
        var oak = page.GetByRole(AriaRole.Tree, new() { Name = "Camps" }).Locator("[role=treeitem][data-text='Oak']");
        var first = oak.GetByRole(AriaRole.Button, new() { Name = "Pick site 5" });
        await Expect(first).ToHaveAttributeAsync("tabindex", "-1");

        await oak.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(first).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(oak.GetByRole(AriaRole.Button, new() { Name = "Pick site 6" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(oak.GetByRole(AriaRole.Button, new() { Name = "Book Oak" })).ToBeFocusedAsync();
    }

    private async Task<IPage> OpenTreeEndGridAsync(string browser)
    {
        var page = await OpenAsync(browser, "/tree-end-grid");
        await Expect(page.GetByRole(AriaRole.Tree, new() { Name = "Camps" })).ToHaveAttributeAsync("data-ready", "");
        await Expect(page.Locator("[data-part=grid][data-ready]")).ToHaveCountAsync(3);
        return page;
    }

    // Names each row of the tree whose end controls or move handle overlap or, when edges are checked, pass the
    // screen's edge, and then reports a page that scrolls sideways.
    private const string RowsOffTheScreenOrOverlapping = """
        (tree, edges) => {
            const overlap = (a, b) => Math.min(a.right, b.right) - Math.max(a.left, b.left) > 0.5
                && Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top) > 0.5;
            const page = document.documentElement;
            const found = edges && page.scrollWidth > page.clientWidth ? ['the page scrolls sideways'] : [];
            for (const row of tree.querySelectorAll('[role=treeitem]')) {
                const parts = [...row.querySelectorAll(':scope > [data-part=end] :is(button, input), '
                    + ':scope > .tb-tree__handle [data-part=handle]')].map(part => part.getBoundingClientRect());
                if (edges && parts.some(part => part.right > page.clientWidth)
                    || parts.some((part, i) => parts.slice(i + 1).some(other => overlap(part, other)))) {
                    found.push(row.dataset.text);
                }
            }
            return found.join(', ');
        }
        """;
}
