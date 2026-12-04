using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class HotkeysTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Hotkey_ShouldFireAndPreventTheBrowsersAction_WhenItsKeysArePressedOnThePage(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.EvaluateAsync("() => document.addEventListener('keydown', event => window.prevented = event.defaultPrevented)");

        await page.Tb().Hotkey("Mod+S").PressAsync();

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("save");
        Assert.True(await page.EvaluateAsync<bool>("() => window.prevented"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Hotkey_ShouldFire_WhenItsKeyIsSpace(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.Tb().Hotkey("Mod+Space").PressAsync();

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("search");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CharacterKey_ShouldFireOnThePageButNotInAField_WhenAllowed(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var note = page.GetByRole(AriaRole.Textbox, new() { Name = "Note" });

        await note.FillAsync("");
        await page.Keyboard.PressAsync("g");
        await Expect(note).ToHaveValueAsync("g");
        await page.Locator("body").ClickAsync(new() { Position = new() { X = 1, Y = 1 } });
        await page.Keyboard.PressAsync("g");

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("go");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Hotkey_ShouldFireForEachAlternate_WhenItHasSeveralKeys(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.Locator("body").ClickAsync(new() { Position = new() { X = 1, Y = 1 } });

        await page.Tb().Hotkey("e").PressAsync();
        await page.Tb().Hotkey("Alt+E").PressAsync();

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("edit, edit");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Hotkey_ShouldLeaveTheKeysAlone_WhenDisabledAndFireOnceEnabled(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.EvaluateAsync("() => document.addEventListener('keydown', event => window.prevented = event.defaultPrevented)");
        await page.Keyboard.PressAsync("Alt+D");
        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("");
        Assert.False(await page.EvaluateAsync<bool>("() => window.prevented"));

        await page.GetByRole(AriaRole.Button, new() { Name = "Toggle Alt+D" }).ClickAsync();
        await Expect(page.Locator("[data-keys='Alt+D']")).Not.ToHaveAttributeAsync("data-disabled", "");
        await page.Keyboard.PressAsync("Alt+D");

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("disabled");
    }

    // What a keyboard sends that Playwright's doesn't: Alt typing another character, as on a Mac, and Shift with "?".
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Hotkey_ShouldMatchItsKeysByCodeAndAShiftedSymbol_WhenTheKeyTypesAnotherCharacter(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.GetByRole(AriaRole.Button, new() { Name = "Toggle Alt+D" }).ClickAsync();
        await Expect(page.Locator("[data-keys='Alt+D']")).Not.ToHaveAttributeAsync("data-disabled", "");
        await page.Locator("body").ClickAsync(new() { Position = new() { X = 1, Y = 1 } });

        await page.EvaluateAsync("""
            () => {
                const press = init => document.body.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, ...init }));
                press({ key: '∂', code: 'KeyD', altKey: true });
                press({ key: ' ', code: 'Space', ctrlKey: true });
                press({ key: '?', code: 'Slash', shiftKey: true });
            }
            """);

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("disabled, search");
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Keyboard shortcuts" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ParentHotkey_ShouldWinInsideItsElementAndNotFireOutside_WhenItsKeysArePressed(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Draft" }).FocusAsync();

        await page.Tb().Hotkey("Mod+B").PressAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+S");
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Note" }).FocusAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+B");
        await page.Keyboard.PressAsync("ControlOrMeta+S");

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("bold, save draft, page bold, save");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ParentHotkey_ShouldFireANamedKeyInsideAField_WhenFocusIsInIt(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Draft" }).FocusAsync();

        await page.Keyboard.PressAsync("Shift+Enter");

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("new line");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageHotkey_ShouldLeaveAnEditingKeyToTheField_WhenFocusIsInAField(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var note = page.GetByRole(AriaRole.Textbox, new() { Name = "Note" });
        await note.FillAsync("ab");
        await note.PressAsync("Home");

        await note.PressAsync("Delete");
        await Expect(note).ToHaveValueAsync("b");
        await page.Locator("body").ClickAsync(new() { Position = new() { X = 1, Y = 1 } });
        await page.Keyboard.PressAsync("Delete");

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("delete");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageHotkey_ShouldFireInAField_WhenItsKeyIsAFunctionKey(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.GetByRole(AriaRole.Textbox, new() { Name = "Note" }).PressAsync("F2");

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("rename");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageHotkey_ShouldYieldToTheDialog_WhenFocusIsInANonModalDialog(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.GetByRole(AriaRole.Button, new() { Name = "Open window" }).ClickAsync();
        var keep = page.GetByRole(AriaRole.Dialog, new() { Name = "Stop" })
            .GetByRole(AriaRole.Button, new() { Name = "Keep" });
        await Expect(page.Locator("[data-part=hotkey]:not([data-ready])")).ToHaveCountAsync(0);

        await keep.PressAsync("F2");
        await keep.PressAsync("Delete");
        await page.GetByRole(AriaRole.Button, new() { Name = "Open window" }).PressAsync("F2");

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("delete stop, rename");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageHotkey_ShouldLeaveTheArrowKeysToASlider_WhenFocusIsOnIt(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var slider = page.GetByRole(AriaRole.Slider, new() { Name = "Distance" });

        await slider.PressAsync("ArrowRight");
        await Expect(slider).ToHaveValueAsync("6");
        await page.Locator("body").ClickAsync(new() { Position = new() { X = 1, Y = 1 } });
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("next");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ParentHotkey_ShouldYieldToTheDialog_WhenFocusIsInANonModalDialogInsideItsElement(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var opener = page.GetByRole(AriaRole.Button, new() { Name = "Open window" });
        await opener.ClickAsync();
        var keep = page.GetByRole(AriaRole.Dialog, new() { Name = "Stop" })
            .GetByRole(AriaRole.Button, new() { Name = "Keep" });
        await Expect(page.Locator("[data-part=hotkey]:not([data-ready])")).ToHaveCountAsync(0);

        await keep.PressAsync("F4");
        await opener.PressAsync("F4");

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("clear stops");
    }

    // One modal in the browser's top layer and one kept on the page layer.
    public static TheoryData<string, string, string, string> ModalDialogs() => new(AllBrowsers.Names.SelectMany(
        browser => new[]
        {
            (browser, "Open dialog", "Trail", "done"),
            (browser, "Open page dialog", "Notes", "noted"),
        }));

    [Theory, MemberData(nameof(ModalDialogs))]
    public async Task Hotkey_ShouldFireOnlyInsideTheDialog_WhenAModalDialogIsOpen(string browser, string opener,
        string title, string pressed)
    {
        var page = await OpenReadyAsync(browser);
        await page.GetByRole(AriaRole.Button, new() { Name = opener }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = title });
        await Expect(dialog).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("ControlOrMeta+S");
        await dialog.Tb().Hotkey("Mod+Enter").PressAsync();

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync(pressed);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Hotkey_ShouldFireOnlyInTheTopLayerModal_WhenItOpensOverAPageLayerOne(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.GetByRole(AriaRole.Button, new() { Name = "Open page dialog" }).ClickAsync();
        var notes = page.GetByRole(AriaRole.Dialog, new() { Name = "Notes" });
        await notes.GetByRole(AriaRole.Button, new() { Name = "Open trail" }).ClickAsync();
        var trail = page.GetByRole(AriaRole.Dialog, new() { Name = "Trail" });
        await Expect(trail).ToBeVisibleAsync();

        await trail.Tb().Hotkey("Mod+Enter").PressAsync();

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("done");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Hotkey_ShouldFireOnlyInTheFrontModal_WhenOneOpensOverAnotherOnThePageLayer(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.GetByRole(AriaRole.Button, new() { Name = "Open page dialog" }).ClickAsync();
        var notes = page.GetByRole(AriaRole.Dialog, new() { Name = "Notes" });
        await notes.GetByRole(AriaRole.Button, new() { Name = "Open packing" }).ClickAsync();
        var packing = page.GetByRole(AriaRole.Dialog, new() { Name = "Packing" });
        await Expect(packing).ToBeVisibleAsync();

        await packing.Tb().Hotkey("Mod+Enter").PressAsync();

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("packed");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Hotkey_ShouldFireOnThePage_WhenAPageLayerModalIsFadingOut(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.GetByRole(AriaRole.Button, new() { Name = "Open page dialog" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Notes" });
        await Expect(dialog).ToBeVisibleAsync();
        // A long fade, so the keys are pressed while the dialog is still leaving.
        await dialog.EvaluateAsync("dialog => dialog.style.setProperty('--tb-motion-duration-normal', '3s')");
        await page.Keyboard.PressAsync("Escape");
        var leaving = page.Locator("dialog[data-leaving]");
        await Expect(leaving).ToHaveCountAsync(1);

        await page.Keyboard.PressAsync("ControlOrMeta+S");

        await Expect(page.GetByTestId("pressed")).ToHaveTextAsync("save");
        Assert.Equal(1, await leaving.CountAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DialogHelper_ShouldFindAndCloseTheHotkeysHelp_WhenCanceled(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.Locator("body").ClickAsync(new() { Position = new() { X = 1, Y = 1 } });
        await page.Tb().Hotkey("?").PressAsync();
        var help = page.Tb().Dialog("Keyboard shortcuts");

        await help.CancelAsync();

        Assert.False(await help.IsOpenAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Help_ShouldListTheHotkeysByGroupAndClose_WhenItsKeyIsPressedTwice(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.Locator("body").ClickAsync(new() { Position = new() { X = 1, Y = 1 } });

        await page.Tb().Hotkey("?").PressAsync();

        var help = page.GetByRole(AriaRole.Dialog, new() { Name = "Keyboard shortcuts" });
        await Expect(help).ToBeVisibleAsync();
        await Expect(help.GetByRole(AriaRole.Table)).ToHaveCountAsync(3);
        await Expect(help.GetByRole(AriaRole.Table, new() { Name = "Editor" }).GetByRole(AriaRole.Row))
            .ToHaveCountAsync(4);
        await Expect(help.GetByRole(AriaRole.Cell, new() { Name = "Show keyboard shortcuts" })).ToBeVisibleAsync();
        var hotkeys = await page.Tb().HotkeysHelp().HotkeysAsync();
        Assert.Contains(new HotkeyInfo("General", "e Alt+E", "Edit"), hotkeys);
        Assert.Contains(new HotkeyInfo("Map", "Ctrl+Wheel", "Zoom"), hotkeys);
        await Expect(help.GetByText("Mod", new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(help.Locator(".tb-kbd__mod-other").First).ToBeVisibleAsync();
        await page.EvaluateAsync("() => document.documentElement.dataset.tbApple = ''");
        await Expect(help.Locator(".tb-kbd__mod-apple").First).ToBeVisibleAsync();
        await Expect(help.Locator(".tb-kbd__mod-other").First).ToBeHiddenAsync();
        await page.Keyboard.PressAsync("?");
        await Expect(help).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Hotkey_ShouldLeaveTheNewKeysMark_WhenTheOldHotkeyIsDisposedAfterIt(string browser)
    {
        var page = await OpenReadyAsync(browser);

        // .NET may dispose a replaced hotkey after its replacement attached, so the order is forced here.
        var marks = await page.EvaluateAsync<string?[]>("""
            async () => {
                const hotkeys = await import('/_content/Trailblazor/hotkeys.js');
                const marker = document.createElement('span');
                document.body.append(marker);
                const old = hotkeys.attachHotkey(marker, 'Alt+Q', 'Page');
                const replacement = hotkeys.attachHotkey(marker, 'Alt+W', 'Page');
                old.dispose();
                const kept = marker.dataset.ready;
                replacement.dispose();
                return [kept, marker.dataset.ready ?? null];
            }
            """);

        Assert.Equal(["Alt+W", null], marks);
    }

    private async Task<IPage> OpenReadyAsync(string browser)
    {
        var page = await OpenAsync(browser, "/hotkeys");
        await Expect(page.Locator("[data-part=hotkey]:not([data-ready])")).ToHaveCountAsync(0);
        return page;
    }
}
