using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class DateTimePickerTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator OpenButton(IPage page) => page.GetByRole(AriaRole.Button, new() { Name = "Choose a date" });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Picker_ShouldShowTheWholeDate_WhenItsFieldIsCentered(string browser)
    {
        var page = await OpenAsync(browser, "/examples/date-time-picker");
        var date = page.Locator(".tb-field").Filter(new() { Has = page.GetByText("Gates open", new() { Exact = true }) })
            .Locator("[data-part=date-input]");
        await CenterFieldAsync(date);

        Assert.True(await ShowsWholeValueAsync(date));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Picker_ShouldShowTheWholeTime_WhenItsDayPeriodIsWiderThanItsDigits(string browser)
    {
        var page = await OpenAsync(browser, "/date-time-picker-korean");
        var time = page.Locator("[data-part=time-input]");
        await Expect(time).ToHaveValueAsync(new Regex("오후 10:48"));
        await CenterFieldAsync(time);

        Assert.True(await ShowsWholeValueAsync(time));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Picker_ShouldShowTheWholeLongDate_WhenItsFieldIsCentered(string browser)
    {
        var page = await OpenAsync(browser, "/date-time-picker-long-format");
        var date = page.Locator("[data-part=date-input]");
        await Expect(date).ToHaveValueAsync("Wednesday, September 23, 2026");
        await CenterFieldAsync(date);

        Assert.True(await ShowsWholeValueAsync(date));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Picker_ShouldShowTheWholePlaceholder_WhenItsDocsExampleIsShownOnADesktopOrAPhone(string browser)
    {
        // The docs examples' stages shrink to fit their pickers, which then size their own date boxes.
        foreach (var width in new[] { 1440, 390 })
        {
            var page = await OpenDocsAsync(browser, "components/date-time-picker",
                new() { ViewportSize = new() { Width = width, Height = 844 } });
            foreach (var (label, placeholder) in
                new[] { ("Try this picker", "MM/DD/YYYY"), ("Ranger shift starts", "Year first") })
            {
                var name = page.GetByText(label, new() { Exact = true });
                var date = page.Locator(".tb-field").Filter(new() { Has = name }).Locator("[data-part=date-input]");
                await Expect(date).ToHaveAttributeAsync("placeholder", placeholder);
                Assert.True(await ShowsWholeValueAsync(date, placeholder: true),
                    $"{placeholder} is cut off at {width}px.");
            }
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Picker_ShouldShowTheWholePlaceholder_WhenItIsLongerThanAnyDate(string browser)
    {
        var page = await OpenAsync(browser, "/date-time-picker-placeholder");
        var date = page.Locator("[data-part=date-input]");
        await Expect(date).ToHaveAttributeAsync("placeholder", "First day of the hike");
        await CenterFieldAsync(date);

        Assert.True(await ShowsWholeValueAsync(date, placeholder: true));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Picker_ShouldStayInsideItsGridColumn_WhenTheColumnIsNarrowerThanItsPlaceholder(string browser)
    {
        var page = await OpenAsync(browser, "/date-time-picker-placeholder");
        var date = page.Locator("[data-part=date-input]");
        await Expect(date).ToHaveAttributeAsync("placeholder", "First day of the hike");

        // Room for the longest date but not the placeholder: the date box gives way, so the field, its boxes and its
        // buttons end inside the column.
        await StyleFieldsParentAsync(date, new { display = "grid", gridTemplateColumns = "1fr", width = "19rem" });
        Assert.True(await page.Locator(".tb-field").EvaluateAsync<bool>("""
            field => {
                const parent = field.parentElement.getBoundingClientRect().right;
                const control = field.querySelector('.tb-field__control').getBoundingClientRect().right;
                return control <= parent + 0.5 && [...field.querySelectorAll('input, button')]
                    .every(part => part.getBoundingClientRect().right <= control + 0.5);
            }
            """));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Picker_ShouldKeepItsBoxesAndButtonsInsideTheField_WhenItsContainerIsNarrow(string browser)
    {
        var page = await OpenAsync(browser, "/examples/date-time-picker");
        var field = page.Locator(".tb-field").Filter(new() { Has = page.GetByText("Guided hike starts") });
        await StyleFieldsParentAsync(field.Locator("[data-part=date-input]"), new { width = "16rem" });

        // The date box gives way, so the time box and both buttons end inside the field's border.
        Assert.True(await field.Locator(".tb-field__control").EvaluateAsync<bool>(
            "control => [...control.querySelectorAll('input, button')].every(part => "
            + "part.getBoundingClientRect().right <= control.getBoundingClientRect().right + 0.5)"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Picker_ShouldPickADayWithTheKeysAndKeepTheTime_WhenTheCalendarButtonIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/date-time-picker");
        await Expect(OpenButton(page)).ToHaveAttributeAsync("data-ready", "");
        await OpenButton(page).FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Grid).GetByRole(AriaRole.Button,
            new() { Name = "Wednesday, June 3, 2026, selected", Exact = true })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByTestId("start")).ToHaveTextAsync("2026-06-10 14:30");
        await Expect(page.Tb().DateTimePicker("Starts").DateInput).ToHaveValueAsync("6/10/2026");
        await Expect(OpenButton(page)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Picker_ShouldMoveFromTheDateToTheCalendarButtonToTheTime_WhenTabIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/date-time-picker");
        var picker = page.Tb().DateTimePicker("Starts");
        await Expect(OpenButton(page)).ToHaveAttributeAsync("data-ready", "");
        await picker.DateInput.FocusAsync();

        await page.Keyboard.PressAsync("Tab");
        await Expect(OpenButton(page)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(picker.TimeInput).ToBeFocusedAsync();
        await Expect(picker.TimeInput).ToHaveAccessibleNameAsync("Starts Time");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Picker_ShouldKeepTheDate_WhenTheTimeBoxIsFilled(string browser)
    {
        var page = await OpenAsync(browser, "/date-time-picker");
        var time = page.Tb().DateTimePicker("Starts").TimeInput;

        await time.FillAsync("09:15");
        await time.PressAsync("Tab");

        await Expect(page.GetByTestId("start")).ToHaveTextAsync("2026-06-03 09:15");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Picker_ShouldKeepTheDateAndPickTheTime_WhenTheTimeBoxsListIsUsedWithTheKeys(string browser)
    {
        var page = await OpenAsync(browser, "/date-time-picker");
        var time = page.Tb().DateTimePicker("Starts").TimeInput;
        await Expect(time).ToHaveAttributeAsync("data-ready", "");
        await time.FocusAsync();

        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(time).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByTestId("start")).ToHaveTextAsync("2026-06-03 15:00");
        await Expect(time).ToHaveValueAsync(new Regex(@"^3:00\sPM$"));
        await Expect(time).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Picker_ShouldPickTheClickedTime_WhenTheClockButtonOpensTheList(string browser)
    {
        var page = await OpenAsync(browser, "/date-time-picker");
        var time = page.Tb().DateTimePicker("Starts").TimeInput;
        await Expect(time).ToHaveAttributeAsync("data-ready", "");

        await page.GetByRole(AriaRole.Button, new() { Name = "Choose a time" }).ClickAsync();
        await Expect(time).ToBeFocusedAsync();
        await page.Locator($"[id='{await time.GetAttributeAsync("aria-controls")}'] [data-time='09:30']").ClickAsync();

        await Expect(page.GetByTestId("start")).ToHaveTextAsync("2026-06-03 09:30");
        await Expect(time).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldSetMidnight_WhenTheCultureWritesTwentyFourHourTimes(string browser)
    {
        var page = await OpenAsync(browser, "/date-time-picker-german");

        await page.Tb().DateTimePicker("Ends").ChooseAsync(new DateTime(2026, 6, 4, 0, 0, 0));

        await Expect(page.GetByTestId("end")).ToHaveTextAsync("2026-06-04 00:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldTypeTheDateAndFillTheTime_WhenUsedFromTheTestingHelpers(string browser)
    {
        var page = await OpenAsync(browser, "/date-time-picker");

        await page.Tb().DateTimePicker("Starts").ChooseAsync(new DateTime(2026, 9, 14, 16, 45, 0));

        await Expect(page.GetByTestId("start")).ToHaveTextAsync("2026-09-14 16:45");
        Assert.Equal(new DateTime(2026, 9, 14, 16, 45, 0), await page.Tb().DateTimePicker("Starts").ValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChoosePresetAsync_ShouldChooseItsDateAndTime_WhenUsedFromTheTestingHelpers(string browser)
    {
        var page = await OpenAsync(browser, "/date-time-picker");

        await page.Tb().DateTimePicker("Starts").ChoosePresetAsync("First of July at 9");

        await Expect(page.GetByTestId("start")).ToHaveTextAsync("2026-07-01 09:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ValueAsync_ShouldWaitForTheInteractiveField_WhenThePageIsStillPrerendered(string browser)
    {
        var page = await OpenStaticAsync(browser, "/date-time-picker");

        Assert.Equal(new DateTime(2026, 6, 3, 14, 30, 0), await page.Tb().DateTimePicker("Starts").ValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ValueAsync_ShouldReturnNull_WhenTheFieldIsCleared(string browser)
    {
        var page = await OpenAsync(browser, "/date-time-picker");

        await page.Tb().DateTimePicker("Starts").ChooseAsync(null);

        Assert.Null(await page.Tb().DateTimePicker("Starts").ValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldPostTheValue_WhenThePickerIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-date-time-picker");

        await page.Tb().DateTimePicker("Starts").ChooseAsync(new DateTime(2026, 9, 14, 16, 45, 0));
        Assert.Equal(new DateTime(2026, 9, 14, 16, 45, 0), await page.Tb().DateTimePicker("Starts").ValueAsync());
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("2026-09-14 16:45");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Post_ShouldBeRefusedWithAMessage_WhenAStaticFormPostsADayThatCantBeChosen(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-date-time-picker");

        await page.Tb().DateTimePicker("Starts").ChooseAsync(new DateTime(2026, 9, 12, 16, 45, 0));
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.Locator("[data-part=error]")).ToHaveTextAsync("9/12/2026 can't be chosen.");
        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldFillTheInput_WhenAStaticPickerIsFoundByALocator(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-date-time-picker");
        var starts = page.Tb().DateTimePicker(page.Locator("#starts"));

        await starts.ChooseAsync(new DateTime(2026, 9, 14, 16, 45, 0));

        Assert.Equal(new DateTime(2026, 9, 14, 16, 45, 0), await starts.ValueAsync());
    }
}
