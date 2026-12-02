using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class DurationFieldTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldCommitTheText_WhenEntered(string browser)
    {
        // Not waiting for the page to be interactive, which the helper waits for itself.
        var page = await OpenStaticAsync(browser, "/examples/duration-field");

        await page.Tb().DurationField("Estimate").EnterAsync("90 min");

        await Expect(page.GetByText("Estimate value: 01:30:00", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Spinbutton, new() { Name = "Estimate", Exact = true }))
            .ToHaveValueAsync("1 h 30 min");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DurationField_ShouldStepWithTheArrowKeys_WhenFocused(string browser)
    {
        var page = await OpenAsync(browser, "/examples/duration-field/limits-and-steps");
        var worked = page.GetByLabel("Time worked");

        await worked.PressAsync("ArrowUp");
        await worked.PressAsync("ArrowUp");
        await worked.PressAsync("ArrowDown");
        await worked.PressAsync("Tab");

        await Expect(page.GetByText("Time worked value: 08:00:00", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(worked).ToHaveValueAsync("8 h");
        await Expect(worked).ToHaveAttributeAsync("aria-valuetext", "8 hours");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DurationField_ShouldTakeALargeStep_WhenPageUpOrPageDownIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/duration-field/limits-and-steps");
        var rest = page.GetByLabel("Break");

        await rest.PressAsync("PageUp");
        await Expect(rest).ToHaveValueAsync("1 h");
        for (var press = 0; press < 3; press++)
        {
            await rest.PressAsync("PageDown");
        }

        await Expect(rest).ToHaveValueAsync("0 min");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DurationField_ShouldStepFromTheTypedText_WhenAnArrowIsPressedBeforeItIsCommitted(string browser)
    {
        var page = await OpenAsync(browser, "/examples/duration-field/limits-and-steps");
        var worked = page.GetByLabel("Time worked");

        await worked.FillAsync("2 h");
        await worked.PressAsync("ArrowUp");

        await Expect(page.GetByText("Time worked value: 02:15:00", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(worked).ToHaveValueAsync("2 h 15 min");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DurationField_ShouldStepFromTheDurationItHolds_WhenTheShownTextIsRounded(string browser)
    {
        var page = await OpenAsync(browser, "/duration-rounded");
        var lap = page.GetByLabel("Lap");
        await Expect(lap).ToHaveValueAsync("1 h 1 min");

        // From 1:00:40, the next step is 1:01; committing the shown text first would make it 1:02.
        await lap.PressAsync("ArrowUp");

        await Expect(page.GetByTestId("lap")).ToHaveTextAsync("01:01:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldPostTheText_WhenTheFieldIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-duration");
        await Expect(page.GetByLabel("Time worked")).ToHaveValueAsync("1:00");

        await page.Tb().DurationField("Time worked").EnterAsync("2:30");
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("02:30:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldStopABareNumber_WhenAStaticFormPostsIt(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-duration");
        var worked = page.GetByLabel("Time worked");

        await worked.FillAsync("90");
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        Assert.True(await worked.EvaluateAsync<bool>("input => input.validity.patternMismatch"));
        await Expect(page.GetByTestId("posted")).ToBeEmptyAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldShowTheLimitAndNotSubmit_WhenAStaticPostIsPastIt(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-duration-limit");

        await page.GetByLabel("Time worked").FillAsync("13:00");
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByText("Time worked must be from 0:00 to 12:00.")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("posted")).ToBeEmptyAsync();
    }
}
