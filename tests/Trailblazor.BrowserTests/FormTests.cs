using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class FormTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Field(IPage page, string name) =>
        page.GetByRole(AriaRole.Textbox, new() { Name = name, Exact = true });

    private static ILocator Button(IPage page, string name) =>
        page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldShowEveryErrorAndFocusTheFirst_WhenASubmitFails(string browser)
    {
        var page = await OpenAsync(browser, "/examples/form");

        await Button(page, "Sign up").ClickAsync();

        await Expect(Field(page, "Leader's name")).ToBeFocusedAsync();
        await Expect(Field(page, "Leader's name")).ToHaveAccessibleDescriptionAsync("Enter the leader's name.");
        await Expect(page.GetByRole(AriaRole.Spinbutton, new() { Name = "Party size" }))
            .ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(page.GetByText("3 to fix.")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldFocusTheStartBox_WhenASubmitFailsOnTwoDatesThatCantBeRead(string browser)
    {
        var page = await OpenAsync(browser, "/form-reset");
        await page.Tb().DateRangePicker("Dates").EnterAsync("soon", "later");
        await Field(page, "Name").FocusAsync();

        await Button(page, "Send").ClickAsync();

        await Expect(page.Locator("[data-part=start-input]")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldKeepAButtonsOwnWidth_WhenTheButtonSitsAmongTheFields(string browser)
    {
        var page = await OpenAsync(browser, "/examples/form");
        // Two examples on this page render a form with this name, each with a Join button among the fields.
        var form = page.GetByRole(AriaRole.Form, new() { Name = "Trail club sign-up" }).First;

        var button = form.GetByRole(AriaRole.Button, new() { Name = "Join" });

        var formBox = (await form.BoundingBoxAsync())!;
        var join = (await button.BoundingBoxAsync())!;
        Assert.True(join.Width < formBox.Width / 2, $"The button is {join.Width}px wide in a {formBox.Width}px form.");
        Assert.Equal(formBox.X, join.X, tolerance: 1);
        // A FullWidth button still fills the form.
        await button.EvaluateAsync("button => button.classList.add('tb-button--full-width')");
        Assert.Equal(formBox.Width, (await button.BoundingBoxAsync())!.Width, tolerance: 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldSubmitAndReadTheFieldsMessages_WhenThePageIsInteractive(string browser)
    {
        var page = await OpenAsync(browser, "/examples/form");

        await page.Tb().Form("Trip sign-up").SubmitAsync();

        Assert.Equal(["Enter the leader's name.", "Enter how many are going.", "Read the safety notes first."],
            await page.Tb().Form("Trip sign-up").ErrorsAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReturn_WhenAValidSubmitTakesTheFormOffThePage(string browser)
    {
        var page = await OpenAsync(browser, "/form-submits");

        await page.Tb().Form("Feedback").SubmitAsync();

        await Expect(page.GetByText("Thanks, we'll be in touch.")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReturn_WhenTheFormIsDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/form-submits");

        await page.Tb().Form("Archived").SubmitAsync();

        await Expect(page.GetByText("Archived submits: 0")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldShowItsSubmitButtonBusyAndHandleOneSubmit_WhenMoreArriveWhileTheHandlerRuns(
        string browser)
    {
        var page = await OpenAsync(browser, "/form-submitting");
        await Field(page, "Guest").FillAsync("Robin");

        await Field(page, "Guest").PressAsync("Enter");

        await Expect(Button(page, "Book")).ToHaveAttributeAsync("aria-busy", "true");
        // Playwright treats aria-disabled as disabled and would wait until the timeout without Force.
        await Button(page, "Book").ClickAsync(new() { Force = true });
        await Field(page, "Guest").PressAsync("Enter");
        await Button(page, "Finish").ClickAsync();

        // Finish round-trips after both extra submits, so either would have been counted by now.
        await Expect(Button(page, "Book")).Not.ToHaveAttributeAsync("aria-busy", "true");
        await Expect(page.GetByTestId("bookings")).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Button_ShouldShowBusyAndSendOnce_WhenItSubmitsTheFormItsFormAttributeNamesFromOutside(
        string browser)
    {
        var page = await OpenAsync(browser, "/form-outside-button");
        await Field(page, "Destination").FillAsync("Eagle Ridge");

        await Button(page, "Send trip").ClickAsync();

        await Expect(Button(page, "Send trip")).ToHaveAttributeAsync("aria-busy", "true");
        // Playwright treats aria-disabled as disabled and would wait until the timeout without Force.
        await Button(page, "Send trip").ClickAsync(new() { Force = true });
        await Button(page, "Finish").ClickAsync();

        await Expect(Button(page, "Send trip")).Not.ToHaveAttributeAsync("aria-busy", "true");
        await Expect(page.GetByTestId("sent")).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Button_ShouldBeDisabled_WhenTheFormItsFormAttributeNamesFromOutsideIsDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/form-outside-button");

        await Button(page, "Lock").ClickAsync();

        await Expect(Button(page, "Send trip")).ToBeDisabledAsync();
        await Button(page, "Lock").ClickAsync();
        await Expect(Button(page, "Send trip")).ToBeEnabledAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldSubmitOnceInteractive_WhenThePageIsStillPrerendered(string browser)
    {
        var (page, held) = await OpenHeldAsync(browser, "/examples/form");

        var submitting = page.Tb().Form("Trip sign-up").SubmitAsync();
        await page.WaitForTimeoutAsync(300);
        held.SetResult();
        await submitting;

        await Expect(page.GetByText("3 to fix.")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldFocusTheFirstErrorAfterThePageReloads_WhenAStaticPostFails(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-form-submit");

        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();

        var ranger = page.GetByLabel("Ranger");
        await Expect(ranger).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(ranger).ToBeFocusedAsync();
        await Expect(page.GetByTestId("saved")).ToBeEmptyAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SummaryLink_ShouldFocusItsFieldOrTheGroupsFirstChoice_WhenThePageIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-form-submit");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Expect(page.GetByLabel("Ranger")).ToBeFocusedAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Season is required." }).ClickAsync();
        await Expect(page.GetByLabel("Summer")).ToBeFocusedAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Ranger is required." }).ClickAsync();
        await Expect(page.GetByLabel("Ranger")).ToBeFocusedAsync();

        Assert.EndsWith("/static-form-submit", page.Url, StringComparison.Ordinal);
    }

    // With JavaScript turned off, only the link's own address leads to the field.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SummaryLink_ShouldStayOnThePage_WhenItHasNoScript(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-form-submit", new() { JavaScriptEnabled = false });
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Ranger is required." }).ClickAsync();

        await Expect(page).ToHaveURLAsync(new Regex("/static-form-submit#tb-field-"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldFocusTheFirstErrorAfterAStaticPost_WhenOnSubmitAsksForIt(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-form-on-submit");

        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();

        var ranger = page.GetByLabel("Ranger");
        await Expect(ranger).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(ranger).ToBeFocusedAsync();
        await Expect(page.GetByTestId("saved")).ToBeEmptyAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldFocusTheFirstErrorEachTime_WhenAnEnhancedStaticPostFails(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-form-enhanced");
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save" });
        var ranger = page.GetByLabel("Ranger");

        await save.ClickAsync();
        await Expect(ranger).ToBeFocusedAsync();
        await save.ClickAsync();

        await Expect(save).Not.ToBeFocusedAsync();
        await Expect(ranger).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldMarkItsSubmitButtonBusyAndSendOnce_WhenAStaticPostIsUnderWay(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-form-submit");
        var posts = 0;
        await page.RouteAsync("**/static-form-submit*", async route =>
        {
            // The first post is held long enough for a second press to land while it is on its way.
            if (route.Request.Method == "POST" && ++posts == 1)
            {
                await Task.Delay(1500, TestContext.Current.CancellationToken);
            }

            await route.ContinueAsync();
        });

        // Playwright waits for a navigation to finish before it reads the page, so the page itself records the button
        // at each submit and makes the second press. Importing the script first gets the same module the startup
        // script loads, so its listener is in place by then.
        await page.EvaluateAsync("""
            async () => {
                await import(new URL('_content/Trailblazor/static-form.js', document.baseURI));
                window.addEventListener('submit', event => sessionStorage.setItem('busy', [
                    event.submitter.getAttribute('aria-busy'),
                    !!event.submitter.querySelector('[data-part=spinner]')].join(' ')));
                const form = document.querySelector('form');
                const save = form.querySelector('button[type=submit]');
                form.requestSubmit(save);
                setTimeout(() => form.requestSubmit(save), 500);
            }
            """);

        await Expect(page.GetByLabel("Ranger")).ToHaveAttributeAsync("aria-invalid", "true");
        Assert.Equal("true true", await page.EvaluateAsync<string>("() => sessionStorage.getItem('busy')"));
        Assert.Equal(1, posts);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldMarkItsSubmitButtonBusyUntilTheAnswerAndSendOnce_WhenAnEnhancedPostIsUnderWay(
        string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-form-enhanced");
        var posts = 0;
        await page.RouteAsync("**/static-form-enhanced*", async route =>
        {
            // The first post is held long enough for a second press to land while it is on its way.
            if (route.Request.Method == "POST" && ++posts == 1)
            {
                await Task.Delay(1500, TestContext.Current.CancellationToken);
            }

            await route.ContinueAsync();
        });
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save" });

        // The page records the button's aria-busy and text at the second submit, while the first post is on its way.
        await page.EvaluateAsync("""
            async () => {
                await import(new URL('_content/Trailblazor/static-form.js', document.baseURI));
                window.addEventListener('submit', event => sessionStorage.setItem('busy',
                    `${event.submitter.getAttribute('aria-busy')} ${event.submitter.textContent.trim()}`));
                const form = document.querySelector('form');
                const button = form.querySelector('button[type=submit]');
                form.requestSubmit(button);
                setTimeout(() => form.requestSubmit(button), 500);
            }
            """);

        // The answer lands in place, with no page load to take the mark away.
        await Expect(page.GetByLabel("Ranger")).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(save).Not.ToHaveAttributeAsync("aria-busy", "true");
        await Expect(save).Not.ToHaveClassAsync(new Regex("loading-label"));
        await Expect(save.Locator("[data-part=spinner]")).ToHaveCountAsync(0);
        Assert.Equal("true Saving", await page.EvaluateAsync<string>("() => sessionStorage.getItem('busy')"));
        Assert.Equal(1, posts);
    }

    public static TheoryData<string, bool> WithAndWithoutAnInteractivePart => new(
        from browser in AllBrowsers.Names from interactive in new[] { true, false } select (browser, interactive));

    [Theory, MemberData(nameof(WithAndWithoutAnInteractivePart))]
    public async Task Form_ShouldShowTheLabelTheAnswerRendered_WhenAnEnhancedPostChangesTheSubmitButton(string browser,
        bool interactive)
    {
        var page = await OpenStaticAsync(browser, "/static-form-enhanced");
        // Blazor updates a page with an interactive part, such as this layout's TbRoot, in another way than one with
        // none, so the other run takes the marks of the interactive parts out of the page.
        await page.RouteAsync("**/static-form-enhanced*", async route =>
        {
            var answer = await route.FetchAsync();
            var html = await answer.TextAsync();
            html = interactive ? html : Regex.Replace(html, "<!--Blazor:.*?-->", "", RegexOptions.Singleline);
            await route.FulfillAsync(new()
            {
                Response = answer,
                Body = route.Request.Method == "POST" ? html.Replace(">Save</span>", ">Try again</span>") : html,
            });
        });
        await page.ReloadAsync();
        await page.EvaluateAsync("() => import(new URL('_content/Trailblazor/static-form.js', document.baseURI))");

        await Button(page, "Save").ClickAsync();

        await Expect(Button(page, "Try again")).ToBeVisibleAsync();
        await Expect(page.Locator("button[type=submit] [data-part=spinner]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldLetItsSubmitButtonGoAfterTenSeconds_WhenAStaticPostLeavesThePageInPlace(
        string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-form-submit");
        // An answer with no content keeps the page, as a stopped post or a download would. Playwright waits on the
        // navigation that never finishes, so the page is read with script.
        await page.RouteAsync("**/static-form-submit*", route => route.Request.Method == "POST"
            ? route.FulfillAsync(new() { Status = 204 }) : route.ContinueAsync());
        const string Busy = "() => [document.querySelector('button[type=submit]').getAttribute('aria-busy'), "
            + "'tbSubmitting' in document.querySelector('form').dataset, "
            + "document.querySelector('button[type=submit]').textContent.trim()].join(' ')";
        await page.EvaluateAsync("""
            async () => {
                await import(new URL('_content/Trailblazor/static-form.js', document.baseURI));
                document.querySelector('form').requestSubmit(document.querySelector('button[type=submit]'));
            }
            """);
        await page.EvaluateAsync("() => new Promise(resolve => setTimeout(resolve, 50))");
        Assert.Equal("true true Saving", await page.EvaluateAsync<string>(Busy));

        // Waited out for real: after an answer like this, Chromium no longer runs Playwright's fake timers.
        await page.EvaluateAsync("() => new Promise(resolve => setTimeout(resolve, 10500))");

        Assert.Equal(" false Save", await page.EvaluateAsync<string>(Busy));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldKeepTheBusyStateTheAnswerRendered_WhenTenSecondsPassAfterAnEnhancedPost(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-form-enhanced");
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save" });
        await save.ClickAsync();
        await Expect(page.GetByLabel("Ranger")).ToHaveAttributeAsync("aria-invalid", "true");

        // Stands in for an answer that renders the button busy, as a Loading one does; the post's own timer, had it
        // been left to run, would take it off.
        await save.EvaluateAsync("save => save.setAttribute('aria-busy', 'true')");
        await page.EvaluateAsync("() => new Promise(resolve => setTimeout(resolve, 10500))");

        Assert.Equal("true", await save.GetAttributeAsync("aria-busy"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldLeaveItsSubmitButtonAlone_WhenAListenerOnTheFormCancelsAnEnhancedPost(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-form-enhanced");
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save" });

        // A listener on the form cancels the submit once, so Blazor sends nothing.
        await page.EvaluateAsync("""
            async () => {
                await import(new URL('_content/Trailblazor/static-form.js', document.baseURI));
                const form = document.querySelector('form');
                form.addEventListener('submit', event => event.preventDefault(), { once: true });
                form.requestSubmit(form.querySelector('button[type=submit]'));
            }
            """);
        await page.EvaluateAsync("() => new Promise(resolve => setTimeout(resolve, 50))");
        Assert.Null(await save.GetAttributeAsync("aria-busy"));
        await save.ClickAsync();

        await Expect(page.GetByLabel("Ranger")).ToHaveAttributeAsync("aria-invalid", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldKeepItsStepButtonsHidden_WhenAnEnhancedPostUpdatesItsNarrowPage(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-form-enhanced");
        var input = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Tents" });
        var increase = input.Locator("xpath=ancestor::*[@data-part='control'][1]/*[@data-part='increment']");
        await Expect(increase).ToBeHiddenAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();

        await Expect(page.GetByLabel("Ranger")).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(increase).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldLeaveItsSubmitButtonAlone_WhenAnotherListenerCancelsTheStaticPost(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-form-submit");
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save" });

        // A listener after the library's, on the window, cancels the post once.
        await page.EvaluateAsync("""
            async () => {
                await import(new URL('_content/Trailblazor/static-form.js', document.baseURI));
                window.addEventListener('submit', event => event.preventDefault(), { once: true });
                document.querySelector('form').requestSubmit(document.querySelector('button[type=submit]'));
            }
            """);
        await page.EvaluateAsync("() => new Promise(resolve => setTimeout(resolve, 50))");
        Assert.Null(await save.GetAttributeAsync("aria-busy"));
        await save.ClickAsync();

        await Expect(page.GetByLabel("Ranger")).ToHaveAttributeAsync("aria-invalid", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldFocusTheGroupsFirstRadio_WhenASubmitFailsOnARadioGroupFirst(string browser)
    {
        var page = await OpenAsync(browser, "/form-group-first");

        await page.GetByRole(AriaRole.Button, new() { Name = "Book" }).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Radio, new() { Name = "Meadow" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldSubmit_WhenEnterIsPressedInASingleLineField(string browser)
    {
        var page = await OpenAsync(browser, "/examples/form");

        await Field(page, "Meeting point").FillAsync("South trailhead");
        await Field(page, "Meeting point").PressAsync("Enter");

        await Expect(page.GetByText("Saved: South trailhead.")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FormExample_ShouldMoveFocusToTheErrorSummary_WhenSubmittedWithErrors(string browser)
    {
        var page = await OpenAsync(browser, "/examples/form");

        await Button(page, "Request permit").ClickAsync();

        var summary = page.GetByRole(AriaRole.Group, new() { Name = "There are 2 problems to fix." });
        await Expect(summary).ToBeFocusedAsync();
        await Expect(page).ToHaveTitleAsync("Error: Request a permit");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FormExample_ShouldMoveFocusToTheField_WhenAnErrorInTheSummaryIsFollowed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/form");
        await Button(page, "Request permit").ClickAsync();

        await Button(page, "Enter how many nights you'll stay.").ClickAsync();

        await Expect(page.GetByRole(AriaRole.Spinbutton, new() { Name = "Nights" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FormExample_ShouldDropTheErrorFromThePageTitle_WhenEveryErrorIsFixed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/form");
        await Button(page, "Request permit").ClickAsync();
        await Expect(page).ToHaveTitleAsync("Error: Request a permit");

        await Field(page, "Permit holder").FillAsync("Robin");
        await Field(page, "Permit holder").PressAsync("Tab");
        await page.Tb().NumberField("Nights").EnterAsync("2");

        await Expect(page).ToHaveTitleAsync("Form example");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FormExample_ShouldFocusTheFieldItIsAbout_WhenTheServerAnswersWithAnError(string browser)
    {
        var page = await OpenAsync(browser, "/examples/form");
        await Field(page, "Campsite").FillAsync("Ridge 12");

        await Button(page, "Reserve").ClickAsync();

        await Expect(Field(page, "Campsite")).ToBeFocusedAsync();
        await Expect(Field(page, "Campsite"))
            .ToHaveAccessibleDescriptionAsync(new Regex("Ridge 12 is already taken. Choose another campsite."));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldPostNumbersAndDatesIntact_WhenAStaticPageIsInAnotherCulture(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-culture?culture=de-DE");
        await Expect(page.GetByTestId("culture")).ToHaveTextAsync("de-DE");

        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("1.5|2026-07-02|1.5|1.5");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldPutFieldsAndTheirValuesBack_WhenItsResetButtonIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/form-reset");
        var size = page.GetByRole(AriaRole.Combobox, new() { Name = "Size" });
        await Expect(size).ToHaveAttributeAsync("data-ready", "");
        var bound = page.Locator("output");
        var first = await bound.TextContentAsync();
        await Field(page, "Name").FillAsync("");
        await page.GetByLabel("Count").FillAsync("9");
        await Field(page, "Age").FillAsync("40");
        await size.ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = "Large" }).ClickAsync();
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Guide" }).UncheckAsync();
        var trail = page.GetByRole(AriaRole.Combobox, new() { Name = "Trail" });
        await trail.FillAsync("Riv");
        await page.GetByRole(AriaRole.Option, new() { Name = "River" }).ClickAsync();
        await page.GetByLabel("Color").First.FillAsync("#112233");
        await Button(page, "Send").ClickAsync();
        await Expect(Field(page, "Name")).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(Field(page, "Name")).ToBeFocusedAsync();
        var reset = Button(page, "Start over");
        await reset.FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(bound).ToHaveTextAsync(first!);
        await Expect(reset).ToBeFocusedAsync();
        await Expect(Field(page, "Name")).ToHaveValueAsync("Robin");
        await Expect(Field(page, "Name")).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(page.GetByLabel("Count")).ToHaveValueAsync("3");
        await Expect(size).ToContainTextAsync("Small");
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Guide" })).ToBeCheckedAsync();
        await Expect(trail).ToHaveValueAsync("Ridge");
        await Expect(page.GetByLabel("Color").First).ToHaveValueAsync("#336699");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldClearUnreadableText_WhenItsResetButtonIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/form-reset");
        var start = page.Locator("[data-part=start-input]");
        var age = Field(page, "Age");
        var firstDate = await start.InputValueAsync();
        await age.FillAsync("old");
        await age.BlurAsync();
        await Expect(age).ToHaveAttributeAsync("aria-invalid", "true");
        await start.FillAsync("not a date");
        await start.BlurAsync();
        await Expect(start).ToHaveAttributeAsync("aria-invalid", "true");

        await Button(page, "Start over").ClickAsync();

        await Expect(age).ToHaveValueAsync("30");
        await Expect(age).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(start).ToHaveValueAsync(firstDate);
        await Expect(start).Not.ToHaveAttributeAsync("aria-invalid", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldLeaveTheResetToTheBrowser_WhenTheFormIsOnAStaticPage(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-form-reset");
        await Field(page, "Name").FillAsync("Sam");

        await Button(page, "Start over").ClickAsync();

        await Expect(Field(page, "Name")).ToHaveValueAsync("Robin");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FormExample_ShouldValidateAndPost_WhenItsStaticExampleIsOnAStaticPage(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-tbform");
        var send = Button(page, "Send report");

        await send.ClickAsync();
        await Expect(page.GetByText("Enter the trail's name.")).ToBeVisibleAsync();
        await Expect(page.Locator("output")).ToBeEmptyAsync();
        await Field(page, "Trail").FillAsync("Ridge loop");
        await send.ClickAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("Sent a report on Ridge loop.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldFocusTheFieldWithAnError_WhenAFieldAboveItIsOnlyMarkedInvalid(string browser)
    {
        var page = await OpenAsync(browser, "/form-invalid-first");

        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();

        await Expect(Field(page, "Name")).ToBeFocusedAsync();
        await Expect(Field(page, "Nickname")).ToHaveAttributeAsync("aria-invalid", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ShowErrors_ShouldFocusTheFieldAndLetTheUserTryAgain_WhenTheServerFindsAnError(string browser)
    {
        var page = await OpenAsync(browser, "/examples/form/server-errors");
        await Field(page, "Campsite").FillAsync("Ridge 12");

        for (var time = 0; time < 2; time++)
        {
            await Button(page, "Reserve").ClickAsync();

            await Expect(Field(page, "Campsite")).ToBeFocusedAsync();
            await Expect(Field(page, "Campsite")).ToHaveAccessibleDescriptionAsync(new Regex("already taken. Choose"));
        }

        var announced = page.Locator("[data-part=announcer]").GetByText("Ridge 12 is already taken. Choose another campsite.");
        await Expect(announced).ToHaveCountAsync(0);
        // Focus is already in the field, so it doesn't move there and have the message read out.
        await Field(page, "Campsite").PressAsync("Enter");
        await Expect(announced).ToHaveCountAsync(1);

        await Field(page, "Campsite").FillAsync("Ridge 14");
        await Button(page, "Reserve").ClickAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("Reserved Ridge 14.");
    }
}
