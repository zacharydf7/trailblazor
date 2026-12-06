using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class StepperTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string TitleUnderNumber = @"steps => steps.map(step =>
        step.querySelector('[data-part=title]').getBoundingClientRect().top
            >= step.querySelector('[data-part=indicator]').getBoundingClientRect().bottom)";

    private static ILocator Booking(IPage page) => page.GetByRole(AriaRole.List, new() { Name = "Trip booking" });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Stepper_ShouldGoBackToAFinishedStepAndKeepFocusOnIt_WhenEnterIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/stepper");
        await page.GetByRole(AriaRole.Button, new() { Name = "Next" }).First.ClickAsync();
        var trip = Booking(page).GetByRole(AriaRole.Button, new() { Name = "Trip Completed" });

        await trip.FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(trip).ToHaveAttributeAsync("aria-current", "step");
        await Expect(trip).ToBeFocusedAsync();
        await Expect(page.GetByText("Pick the trail and the dates.")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReadTheStepsAndGoBackToAFinishedOne_WhenTheStepperIsInteractive(string browser)
    {
        var page = await OpenAsync(browser, "/examples/stepper");
        var booking = page.Tb().Stepper("Trip booking");
        await page.GetByRole(AriaRole.Button, new() { Name = "Next" }).First.ClickAsync();
        await Expect(booking.Element.Locator("[aria-current=step]")).ToContainTextAsync("Gear");

        await booking.GoToAsync("Trip");

        Assert.Equal(["Trip", "Gear", "Payment"], await booking.StepsAsync());
        Assert.Equal("Trip", await booking.CurrentAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => booking.GoToAsync("Payment"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReadOnlyTheStepsTitles_WhenAVerticalStepsContentHasATitle(string browser)
    {
        var page = await OpenAsync(browser, "/stepper-content");
        var setup = page.Tb().Stepper("Trip setup");

        var steps = await setup.StepsAsync();
        var current = await setup.CurrentAsync();
        await setup.GoToAsync("Gear");

        Assert.Equal(["Gear", "Details"], steps);
        Assert.Equal("Details", current);
        Assert.Equal("Gear", await setup.CurrentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldGoToTheStepOnceInteractive_WhenThePageIsStillPrerendered(string browser)
    {
        var page = await OpenStaticAsync(browser, "/examples/stepper");

        await page.Tb().Stepper("Trail report").GoToAsync("Trail");

        Assert.Equal("Trail", await page.Tb().Stepper("Trail report").CurrentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReadTheCurrentStepButRefuseAMove_WhenTheStepperIsReadOnly(string browser)
    {
        var page = await OpenAsync(browser, "/examples/stepper");
        var permit = page.Tb().Stepper("Permit request");

        Assert.Equal("Review", await permit.CurrentAsync());
        Assert.Equal(0, await permit.Element.Locator("button").CountAsync());
        Assert.Equal("The step \"Submitted\" can't be chosen: the stepper is read-only.",
            (await Assert.ThrowsAsync<InvalidOperationException>(() => permit.GoToAsync("Submitted"))).Message);
    }

    // The Back button is off on the first step, so the next tab stop after the steps is Next.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Stepper_ShouldSkipTheStepsAheadWithTab_WhenItIsLinear(string browser)
    {
        var page = await OpenAsync(browser, "/examples/stepper");

        await Booking(page).GetByRole(AriaRole.Button, new() { Name = "Trip" }).FocusAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Next" }).First).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Stepper_ShouldPutEachTitleUnderItsNumber_WhenTheScreenIsAPhone(string browser)
    {
        var page = await OpenAsync(browser, "/examples/stepper",
            new() { ViewportSize = new() { Width = 390, Height = 800 } });

        var under = await Booking(page).Locator("[data-part=step]").EvaluateAllAsync<bool[]>(TitleUnderNumber);

        Assert.Equal([true, true, true], under);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Stepper_ShouldPutEachTitleUnderItsNumber_WhenSixStepsShareAMidWidth(string browser)
    {
        var page = await OpenAsync(browser, "/stepper-layouts");

        var under = await page.GetByRole(AriaRole.List, new() { Name = "Six steps" }).Locator("[data-part=step]")
            .EvaluateAllAsync<bool[]>(TitleUnderNumber);

        Assert.Equal(Enumerable.Repeat(true, 6), under);
    }

    // Squeezed by a long paragraph beside it, a title may wrap between its words but never inside one.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Stepper_ShouldBreakTitlesOnlyBetweenWords_WhenVerticalInARow(string browser)
    {
        var page = await OpenAsync(browser, "/stepper-layouts");

        var lines = await page.GetByRole(AriaRole.List, new() { Name = "In a row" }).GetByText("Trail alerts")
            .EvaluateAsync<double>("title => title.getBoundingClientRect().height "
                + "/ parseFloat(getComputedStyle(title).lineHeight)");

        Assert.InRange(Math.Round(lines), 1, 2);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Wizard_ShouldMoveFocusToTheNewStepThenTheCompletedContent_WhenTheButtonsArePressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/stepper");
        var signUp = page.Tb().Stepper("Sign-up");

        await page.GetByRole(AriaRole.Textbox, new() { Name = "Email" }).FillAsync("robin@example.com");
        await signUp.NextAsync();
        await Expect(signUp.Element.GetByRole(AriaRole.Button, new() { Name = "Profile" })).ToBeFocusedAsync();
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Display name" }).FillAsync("Robin");
        await signUp.NextAsync();
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Trail you hike most" }).FillAsync("Eagle Ridge");
        await signUp.FinishAsync();

        var completed = page.Locator("[data-part=completed]");
        await Expect(completed).ToBeFocusedAsync();
        await Expect(completed).ToContainTextAsync("Welcome, Robin. We'll send trail news for Eagle Ridge to "
            + "robin@example.com.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Wizard_ShouldGoToAStepTheAppAddedInTheMiddle_WhenNextIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/stepper-changes");
        var rental = page.Tb().Stepper("Gear rental");
        await page.Tb().Checkbox("Ship the gear").CheckAsync();

        await rental.NextAsync();
        await rental.NextAsync();

        Assert.Equal("Shipping", await rental.CurrentAsync());
        Assert.Equal(["Account", "Gear", "Shipping", "Payment"], await rental.StepsAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldThrow_WhenCanChangeRefusesTheStepWithoutAsking(string browser)
    {
        var page = await OpenAsync(browser, "/stepper-changes");
        var rental = page.Tb().Stepper("Gear rental");
        await rental.NextAsync();

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => rental.GoToAsync("Account"));

        Assert.Contains("CanChange refused it", refused.Message);
        Assert.Equal("Gear", await rental.CurrentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Wizard_ShouldFocusTheFirstError_WhenNextIsPressedOnAnEmptyStep(string browser)
    {
        var page = await OpenAsync(browser, "/examples/stepper");
        var signUp = page.Tb().Stepper("Sign-up");

        await signUp.NextAsync();

        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Email" })).ToBeFocusedAsync();
        Assert.Equal("Account", await signUp.CurrentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Stepper_ShouldHighlightTheCurrentStepAndKeepTheLines_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/stepper", new() { ForcedColors = ForcedColors.Active });
        var highlight = await page.EvaluateAsync<string>(@"() => {
            const probe = document.body.appendChild(document.createElement('div'));
            probe.style.cssText = 'background: Highlight; forced-color-adjust: none';
            return getComputedStyle(probe).backgroundColor; }");

        var text = await page.EvaluateAsync<string>(@"() => {
            const probe = document.body.appendChild(document.createElement('div'));
            probe.style.cssText = 'background: CanvasText; forced-color-adjust: none';
            return getComputedStyle(probe).backgroundColor; }");

        await Expect(Booking(page).Locator("[aria-current=step] [data-part=indicator]"))
            .ToHaveCSSAsync("background-color", highlight);
        Assert.Equal(text, await Booking(page).Locator(".tb-stepper__header").First
            .EvaluateAsync<string>("header => getComputedStyle(header, '::after').backgroundColor"));
    }
}
