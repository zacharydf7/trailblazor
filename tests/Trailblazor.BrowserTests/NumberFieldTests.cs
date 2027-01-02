using System.Globalization;
using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class NumberFieldTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldFindTheField_WhenItIsRequiredAndItsLabelShowsAnAsterisk(string browser)
    {
        var page = await OpenStaticAsync(browser, "/examples/form");

        await page.Tb().NumberField("Party size").EnterAsync("4");

        await Expect(page.GetByRole(AriaRole.Spinbutton, new() { Name = "Party size" })).ToHaveValueAsync("4");
        await page.Tb().NumberField("Party size *").EnterAsync("5");
        await Expect(page.GetByRole(AriaRole.Spinbutton, new() { Name = "Party size" })).ToHaveValueAsync("5");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldCommitTheText_WhenAPlainOrFormattedFieldIsEntered(string browser)
    {
        // Not waiting for the page to be interactive, which the helper waits for itself.
        var page = await OpenStaticAsync(browser, "/examples/number-field");

        await page.Tb().NumberField("Quantity").EnterAsync("7");
        await page.Tb().NumberField("Budget").EnterAsync("2,500");

        await Expect(page.GetByText("Quantity value: 7", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByText("Budget value: 2500", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByLabel("Budget")).ToHaveValueAsync("$2,500.00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldPostTheText_WhenTheFieldIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-number");

        await page.Tb().NumberField("Price").EnterAsync("12.5");
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("12.5");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldShowTheLimitAndNotSubmit_WhenAStaticPostIsPastIt(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-number-limit");

        await page.GetByLabel("Copies").FillAsync("50");
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByText("Copies must be at most 10.")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("posted")).ToBeEmptyAsync();
        await Expect(page.GetByLabel("Copies")).ToHaveValueAsync("50");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldStepWithTheArrowKeys_WhenFocused(string browser)
    {
        var page = await OpenAsync(browser, "/examples/number-field");
        var quantity = page.GetByLabel("Quantity");

        await quantity.PressAsync("ArrowUp");
        await quantity.PressAsync("ArrowUp");
        await quantity.PressAsync("Tab");

        await Expect(page.GetByText("Quantity value: 3", new() { Exact = true })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldSkipItsStepButtons_WhenTabbing(string browser)
    {
        var page = await OpenAsync(browser, "/examples/number-field");
        await page.GetByLabel("Quantity").FocusAsync();

        await page.Keyboard.PressAsync("Tab");

        await Expect(page.GetByLabel("Weight")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldSayItNeedsANumber_WhenAnEmptyFieldGetsTextTheBrowserCannotRead(string browser)
    {
        var page = await OpenAsync(browser, "/examples/number-field");
        var copies = page.GetByLabel("Copy limit");

        await copies.PressSequentiallyAsync("1e");
        await copies.PressAsync("Tab");

        await Expect(copies).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(copies).ToHaveAccessibleDescriptionAsync("Copy limit must be a number.");
        Assert.True(await copies.EvaluateAsync<bool>("input => input.validity.badInput"),
            "The typed text was cleared.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldKeepTheUnreadableText_WhenItIsTypedAfterAValue(string browser)
    {
        var page = await OpenAsync(browser, "/examples/number-field");
        var quantity = page.GetByLabel("Quantity");

        await quantity.PressAsync("End");
        await quantity.PressSequentiallyAsync("e");
        await quantity.PressAsync("Tab");

        await Expect(quantity).ToHaveAttributeAsync("aria-invalid", "true");
        Assert.True(await quantity.EvaluateAsync<bool>("input => input.validity.badInput"),
            "The typed text was replaced.");
        await Expect(page.GetByText("Quantity value: 1", new() { Exact = true })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldClearTheError_WhenUnreadableTextIsDeleted(string browser)
    {
        var page = await OpenAsync(browser, "/examples/number-field");
        var copies = page.GetByLabel("Copy limit");
        await copies.PressSequentiallyAsync("1e");
        await copies.PressAsync("Shift+Tab");
        await Expect(copies).ToHaveAttributeAsync("aria-invalid", "true");

        await copies.ClearAsync();
        await copies.PressAsync("Shift+Tab");

        await Expect(copies).Not.ToHaveAttributeAsync("aria-invalid", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldExplainTheLimits_WhenATypedValueIsOutsideThem(string browser)
    {
        var page = await OpenAsync(browser, "/examples/number-field");
        var quantity = page.GetByLabel("Quantity");

        await quantity.FillAsync("12");
        await quantity.PressAsync("Tab");

        await Expect(quantity).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(quantity).ToHaveAccessibleDescriptionAsync("From 0 to 10. Quantity must be from 0 to 10.");
        await Expect(page.GetByText("Quantity value: 1", new() { Exact = true })).ToBeVisibleAsync();
    }

    // Playwright presses only the keys of a US keyboard.
    private static async Task TypeKeysAsync(ILocator input, string text)
    {
        await input.FocusAsync();
        foreach (var key in text)
        {
            await input.DispatchEventAsync("keydown", new { key = key.ToString(), bubbles = true, cancelable = true });
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberBox_ShouldTakeAnotherScriptsDigits_WhenTyped(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-number");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-tb-script", "");
        var price = page.GetByLabel("Price");
        await price.FillAsync("");

        await TypeKeysAsync(price, "٤٫٥");
        // Safari's own typing gives a script only the key, so the rest is for the other two.
        if (browser != "webkit")
        {
            await page.Keyboard.InsertTextAsync("۷");
        }

        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();
        await Expect(page.GetByTestId("posted")).ToHaveTextAsync(browser == "webkit" ? "4.5" : "4.57");
    }

    [Fact]
    public async Task NumberBox_ShouldAddTheDigitOrLeaveTheValueUnreadable_WhenChromiumIsInPersian()
    {
        var page = await OpenStaticAsync(BrowserFixture.ChromiumInPersian, "/static-number");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-tb-script", "");
        var price = page.GetByLabel("Price");
        async Task<bool> UnreadableAfterAsync(Func<Task> type)
        {
            await price.EvaluateAsync("input => input.value = '4.5'");
            await price.FocusAsync();
            await page.Keyboard.PressAsync("End");
            await type();
            return await price.EvaluateAsync<bool>("input => input.validity.badInput");
        }

        // It shows ۴٫۵, so its own 6 can't be read beside them.
        Assert.True(await UnreadableAfterAsync(() => page.Keyboard.PressAsync("6")));

        Assert.False(await UnreadableAfterAsync(() => TypeKeysAsync(price, "۶")));
        await Expect(price).ToHaveValueAsync("4.56");
        // It drops an Arabic 6, and 4.5 alone would pass for what was typed.
        Assert.True(await UnreadableAfterAsync(() => TypeKeysAsync(price, "٦")));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberBox_ShouldTakeAnotherScriptsDigitsUnlessItIsReadOnly_WhenPasted(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-number");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-tb-script", "");
        var price = page.GetByLabel("Price");
        await page.EvaluateAsync("""
            () => {
                const copied = document.body.appendChild(document.createElement('input'));
                copied.value = '١٬٢٣٤';
                copied.select();
            }
            """);
        await page.Keyboard.PressAsync("ControlOrMeta+C");

        await price.SelectTextAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+V");
        await Expect(price).ToHaveValueAsync("1234");
        await price.EvaluateAsync("input => { input.value = '5'; input.readOnly = true; }");
        await price.SelectTextAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+V");

        await Expect(price).ToHaveValueAsync("5");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldKeepEveryArrowStep_WhenEachUpdateIsSlowToComeBack(string browser)
    {
        // A lost step depends on timing, so a few page loads make a regression fail reliably.
        for (var load = 0; load < 4; load++)
        {
            var page = await OpenAsync(browser, "/slow-fields");
            var copies = page.GetByLabel("Copies");
            await copies.FocusAsync();

            for (var press = 0; press < 6; press++)
            {
                await page.Keyboard.PressAsync("ArrowUp");
            }

            await Expect(page.GetByTestId("copies")).ToHaveTextAsync("6");
            await Expect(copies).ToHaveValueAsync("6");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldShowTheValueInItsFormat_WhenTypedOrSteppedWithAFormat(string browser)
    {
        var page = await OpenAsync(browser, "/examples/number-field");
        var budget = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Budget" });

        await budget.FillAsync("2400.5");
        await budget.PressAsync("Tab");
        await Expect(budget).ToHaveValueAsync("$2,400.50");
        // The text box would move the caret on the arrow, so the field's script holds it.
        await page.EvaluateAsync(
            "() => document.addEventListener('keydown', event => window.held = event.defaultPrevented)");
        await budget.FocusAsync();
        await budget.PressAsync("ArrowUp");
        Assert.True(await page.EvaluateAsync<bool>("() => window.held"));

        // 2400.5 is off the step of 50, so the arrow goes to the next step up.
        await Expect(budget).ToHaveValueAsync("$2,450.00");
        await Expect(page.GetByText("Budget value: 2450", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(budget).ToHaveAttributeAsync("aria-valuetext", "$2,450.00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldStepFromTheTypedText_WhenAnArrowIsPressedBeforeItIsCommitted(string browser)
    {
        var page = await OpenAsync(browser, "/examples/number-field");
        var budget = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Budget" });

        await budget.FillAsync("2400");
        await budget.PressAsync("ArrowUp");

        await Expect(budget).ToHaveValueAsync("$2,450.00");
        await Expect(page.GetByText("Budget value: 2450", new() { Exact = true })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldRoundOrClampWhatIsTyped_WhenDecimalsOrClampToRangeIsSet(string browser)
    {
        var page = await OpenAsync(browser, "/examples/number-field");
        var discount = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Discount" });
        var group = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Group size" });

        await discount.FillAsync("12.6%");
        await discount.PressAsync("Tab");
        await group.FillAsync("30");
        await group.PressAsync("Tab");

        await Expect(discount).ToHaveValueAsync("13%");
        await Expect(group).ToHaveValueAsync("12");
        await Expect(group).Not.ToHaveAttributeAsync("aria-invalid", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldStayANumberBoxThatPosts_WhenAFormattedFieldIsInAStaticForm(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-number");
        var price = page.GetByLabel("Price");
        await Expect(price).ToHaveAttributeAsync("type", "number");

        await price.FillAsync("1234.50");
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("1234.50");
    }

    // Each size has its own padding and buttons, and End content takes room from the input.
    public static TheoryData<string, string> NarrowFields() => new(AllBrowsers.Names.SelectMany(browser =>
        new[] { (browser, "Tents"), (browser, "Stoves"), (browser, "Packs"), (browser, "Fuel") }));

    [Theory, MemberData(nameof(NarrowFields))]
    public async Task NumberField_ShouldHideItsStepButtonsUntilThereIsRoom_WhenItsColumnIsTooNarrowForThem(
        string browser, string label)
    {
        var page = await OpenAsync(browser, "/number-narrow");
        var input = page.GetByRole(AriaRole.Spinbutton, new() { Name = label });
        var increase = input.Locator("xpath=ancestor::*[@data-part='control'][1]/*[@data-part='increment']");

        await Expect(increase).ToBeHiddenAsync();
        // Once the page's fonts load: the input's width inside its padding, less the width its value's text needs. A
        // negative result means the value is cut off.
        var room = await input.EvaluateAsync<double>("""
            async input => {
                await document.fonts.ready;
                const style = getComputedStyle(input);
                const context = document.createElement('canvas').getContext('2d');
                context.font = `${style.fontWeight} ${style.fontSize} ${style.fontFamily}`;
                return input.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight)
                    - context.measureText(input.value).width;
            }
            """);
        Assert.True(room >= 0, $"The value needs {-room}px more than the input has.");
        await page.GetByTestId("column").EvaluateAsync("column => column.style.width = '320px'");

        await Expect(increase).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldHideItsStepButtonsUntilThereIsRoom_WhenTheNarrowPageIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-number-narrow");
        var input = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Tents" });
        var increase = input.Locator("xpath=ancestor::*[@data-part='control'][1]/*[@data-part='increment']");

        await Expect(increase).ToBeHiddenAsync();
        await page.GetByTestId("column").EvaluateAsync("column => column.style.width = '320px'");

        await Expect(increase).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldHideItsStepButtons_WhenTheClearButtonTakesTheirRoom(string browser)
    {
        var page = await OpenAsync(browser, "/number-narrow");
        var limit = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Limit" });
        var increase = limit.Locator("xpath=ancestor::*[@data-part='control'][1]/*[@data-part='increment']");
        // The narrowest column, to the nearest few pixels, with room for the step buttons but no more.
        await page.GetByTestId("clearable").EvaluateAsync("""
            async column => {
                const increase = column.querySelector('[data-part=increment]');
                for (let width = 80; width <= 320; width += 4) {
                    column.style.width = `${width}px`;
                    await new Promise(drawn => requestAnimationFrame(() => requestAnimationFrame(drawn)));
                    if (increase.getClientRects().length > 0) {
                        return;
                    }
                }
            }
            """);
        await Expect(increase).ToBeVisibleAsync();

        await page.Tb().NumberField("Limit").EnterAsync("120");

        await Expect(increase).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Clear" }).ClickAsync();
        await Expect(limit).ToBeFocusedAsync();
        await Expect(limit).ToHaveValueAsync("");
        await Expect(increase).ToBeVisibleAsync();
    }

    [Theory, MemberData(nameof(NarrowFields))]
    public async Task NumberField_ShouldHideItsStepButtons_WhenItsColumnNarrowedWhileItWasHidden(string browser,
        string label)
    {
        var page = await OpenAsync(browser, "/number-narrow");
        var column = page.GetByTestId("column");
        var increase = page.GetByRole(AriaRole.Spinbutton, new() { Name = label })
            .Locator("xpath=ancestor::*[@data-part='control'][1]/*[@data-part='increment']");
        await column.EvaluateAsync("column => column.style.width = '320px'");
        await Expect(increase).ToBeVisibleAsync();

        // Hidden, as in a tab panel that isn't selected, then shown again in a column too narrow for the buttons.
        // Each step waits two frames so the field sees the change. The check reads once instead of retrying, because a
        // retrying wait can pass on the state from before the field answered.
        await column.EvaluateAsync("""
            column => {
                column.hidden = true;
                return new Promise(drawn => requestAnimationFrame(() => requestAnimationFrame(drawn)));
            }
            """);
        await column.EvaluateAsync("""
            column => {
                column.style.width = '100px';
                column.hidden = false;
                return new Promise(drawn => requestAnimationFrame(() => requestAnimationFrame(drawn)));
            }
            """);

        Assert.False(await increase.IsVisibleAsync(), "The step buttons came back in a box too narrow for them.");
    }

    // WebKit alone draws nothing new after a style sheet that is on its way, as one a component brings with it can be.
    [Theory, InlineData("webkit")]
    public async Task NumberField_ShouldCauseNoResizeLoopError_WhenItIsAddedWhileAStyleSheetLoads(string browser)
    {
        var page = await OpenAsync(browser, "/number-narrow");
        var gate = Guid.NewGuid().ToString();
        await page.EvaluateAsync("""
            gate => {
                window.errors = [];
                addEventListener('error', event => errors.push(event.message));
                document.body.prepend(Object.assign(document.createElement('link'),
                    { rel: 'stylesheet', href: `slow.css?wait=0&gate=${gate}` }));
            }
            """, gate);

        await page.GetByRole(AriaRole.Button, new() { Name = "Add a field" }).ClickAsync();
        var added = page.GetByLabel("Added", new() { Exact = true });
        await added.WaitForAsync(new() { State = WaitForSelectorState.Attached });
        await page.WaitForTimeoutAsync(500);
        await page.EvaluateAsync("gate => fetch(`open-gate?gate=${gate}`)", gate);

        await Expect(added).ToBeVisibleAsync();
        Assert.Empty(await page.EvaluateAsync<string[]>("() => window.errors"));
    }

    private async Task<IPage> OpenStepAsync(string browser, BrowserNewContextOptions? options = null, string query = "")
    {
        var page = await OpenAsync(browser, "/number-step" + query, options);
        await Expect(page.GetByRole(AriaRole.Spinbutton, new() { Name = "Copies" })).ToHaveValueAsync("5");
        return page;
    }

    private static ILocator StepButton(IPage page, string name) =>
        page.Locator("[data-part=control]").Filter(new()
        {
            Has = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Copies" }),
        }).GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private static ILocator Chosen(IPage page) =>
        page.GetByRole(AriaRole.Status, new() { Name = "Copies chosen", Exact = true });

    // Tip holds 1.5 with steps from zero, and Fee holds 2 with steps from its Min of 0.5.
    public static TheoryData<string, string, string, string, string> OffStepMoves() => new(
        from browser in AllBrowsers.Names
        from move in new[]
        {
            (Field: "Tip", Key: "ArrowUp", Button: "increment", Landed: "2"),
            (Field: "Tip", Key: "ArrowDown", Button: "decrement", Landed: "1"),
            (Field: "Fee", Key: "ArrowUp", Button: "increment", Landed: "2.5"),
            (Field: "Fee", Key: "ArrowDown", Button: "decrement", Landed: "1.5"),
        }
        select (browser, move.Field, move.Key, move.Button, move.Landed));

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldSubmitANumberOffTheStepAndStillStepIt_WhenItKeepsTheBrowsersChecks(string browser)
    {
        var page = await OpenAsync(browser, "/step-form");
        var weight = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Weight" });
        await Expect(weight).ToHaveAttributeAsync("data-ready", "");

        await weight.FillAsync("1.6");
        await weight.PressAsync("Enter");
        await Expect(page.GetByTestId("submitted")).ToHaveTextAsync("1.6");

        await weight.PressAsync("ArrowUp");
        await Expect(weight).ToHaveValueAsync("1.75");
        await weight.FillAsync("1.9");
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();
        await Expect(page.GetByTestId("submitted")).ToHaveTextAsync("1.9");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldPostValuesOffTheirSteps_WhenAStaticFormKeepsTheBrowsersChecks(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-step-form");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-tb-script", "");
        var weight = page.GetByLabel("Weight");

        await weight.PressAsync("ArrowUp");
        await Expect(weight).ToHaveValueAsync("1.75");
        await weight.FillAsync("1.6");
        await page.GetByLabel("Opens").FillAsync("08:40");
        await page.GetByLabel("Starts").FillAsync("2026-06-03T14:35");
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("1.6 | 08:40 | 2026-06-03 14:35");
    }

    [Theory, MemberData(nameof(OffStepMoves))]
    public async Task StepButton_ShouldLandWhereTheArrowLands_WhenTheValueIsOffTheStep(string browser, string field,
        string key, string button, string landed)
    {
        var arrows = await OpenAsync(browser, "/number-step");
        var buttons = await OpenAsync(browser, "/number-step");
        var arrowed = arrows.GetByRole(AriaRole.Spinbutton, new() { Name = field });
        var clicked = buttons.GetByRole(AriaRole.Spinbutton, new() { Name = field });
        await Expect(arrowed).ToHaveAttributeAsync("data-ready", "");
        await Expect(clicked).ToHaveAttributeAsync("data-ready", "");

        await arrowed.PressAsync(key);
        await arrowed.BlurAsync();
        await clicked.Locator("xpath=..").Locator($"[data-part={button}]").ClickAsync();

        await Expect(arrows.GetByLabel($"{field} chosen")).ToHaveTextAsync(landed);
        await Expect(buttons.GetByLabel($"{field} chosen")).ToHaveTextAsync(landed);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StepButton_ShouldMoveFocusToTheInput_WhenClicked(string browser)
    {
        var page = await OpenStepAsync(browser);
        var copies = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Copies" });

        await StepButton(page, "Increase").ClickAsync();

        await Expect(copies).ToBeFocusedAsync();
        await Expect(Chosen(page)).ToHaveTextAsync("6");
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Chosen(page)).ToHaveTextAsync("7");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StepButton_ShouldLeaveFocusInTheInput_WhenItReachesALimitAndTurnsOff(string browser)
    {
        var page = await OpenStepAsync(browser);
        var copies = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Copies" });
        await copies.FocusAsync();

        for (var clicks = 0; clicks < 5; clicks++)
        {
            await StepButton(page, "Increase").ClickAsync();
        }

        await Expect(StepButton(page, "Increase")).ToBeDisabledAsync();
        await Expect(copies).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Chosen(page)).ToHaveTextAsync("9");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StepButton_ShouldLeaveFocusInTheInput_WhenPressedAfterTurningOff(string browser)
    {
        var page = await OpenStepAsync(browser);
        var copies = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Copies" });
        await copies.FillAsync("10");
        await copies.PressAsync("Enter");
        await Expect(StepButton(page, "Increase")).ToBeDisabledAsync();
        var box = (await StepButton(page, "Increase").BoundingBoxAsync())!;

        await page.Mouse.ClickAsync(box.X + box.Width / 2, box.Y + box.Height / 2);

        await Expect(copies).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Chosen(page)).ToHaveTextAsync("9");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StepButton_ShouldCommitTheTypedText_WhenPressedAfterTurningOff(string browser)
    {
        var page = await OpenStepAsync(browser);
        var copies = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Copies" });
        await copies.FillAsync("10");
        await copies.PressAsync("Enter");
        await Expect(StepButton(page, "Increase")).ToBeDisabledAsync();
        await copies.FillAsync("3");
        var box = (await StepButton(page, "Increase").BoundingBoxAsync())!;

        await page.Mouse.ClickAsync(box.X + box.Width / 2, box.Y + box.Height / 2);

        await Expect(Chosen(page)).ToHaveTextAsync("3");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Box_ShouldLeaveTypedTextUncommitted_WhenItsPaddingIsPressed(string browser)
    {
        var page = await OpenStepAsync(browser);
        var copies = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Copies" });
        await copies.FillAsync("10");
        await copies.PressAsync("Enter");
        await Expect(StepButton(page, "Increase")).ToBeDisabledAsync();
        await copies.FillAsync("3");
        var box = (await copies.Locator("xpath=ancestor::*[@data-part='control'][1]").BoundingBoxAsync())!;

        await page.Mouse.ClickAsync(box.X + 2, box.Y + box.Height / 2);

        // Leaving the field would commit, so this waits in it for a commit that shouldn't come.
        await page.WaitForTimeoutAsync(500);
        await Expect(copies).ToBeFocusedAsync();
        await Expect(Chosen(page)).ToHaveTextAsync("10");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StepButton_ShouldKeepItsStep_WhenFocusLeavesBeforeTheStepRenders(string browser)
    {
        var page = await OpenStepAsync(browser);
        var copies = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Copies" });
        await copies.FocusAsync();

        // The click and the leaving in one script, so no render can come between them.
        await StepButton(page, "Increase").EvaluateAsync("""
            button => {
                button.dispatchEvent(new MouseEvent('mousedown', { bubbles: true, cancelable: true }));
                button.click();
                document.activeElement.blur();
            }
            """);

        await ClickElsewhereAsync(page);

        await Expect(Chosen(page)).ToHaveTextAsync("6");
        await Expect(copies).ToHaveValueAsync("6");
    }

    private static async Task ClickElsewhereAsync(IPage page)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Elsewhere" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Elsewhere clicks", Exact = true })).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StepButton_ShouldKeepTheValueAsItIs_WhenFocusLeavesAPlainFieldThatRoundsItsText(string browser)
    {
        var page = await OpenStepAsync(browser);
        var rate = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Rate" });
        var chosen = page.GetByRole(AriaRole.Status, new() { Name = "Rate chosen", Exact = true });
        await page.Locator("[data-part=control]").Filter(new() { Has = rate }).Locator("[data-part=increment]").ClickAsync();
        await Expect(chosen).ToHaveTextAsync("1.125");

        await ClickElsewhereAsync(page);

        await Expect(chosen).ToHaveTextAsync("1.125");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StepButton_ShouldKeepBothSteps_WhenASecondPressComesBeforeTheFirstRenders(string browser)
    {
        var page = await OpenStepAsync(browser);
        await page.GetByRole(AriaRole.Spinbutton, new() { Name = "Copies" }).FocusAsync();

        // Both clicks in one script, so no render can come between them, however fast the server is.
        await StepButton(page, "Increase").EvaluateAsync("""
            button => {
                for (let press = 0; press < 2; press++) {
                    button.dispatchEvent(new MouseEvent('mousedown', { bubbles: true, cancelable: true }));
                    button.click();
                }
            }
            """);

        await Expect(Chosen(page)).ToHaveTextAsync("7");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StepButton_ShouldStepFromTheTypedText_WhenClickedBeforeItIsCommitted(string browser)
    {
        var page = await OpenStepAsync(browser);
        var copies = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Copies" });
        await copies.FillAsync("2");

        await StepButton(page, "Increase").ClickAsync();

        await Expect(Chosen(page)).ToHaveTextAsync("3");
        await Expect(copies).ToHaveValueAsync("3");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StepButton_ShouldStepFromTheValueNotTheShownText_WhenClickedWithNothingTyped(string browser)
    {
        var page = await OpenAsync(browser, "/number-format");
        var tip = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Tip" });
        var field = page.Locator("[data-part=control]").Filter(new() { Has = tip });
        await tip.FocusAsync();

        await field.Locator("[data-part=increment]").ClickAsync();
        await Expect(page.GetByTestId("tip")).ToHaveTextAsync("10.25");
        await field.Locator("[data-part=increment]").ClickAsync();

        await Expect(page.GetByTestId("tip")).ToHaveTextAsync("10.50");
    }

    [Fact]
    public async Task StepButton_ShouldLeaveTheInputUnfocused_WhenTappedAfterTurningOff()
    {
        var page = await OpenStepAsync("chromium", new() { HasTouch = true, IsMobile = true });
        var copies = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Copies" });
        await copies.FillAsync("10");
        await copies.PressAsync("Enter");
        await Expect(StepButton(page, "Increase")).ToBeDisabledAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Elsewhere" }).FocusAsync();
        var box = (await StepButton(page, "Increase").BoundingBoxAsync())!;

        await page.Touchscreen.TapAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        // A tap's mouse events come a moment later, and anything they did would show by then.
        await page.EvaluateAsync("() => new Promise(resolve => setTimeout(resolve, 100))");

        await Expect(copies).Not.ToBeFocusedAsync();
    }

    [Fact]
    public async Task StepButton_ShouldLeaveFocusAlone_WhenTapped()
    {
        var page = await OpenStepAsync("chromium", new() { HasTouch = true });
        var elsewhere = page.GetByRole(AriaRole.Button, new() { Name = "Elsewhere" });
        await elsewhere.FocusAsync();
        var box = (await StepButton(page, "Increase").BoundingBoxAsync())!;

        await page.Touchscreen.TapAsync(box.X + box.Width / 2, box.Y + box.Height / 2);

        await Expect(Chosen(page)).ToHaveTextAsync("6");
        await Expect(elsewhere).ToBeFocusedAsync();
    }

    [Fact]
    public async Task StepButton_ShouldNotStep_WhenHeldByATouchAfterTurningOff()
    {
        // A touch laptop: the main pointer stays fine, so the turned-off button passes the touch through to the box.
        var page = await OpenStepAsync("chromium", new() { HasTouch = true });
        var copies = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Copies" });
        await copies.FillAsync("10");
        await copies.PressAsync("Enter");
        await Expect(StepButton(page, "Increase")).ToBeDisabledAsync();
        await copies.FillAsync("3");
        var box = (await StepButton(page, "Increase").BoundingBoxAsync())!;
        var session = await page.Context.NewCDPSessionAsync(page);

        // Held long enough that a commit on touching down would turn the button back on before the lift's click.
        await DialogMoveAndResizeTests.TouchAsync(session, "touchStart", box.X + box.Width / 2, box.Y + box.Height / 2);
        await page.WaitForTimeoutAsync(300);
        await DialogMoveAndResizeTests.TouchAsync(session, "touchEnd", null, null);
        await page.WaitForTimeoutAsync(500);

        // Focus left the field, which commits the text, but nothing stepped.
        await Expect(Chosen(page)).ToHaveTextAsync("3");
    }

    // WebAssembly commits the text as the tap's blur is handled, in time for the tap's click to find the button on.
    [Fact]
    public async Task StepButton_ShouldNotStep_WhenTappedWhileOffInWebAssembly()
    {
        var page = await OpenStepAsync("chromium", new() { HasTouch = true }, "?mode=webassembly");
        var copies = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Copies" });
        await copies.FillAsync("10");
        await copies.PressAsync("Enter");
        await Expect(StepButton(page, "Increase")).ToBeDisabledAsync();
        await copies.FillAsync("3");
        var box = (await StepButton(page, "Increase").BoundingBoxAsync())!;

        await page.Touchscreen.TapAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await Expect(StepButton(page, "Increase")).ToBeEnabledAsync();
        await Expect(Chosen(page)).ToHaveTextAsync("3");
        await page.Touchscreen.TapAsync(box.X + box.Width / 2, box.Y + box.Height / 2);

        await Expect(Chosen(page)).ToHaveTextAsync("4");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldStepFromTheValueNotTheShownText_WhenNothingWasTyped(string browser)
    {
        var page = await OpenAsync(browser, "/number-format");
        var tip = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Tip" });
        var rate = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Rate" });

        await tip.PressAsync("ArrowUp");
        await Expect(page.GetByTestId("tip")).ToHaveTextAsync("10.25");
        await tip.PressAsync("ArrowUp");
        await rate.PressAsync("ArrowUp");

        await Expect(page.GetByTestId("tip")).ToHaveTextAsync("10.50");
        await Expect(page.GetByTestId("rate")).ToHaveTextAsync("0.125");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldUpdateAsTypedAndFormatOnLeaving_WhenUpdateOnInputIsSet(string browser)
    {
        var page = await OpenAsync(browser, "/number-live");
        var budget = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Budget" });
        var copies = page.GetByLabel("Copies");

        await budget.FillAsync("");
        await budget.PressSequentiallyAsync("125");
        await Expect(page.GetByTestId("budget")).ToHaveTextAsync("125");
        await Expect(budget).ToHaveValueAsync("125");
        await copies.PressSequentiallyAsync("42");
        await Expect(page.GetByTestId("copies")).ToHaveTextAsync("42");

        await Expect(budget).ToHaveValueAsync("$125.00");
        await Expect(copies).ToHaveValueAsync("42");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StepButton_ShouldKeepSteppingAndChangeTheValueOnce_WhenHeldAndLetGo(string browser)
    {
        var page = await OpenAsync(browser, "/number-step");
        var seats = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Seats" });
        await Expect(seats).ToHaveAttributeAsync("data-ready", "");
        var increase = seats.Locator("xpath=..").Locator("[data-part=increment]");

        await increase.HoverAsync();
        await page.Mouse.DownAsync();
        // Past the first pause, steps repeat while the field shows them, before the value changes.
        await Expect(seats).ToHaveValueAsync(new Regex("^([7-9]|[1-9][0-9]+)$"));
        await Expect(page.GetByLabel("Seat changes")).ToHaveTextAsync("0");
        await page.WaitForTimeoutAsync(500);
        await page.Mouse.UpAsync();
        // Events reach the server in order, so once this click counts, the release and its click have been handled.
        await page.GetByRole(AriaRole.Button, new() { Name = "Elsewhere" }).ClickAsync();
        await Expect(page.GetByLabel("Elsewhere clicks")).ToHaveTextAsync("1");

        await Expect(page.GetByLabel("Seat changes")).ToHaveTextAsync("1");
        var chosen = int.Parse(await page.GetByLabel("Seats chosen").TextContentAsync() ?? "",
            CultureInfo.InvariantCulture);
        Assert.True(chosen > 7, $"Only {chosen} after holding.");
        await Expect(seats).ToHaveValueAsync(chosen.ToString(CultureInfo.InvariantCulture));
    }

    // Presses Seats' increase button and leaves it down, returning once its steps show.
    private async Task<(IPage Page, ILocator Seats, ILocator Increase)> HoldAsync(string browser)
    {
        var page = await OpenAsync(browser, "/number-step");
        var seats = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Seats" });
        await Expect(seats).ToHaveAttributeAsync("data-ready", "");
        var increase = seats.Locator("xpath=..").Locator("[data-part=increment]");
        await increase.HoverAsync();
        await page.Mouse.DownAsync();
        await Expect(seats).ToHaveValueAsync(new Regex("^([7-9]|[1-9][0-9]+)$"));
        return (page, seats, increase);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StepButton_ShouldPauseWhileThePointerIsOffIt_WhenHeld(string browser)
    {
        var (page, seats, increase) = await HoldAsync(browser);

        await page.GetByRole(AriaRole.Button, new() { Name = "Elsewhere" }).HoverAsync();
        // The first wait lets a step already on its way show. The second is long enough for a few more if the hold went
        // on.
        await page.WaitForTimeoutAsync(200);
        var paused = await seats.InputValueAsync();
        await page.WaitForTimeoutAsync(500);
        Assert.Equal(paused, await seats.InputValueAsync());
        await increase.HoverAsync();
        await Expect(seats).Not.ToHaveValueAsync(paused);
        await Expect(page.GetByLabel("Seat changes")).ToHaveTextAsync("0");
        await page.Mouse.UpAsync();

        await Expect(page.GetByLabel("Seat changes")).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StepButton_ShouldStopStepping_WhenTheFieldTurnsOffAndOnDuringAHold(string browser)
    {
        var (page, seats, increase) = await HoldAsync(browser);

        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).DispatchEventAsync("click");
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("1");
        await Expect(increase).ToBeEnabledAsync();
        await page.WaitForTimeoutAsync(500);
        await Expect(seats).ToHaveValueAsync("5");
        await page.Mouse.UpAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Elsewhere" }).ClickAsync();
        await Expect(page.GetByLabel("Elsewhere clicks")).ToHaveTextAsync("1");

        await Expect(page.GetByLabel("Seat changes")).ToHaveTextAsync("0");
    }

    public static TheoryData<string, bool> HeldButtons => new(
        from browser in AllBrowsers.Names from moved in new[] { false, true } select (browser, moved));

    // A listener on the button itself, which an app's script may add, doesn't hear the click either, in a window of its
    // own too. A message that shows as the press starts can move the button, which would otherwise still get the click.
    [Theory, MemberData(nameof(HeldButtons))]
    public async Task StepButton_ShouldHoldBackTheClickThatEndsAHold_WhenLetGo(string browser, bool moved)
    {
        var page = await OpenAsync(browser, "/number-step");
        var seats = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Seats" });
        await Expect(seats).ToHaveAttributeAsync("data-ready", "");
        var increase = seats.Locator("xpath=..").Locator("[data-part=increment]");
        await increase.EvaluateAsync(
            "button => { window.clicks = 0; button.addEventListener('click', () => window.clicks++); }");

        await increase.HoverAsync();
        await page.Mouse.DownAsync();
        if (moved)
        {
            await page.EvaluateAsync("() => { document.body.style.paddingTop = '200px'; }");
        }

        await Expect(seats).ToHaveValueAsync(new Regex("^([7-9]|[1-9][0-9]+)$"));
        await page.Mouse.UpAsync();

        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.clicks"));
    }

    [Fact]
    public async Task StepButton_ShouldStepFromTheTypedTextAndChangeTheValueOnce_WhenHeldByATouch()
    {
        var page = await OpenStepAsync("chromium", new() { HasTouch = true });
        var seats = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Seats" });
        await seats.FillAsync("42");
        var box = (await seats.Locator("xpath=..").Locator("[data-part=increment]").BoundingBoxAsync())!;
        var session = await page.Context.NewCDPSessionAsync(page);

        await DialogMoveAndResizeTests.TouchAsync(session, "touchStart", box.X + box.Width / 2, box.Y + box.Height / 2);
        await page.WaitForTimeoutAsync(900);
        await DialogMoveAndResizeTests.TouchAsync(session, "touchEnd", null, null);
        // Events reach the server in order, so once this click counts, the lift and its click have been handled.
        await page.WaitForTimeoutAsync(500);
        await page.GetByRole(AriaRole.Button, new() { Name = "Elsewhere" }).ClickAsync();
        await Expect(page.GetByLabel("Elsewhere clicks")).ToHaveTextAsync("1");

        // The typed 42 committed as the hold started, then the held steps changed the value once more.
        await Expect(page.GetByLabel("Seat changes")).ToHaveTextAsync("2");
        var chosen = int.Parse(await page.GetByLabel("Seats chosen").TextContentAsync() ?? "",
            CultureInfo.InvariantCulture);
        Assert.InRange(chosen, 43, 500);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Field_ShouldTakeALargeStep_WhenPageUpOrPageDownIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/number-step");
        var seats = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Seats" });
        var price = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Price" });
        await Expect(price).ToHaveAttributeAsync("data-ready", "");

        await seats.FocusAsync();
        await page.Keyboard.PressAsync("PageUp");
        await Expect(page.GetByLabel("Seats chosen")).ToHaveTextAsync("30");
        await page.Keyboard.PressAsync("PageDown");
        await Expect(page.GetByLabel("Seats chosen")).ToHaveTextAsync("5");
        await price.FocusAsync();
        await page.Keyboard.PressAsync("PageUp");

        await Expect(page.GetByLabel("Price chosen")).ToHaveTextAsync("30");
        await Expect(price).ToHaveValueAsync("30.00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldKeepItsValue_WhenTheWheelTurnsOverItWhileFocused(string browser)
    {
        var page = await OpenAsync(browser, "/number-step");
        var copies = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Copies" });
        await Expect(copies).ToHaveAttributeAsync("data-ready", "");
        await copies.FocusAsync();
        var box = (await copies.BoundingBoxAsync())!;

        await page.Mouse.MoveAsync(box.X + box.Width / 4, box.Y + box.Height / 2);
        await page.Mouse.WheelAsync(0, -100);
        var shown = await copies.InputValueAsync();
        // Events reach the server in order, so once this click counts, any change from the wheel has too.
        await page.GetByRole(AriaRole.Button, new() { Name = "Elsewhere" }).ClickAsync();
        await Expect(page.GetByLabel("Elsewhere clicks")).ToHaveTextAsync("1");

        Assert.Equal(("5", "5"), (shown, await page.GetByLabel("Copies chosen").TextContentAsync()));
        await Expect(copies).ToBeEditableAsync();
    }
}
