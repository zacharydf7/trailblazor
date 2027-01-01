namespace Trailblazor.BrowserTests;

public class RadioGroupTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RadioGroup_ShouldBeNamedByItsLegend_WhenLabelIsSet(string browser)
    {
        var page = await OpenAsync(browser, "/examples/radio-group");

        await Expect(page.GetByRole(AriaRole.Radiogroup, new() { Name = "Paper size" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RadioGroup_ShouldMoveTheSelection_WhenAnArrowKeyIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/radio-group");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Letter" }).FocusAsync();

        await page.Keyboard.PressAsync("ArrowDown");

        await Expect(page.GetByText("Paper size value: A4", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Radio, new() { Name = "A4" })).ToBeFocusedAsync();
    }

    // Legal, after A4, is off.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RadioGroup_ShouldWrapPastADisabledOption_WhenAnArrowKeyIsPressedAtTheEnd(string browser)
    {
        var page = await OpenAsync(browser, "/examples/radio-group");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Letter" }).FocusAsync();

        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(page.GetByText("Paper size value: A4", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Radio, new() { Name = "A4" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(page.GetByText("Paper size value: Letter", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Radio, new() { Name = "Letter" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RadioGroup_ShouldBeOneTabStopOnTheCheckedOption_WhenTabbedInto(string browser)
    {
        var page = await OpenAsync(browser, "/examples/radio-group");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Portrait" }).FocusAsync();

        // Letter is checked; separate tab stops would land on A4, the group's last enabled option.
        await page.Keyboard.PressAsync("Shift+Tab");

        await Expect(page.GetByRole(AriaRole.Radio, new() { Name = "Letter" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RadioGroup_ShouldWrapALongOption_WhenTheOptionIsLongerThanTheGroupIsWide(string browser)
    {
        var page = await OpenAsync(browser, "/examples/radio-group");

        var longOption = await page.GetByText("Best fit for the map").BoundingBoxAsync();
        var shortOption = await page.GetByText("Portrait", new() { Exact = true }).BoundingBoxAsync();

        Assert.True(longOption!.Height > shortOption!.Height * 1.5, $"The option is {longOption.Height}px tall.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RadioGroup_ShouldNameAnOptionByAllItsContent_WhenItHoldsABadge(string browser)
    {
        var page = await OpenAsync(browser, "/examples/radio-group");

        await Expect(page.GetByRole(AriaRole.Radio, new() { Name = "Season pass Popular" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Option_ShouldShowItsReasonUnderItsLabel_WhenDisabledWithAReason(string browser)
    {
        foreach (var (path, role, name, reason) in new[]
        {
            ("radio-group", AriaRole.Radio, "Legal", "Out of stock until June"),
            ("segmented-control", AriaRole.Radio, "9 or more", "Needs a permit"),
            ("checkbox-group", AriaRole.Checkbox, "Sunday", "No drivers on Sundays"),
        })
        {
            var page = await OpenAsync(browser, $"/examples/{path}");
            var input = page.GetByRole(role, new() { Name = name, Exact = true, Disabled = true });
            var option = page.Locator("label", new() { Has = input });

            await Expect(input).ToHaveAccessibleDescriptionAsync(reason);
            var label = (await option.Locator("[data-part=label]").BoundingBoxAsync())!;
            var line = (await option.GetByText(reason).BoundingBoxAsync())!;
            Assert.True(line.Y >= label.Y + label.Height - 1, $"{path}'s reason is at {line.Y}, beside its label.");
            // Both start at the same edge, or in a segment share a center.
            var offset = path == "segmented-control" ? line.X + line.Width / 2 - label.X - label.Width / 2
                : line.X - label.X;
            Assert.InRange(offset, -1, 1);
            if (path == "segmented-control")
            {
                // The radio over the segment stays hidden while the label beside it dims.
                await Expect(input).ToHaveCSSAsync("opacity", "0");
            }
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RadioGroup_ShouldPostItsValue_WhenChosenInAStaticForm(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-form");

        await page.GetByLabel("Name").FillAsync("Ada");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Pro" }).CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("Ada, False, Pro");
        await Expect(page.GetByRole(AriaRole.Radio, new() { Name = "Pro" })).ToBeCheckedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RadioGroup_ShouldMoveWithLeftToTheNextOption_WhenTheTextIsRightToLeft(string browser)
    {
        var page = await OpenAsync(browser, "/radio-rtl");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Short" }).FocusAsync();

        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(page.GetByTestId("size")).ToHaveTextAsync("Medium");
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(page.GetByTestId("size")).ToHaveTextAsync("Short");
    }
}
