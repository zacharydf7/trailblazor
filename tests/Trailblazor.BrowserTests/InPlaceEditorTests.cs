using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class InPlaceEditorTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InPlaceEditor_ShouldEditWithTheKeyboard_WhenEnterAndEscapeArePressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/in-place-editor");
        var name = page.Tb().InPlaceEditor("Trail name");
        await Expect(name.Element).ToHaveAttributeAsync("data-ready", "");
        var display = name.Element.Locator("[data-part=display]");
        var input = name.Element.GetByRole(AriaRole.Textbox, new() { Name = "Trail name" });
        // A dialog around the editor closes on an Escape that reaches the page unused; this listener notes one.
        await page.EvaluateAsync("() => document.addEventListener('keydown', event => "
            + "window.escapeLeaked ||= event.key === 'Escape' && !event.defaultPrevented)");

        await display.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(input).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Ridge loop");
        await page.Keyboard.PressAsync("Enter");
        await Expect(name.Element).Not.ToHaveAttributeAsync("data-editing", "");
        await Expect(display).ToBeFocusedAsync();
        Assert.Equal("Ridge loop", await name.TextAsync());

        await page.Keyboard.PressAsync("Space");
        await Expect(input).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Eagle");
        await page.Keyboard.PressAsync("Escape");
        Assert.False(await page.EvaluateAsync<bool>("() => window.escapeLeaked === true"));
        await Expect(display).ToBeFocusedAsync();
        Assert.Equal("Ridge loop", await name.TextAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InPlaceEditor_ShouldKeepEnterFromTheFormAroundIt_WhenSaving(string browser)
    {
        var page = await OpenAsync(browser, "/in-place-editor-form");
        var name = page.Tb().InPlaceEditor("Trail name");

        await name.EditAsync();
        await page.Keyboard.TypeAsync("Ridge loop");
        await page.Keyboard.PressAsync("Enter");

        await Expect(name.Element).Not.ToHaveAttributeAsync("data-editing", "");
        Assert.Equal("Ridge loop", await name.TextAsync());
        await Expect(page.GetByTestId("submits")).ToHaveTextAsync("0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InPlaceEditor_ShouldKeepFocusInTheField_WhenEnterSavesADraftItRejects(string browser)
    {
        var page = await OpenAsync(browser, "/examples/in-place-editor");
        var name = page.Tb().InPlaceEditor("Trail name");
        var input = name.Element.GetByRole(AriaRole.Textbox, new() { Name = "Trail name" });

        await name.EditAsync();
        await page.Keyboard.PressAsync("Delete");
        await page.Keyboard.PressAsync("Enter");

        await Expect(input).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(input).ToBeFocusedAsync();
        Assert.True(await name.IsEditingAsync());
        await page.Keyboard.TypeAsync("Ridge loop");
        await page.Keyboard.PressAsync("Enter");
        await Expect(name.Element).Not.ToHaveAttributeAsync("data-editing", "");
        Assert.Equal("Ridge loop", await name.TextAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InPlaceEditor_ShouldSaveAndLeaveFocusAlone_WhenFocusLeavesAnEditorThatSavesOnBlur(string browser)
    {
        var page = await OpenAsync(browser, "/examples/in-place-editor/blur");
        var trailhead = page.Tb().InPlaceEditor("Trailhead");

        await trailhead.EditAsync();
        await page.Keyboard.TypeAsync("Eagle Ridge");
        // Tabbing to the editor's own button and back stays inside the editor, so the field still takes typing.
        await page.Keyboard.PressAsync("Tab");
        await Expect(trailhead.Element.Locator("[data-part=save]")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.PressAsync(LineEnd);
        await page.Keyboard.TypeAsync(" lot");
        await page.Locator("output").ClickAsync();

        await Expect(trailhead.Element).Not.ToHaveAttributeAsync("data-editing", "");
        Assert.Equal("Eagle Ridge lot", await trailhead.TextAsync());
        await Expect(trailhead.Element.Locator("[data-part=display]")).Not.ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InPlaceEditor_ShouldKeepTheValue_WhenCancelIsPressedWhereButtonsTakeNoFocus(string browser)
    {
        var page = await OpenAsync(browser, "/examples/in-place-editor/blur");
        var trailhead = page.Tb().InPlaceEditor("Trailhead");
        await MakeButtonsTakeNoFocusAsync(page);

        await trailhead.EditAsync();
        await page.Keyboard.TypeAsync("Eagle Ridge lot");
        await trailhead.CancelAsync();

        Assert.Equal("Cedar Flats parking", await trailhead.TextAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InPlaceEditor_ShouldSaveTheTypedText_WhenSaveIsPressedInAMultiLineFieldThatSavesOnBlur(string browser)
    {
        var page = await OpenAsync(browser, "/in-place-editor-notes");
        var notes = page.Tb().InPlaceEditor("Trail notes");

        await notes.EditAsync();
        await page.Keyboard.TypeAsync("Dry since Tuesday");
        await notes.SaveAsync();

        Assert.Equal("Dry since Tuesday", await notes.TextAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InPlaceEditor_ShouldStayNamedAndFoundByItsLabel_WhenTheLabelIsHiddenFromSight(string browser)
    {
        var page = await OpenAsync(browser, "/in-place-editor-hidden-label");
        var name = page.Tb().InPlaceEditor("Trail name");

        var label = await page.Locator("[data-part=label]").BoundingBoxAsync();
        Assert.True(label!.Width <= 1, $"The label is {label.Width} px wide.");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Edit Trail name Pine Hollow loop" }))
            .ToHaveCountAsync(1);
        await name.EditAsync();
        await Expect(page.GetByRole(AriaRole.Group, new() { Name = "Trail name", Exact = true })).ToHaveCountAsync(1);
        await page.Keyboard.TypeAsync("Ridge loop");
        await name.SaveAsync();

        Assert.Equal("Ridge loop", await name.TextAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InPlaceEditor_ShouldShowTheErrorAndKeepTheDraft_WhenOnSaveFails(string browser)
    {
        var page = await OpenAsync(browser, "/examples/in-place-editor/save");
        var station = page.Tb().InPlaceEditor("Ranger station");

        await station.EditAsync();
        await page.Tb().TextField("Ranger station").EnterAsync("South Fork station");
        await station.SaveAsync();

        Assert.True(await station.IsEditingAsync());
        Assert.Equal("Couldn't save. Try again.", await station.ErrorAsync());
        await station.SaveAsync();
        Assert.Equal("South Fork station", await station.TextAsync());
    }

    // The grid keeps every control in its cells out of the tab order, the number field's step buttons included, so the
    // field's input takes focus without being a Tab stop.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InPlaceEditor_ShouldFocusTheInputAndTabToSave_WhenANumberIsClickedInAGridCell(string browser)
    {
        var page = await OpenAsync(browser, "/grid-in-place-editor");
        var length = page.Tb().InPlaceEditor("Eagle Ridge length");
        await Expect(length.Element).ToHaveAttributeAsync("data-ready", "");
        var value = length.Element.Locator("[data-part=display]");
        var input = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Eagle Ridge length" });

        await value.ClickAsync();
        await Expect(input).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("9");
        await Expect(input).ToHaveValueAsync("9");

        await page.Keyboard.PressAsync("Tab");
        await Expect(length.Element.GetByRole(AriaRole.Button, new() { Name = "Save" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(value).ToBeFocusedAsync();
        Assert.Equal("14", await length.TextAsync());
    }
}
