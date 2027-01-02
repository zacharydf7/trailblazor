using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class TreeRenameTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Files = "Trip files";

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldSelectTheTextAndPutFocusBackOnTheRow_WhenARenameIsSavedOrCanceled(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        await FilesReadyAsync(page, "Lake map");
        // Found by its key, since its text changes.
        var lake = page.GetByRole(AriaRole.Tree, new() { Name = Files }).Locator("[role=treeitem][data-key='3']");
        var box = lake.Locator("[data-part=rename]");
        await lake.FocusAsync();

        await page.Keyboard.PressAsync("F2");
        await Expect(box).ToBeFocusedAsync();
        Assert.True(await box.EvaluateAsync<bool>("box => box.selectionStart === 0 && box.selectionEnd === 8"));
        await page.Keyboard.TypeAsync("Lake chart");
        await page.Keyboard.PressAsync("Enter");

        await Expect(lake.Locator(".tb-tree__text")).ToHaveTextAsync("Lake chart");
        await Expect(lake).ToBeFocusedAsync();
        // Enter in the box went to the rename alone, not to the row, which it would have selected.
        await Expect(lake).Not.ToHaveAttributeAsync("aria-selected", "true");
        await Expect(page.Locator("[data-part=announcer] [role=status] p").Last)
            .ToHaveTextAsync("Lake map renamed to Lake chart.");
        await page.Keyboard.PressAsync("F2");
        await Expect(box).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Pond");
        await page.Keyboard.PressAsync("Escape");

        await Expect(lake.Locator(".tb-tree__text")).ToHaveTextAsync("Lake chart");
        await Expect(lake).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldKeepTypingInTheBox_WhenARowIsRenamedAndFindRowsAgainOnceItCloses(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        var maps = await FilesReadyAsync(page, "Maps");
        var box = maps.Locator("[data-part=rename]");
        await maps.FocusAsync();
        await page.Keyboard.PressAsync("F2");
        await Expect(box).ToBeFocusedAsync();

        await page.Keyboard.TypeAsync("Rp");
        await Expect(box).ToBeFocusedAsync();
        await Expect(box).ToHaveValueAsync("Rp");
        await page.Keyboard.PressAsync("Escape");
        await Expect(maps).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("r");

        await Expect(Row(page, "Ridge map")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldKeepTheBoxOpen_WhenTheUserOnlySwitchesWindows(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        var lake = await FilesReadyAsync(page, "Lake map");
        var box = lake.Locator("[data-part=rename]");
        await lake.FocusAsync();
        await page.Keyboard.PressAsync("F2");
        await Expect(box).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Lake");

        await SwitchWindowsAsync(box);
        await page.Keyboard.TypeAsync(" chart");
        await Expect(box).ToHaveValueAsync("Lake chart");
        await Row(page, "Maps").ClickAsync();

        await Expect(Row(page, "Lake chart")).ToBeVisibleAsync();
        await Expect(box).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldKeepTheBoxOpenWithItsReason_WhenTheAppRefusesTheName(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        await FilesReadyAsync(page, "Lake map");

        await page.Tb().Tree(Files).RenameAsync(["Maps", "Lake map"], "ridge map");

        var lake = Row(page, "Lake map");
        await Expect(lake.Locator("[data-part=rename-error]")).ToHaveTextAsync("This folder already has ridge map.");
        await Expect(lake.Locator("[data-part=rename]")).ToBeFocusedAsync();
        await Expect(lake.Locator("[data-part=rename]")).ToHaveAttributeAsync("aria-invalid", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldOpenTheBoxWithFocus_WhenARowsRenameButtonCallsStartRenameAsync(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        var permit = await FilesReadyAsync(page, "Fishing permit");

        await page.GetByRole(AriaRole.Button, new() { Name = "Rename Fishing permit" }).ClickAsync();

        await Expect(permit.Locator("[data-part=rename]")).ToBeFocusedAsync();
        await Expect(permit.Locator("[data-part=rename]")).ToHaveValueAsync("Fishing permit");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldKeepEnterAndEscapeFromThePage_WhenTheyArePressedInTheBox(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        var maps = await FilesReadyAsync(page, "Maps");
        // A form or a dialog around the tree acts on these keys unless they are marked used.
        await page.EvaluateAsync("""
            () => {
                window.tbUsed = [];
                document.addEventListener('keydown', event => {
                    if (event.target.matches('[data-part="rename"]')) {
                        window.tbUsed.push(`${event.key}:${event.defaultPrevented}`);
                    }
                });
            }
            """);
        await maps.FocusAsync();

        await page.Keyboard.PressAsync("F2");
        await Expect(maps.Locator("[data-part=rename]")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(maps).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("F2");
        await Expect(maps.Locator("[data-part=rename]")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(maps).ToBeFocusedAsync();

        Assert.Equal(["Escape:true", "Enter:true"], await page.EvaluateAsync<string[]>("() => window.tbUsed"));
    }

    // The page holds every section, so the tree is brought into view before its rows are used.
    private static async Task<ILocator> FilesReadyAsync(IPage page, string row)
    {
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = Files });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        await tree.ScrollIntoViewIfNeededAsync();
        return Row(page, row);
    }

    private static ILocator Row(IPage page, string text) =>
        page.GetByRole(AriaRole.Tree, new() { Name = Files }).Locator($"[role=treeitem][data-text='{text}']");
}
