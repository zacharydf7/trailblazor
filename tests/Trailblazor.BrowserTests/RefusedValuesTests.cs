using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The browser changes an input as it's used, so once the app refuses a value, Blazor has to put the input back too.
// Each change is made twice, since an input put back once can be wrong the second time.
public class RefusedValuesTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    public static TheoryData<string, string> Sections => new(
        from row in new AllBrowsers() from section in new[] { "Handler", "Bind" } select (row.Data, section));

    private static ILocator Box(ILocator fields, string label) =>
        fields.Locator(".tb-field").Filter(new() { Has = fields.Page.GetByText(label, new() { Exact = true }) })
            .Locator("input[data-part=input]");

    [Theory, MemberData(nameof(Sections))]
    public async Task Click_ShouldLeaveTheChoiceAsItWas_WhenTheAppRefusesIt(string browser, string section)
    {
        var page = await OpenAsync(browser, "/refused-values");
        var fields = page.GetByRole(AriaRole.Region, new() { Name = section, Exact = true });
        var changes = 0;
        foreach (var (clicked, marked) in new[]
        {
            (fields.GetByRole(AriaRole.Checkbox, new() { Name = "Checkbox" }), null),
            (fields.GetByRole(AriaRole.Checkbox, new() { Name = "Oak" }),
                fields.GetByRole(AriaRole.Checkbox, new() { Name = "Pine" })),
            (fields.GetByRole(AriaRole.Radio, new() { Name = "Oak" }),
                fields.GetByRole(AriaRole.Radio, new() { Name = "Pine" })),
            (fields.GetByRole(AriaRole.Radio, new() { Name = "4 stars" }),
                (ILocator?)fields.GetByRole(AriaRole.Radio, new() { Name = "2 stars" })),
        })
        {
            for (var time = 0; time < 2; time++)
            {
                await clicked.ClickAsync(new() { Force = true });

                await Expect(page.GetByTestId("changes")).ToHaveTextAsync($"{++changes}");
                await Expect(clicked).Not.ToBeCheckedAsync();
                if (marked is not null)
                {
                    await Expect(marked).ToBeCheckedAsync();
                }
            }
        }

        await fields.GetByRole(AriaRole.Switch).ClickAsync(new() { Force = true });

        await Expect(page.GetByTestId("changes")).ToHaveTextAsync($"{++changes}");
        await Expect(fields.GetByRole(AriaRole.Switch)).ToBeCheckedAsync();
    }

    [Theory, MemberData(nameof(Sections))]
    public async Task Click_ShouldLeaveTheChoiceAsItWas_WhenTheServerHoldsBackRenders(string browser, string section)
    {
        var page = await OpenAsync(browser, "/refused-values");
        var box = page.GetByRole(AriaRole.Region, new() { Name = section, Exact = true })
            .GetByRole(AriaRole.Checkbox, new() { Name = "Checkbox" });
        await page.GetByText("Keep rendering").ClickAsync();
        await Expect(page.GetByTestId("renders")).Not.ToHaveTextAsync("0");

        for (var changes = 1; changes <= 5; changes++)
        {
            await box.ClickAsync(new() { Force = true });

            await Expect(page.GetByTestId("changes")).ToHaveTextAsync($"{changes}");
            await Expect(box).Not.ToBeCheckedAsync();
        }
    }

    [Theory, MemberData(nameof(Sections))]
    public async Task Fill_ShouldPutTheTextBack_WhenTheAppRefusesIt(string browser, string section)
    {
        var page = await OpenAsync(browser, "/refused-values");
        var fields = page.GetByRole(AriaRole.Region, new() { Name = section, Exact = true });
        var changes = 0;
        var start = fields.Tb().DateTimePicker("Start");
        foreach (var (box, typed, shown) in new[]
        {
            (Box(fields, "Text"), "Oak", "Pine"),
            (Box(fields, "Date"), "2/3/2026", "1/1/2026"),
            (Box(fields, "Time"), "10:30 AM", "9:00 AM"),
            (start.DateInput, "2/3/2026", "1/1/2026"), (start.TimeInput, "10:30 AM", "9:00 AM"),
            (Box(fields, "Color"), "#0000ff", "#ff0000"),
        })
        {
            for (var time = 0; time < 2; time++)
            {
                await box.FillAsync(typed);
                await box.BlurAsync();

                await Expect(page.GetByTestId("changes")).ToHaveTextAsync($"{++changes}");
                await Expect(box).ToHaveValueAsync(shown);
            }
        }
    }

    [Theory, MemberData(nameof(Sections))]
    public async Task Swatch_ShouldLeaveTheColorAsItWas_WhenTheAppRefusesIt(string browser, string section)
    {
        var page = await OpenAsync(browser, "/refused-values");
        var fields = page.GetByRole(AriaRole.Region, new() { Name = section, Exact = true });
        await fields.GetByRole(AriaRole.Button, new() { Name = "Choose a color" }).ClickAsync();
        var blue = fields.GetByRole(AriaRole.Radio, new() { Name = "#0000ff" });
        for (var time = 1; time <= 2; time++)
        {
            await blue.ClickAsync();

            await Expect(page.GetByTestId("changes")).ToHaveTextAsync($"{time}");
            await Expect(blue).Not.ToBeCheckedAsync();
            await Expect(fields.GetByRole(AriaRole.Radio, new() { Name = "#ff0000" })).ToBeCheckedAsync();
        }
    }

    [Theory, MemberData(nameof(Sections))]
    public async Task Draw_ShouldTakeTheStrokeAway_WhenTheAppRefusesIt(string browser, string section)
    {
        var page = await OpenAsync(browser, "/refused-values");
        var fields = page.GetByRole(AriaRole.Region, new() { Name = section, Exact = true });
        var surface = fields.Locator("[data-part=surface]");
        await Expect(surface).ToHaveAttributeAsync("data-ready", "");
        for (var time = 1; time <= 2; time++)
        {
            await surface.HoverAsync(new() { Position = new() { X = 60, Y = 40 } });
            await page.Mouse.DownAsync();
            await surface.HoverAsync(new() { Position = new() { X = 160, Y = 80 } });
            await page.Mouse.UpAsync();

            await Expect(page.GetByTestId("changes")).ToHaveTextAsync($"{time}");
            await Expect(surface.Locator("path")).ToHaveCountAsync(1);
        }
    }

    [Theory, MemberData(nameof(Sections))]
    public async Task Type_ShouldLeaveTheTagsAndTheDocumentAsTheyWere_WhenTheAppRefusesTheNewOnes(string browser,
        string section)
    {
        var page = await OpenAsync(browser, "/refused-values");
        var fields = page.GetByRole(AriaRole.Region, new() { Name = section, Exact = true });

        await fields.Tb().TagInput("Tags").AddAsync("Oak");

        await Expect(page.GetByTestId("changes")).ToHaveTextAsync("1");
        await Expect(fields.Locator("[data-part=tag]")).ToHaveTextAsync(["Pine"]);

        var notes = fields.GetByRole(AriaRole.Textbox, new() { Name = "Notes" });
        await Expect(notes).ToHaveAttributeAsync("data-ready", "");
        await notes.FocusAsync();
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.TypeAsync("y");
        await notes.BlurAsync();

        await Expect(page.GetByTestId("changes")).Not.ToHaveTextAsync("1");
        await Expect(notes).ToHaveTextAsync("Pine");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldLeaveTheEmptiedFieldWithNoMessage_WhenSubmittingEmptiesIt(string browser)
    {
        var page = await OpenAsync(browser, "/refused-values");
        var fields = page.GetByRole(AriaRole.Region, new() { Name = "Add" });
        var box = fields.GetByRole(AriaRole.Textbox, new() { Name = "Tree" });
        foreach (var (tree, added) in new[] { ("Oak", "Oak"), ("Elm", "Oak, Elm") })
        {
            await box.FillAsync(tree);
            await box.PressAsync("Enter");

            await Expect(page.GetByTestId("added")).ToHaveTextAsync(added);
            await Expect(box).ToHaveValueAsync("");
            await Expect(fields.Locator("[data-part=error]")).ToHaveCountAsync(0);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldLeaveTheEmptiedFieldWithNoMessage_WhenTheServerHoldsBackRenders(string browser)
    {
        var page = await OpenAsync(browser, "/refused-values");
        var fields = page.GetByRole(AriaRole.Region, new() { Name = "Add" });
        var box = fields.GetByRole(AriaRole.Textbox, new() { Name = "Tree" });
        var another = fields.GetByRole(AriaRole.Checkbox, new() { Name = "Another" });
        var renders = page.GetByTestId("renders");
        foreach (var (tree, added) in new[] { ("Oak", "Oak"), ("Elm", "Oak, Elm") })
        {
            var before = await renders.TextContentAsync();
            await page.GetByText("Keep rendering").ClickAsync();
            await Expect(renders).Not.ToHaveTextAsync(before!);

            await box.FillAsync(tree);
            await another.CheckAsync(new() { Force = true });
            await box.PressAsync("Enter");

            await Expect(page.GetByTestId("added")).ToHaveTextAsync(added);
            await Expect(box).ToHaveValueAsync("");
            await Expect(another).Not.ToBeCheckedAsync();
            await Expect(fields.Locator("[data-part=error]")).ToHaveCountAsync(0);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Fill_ShouldShowTheFieldsFormat_WhenTheSameDateOrTimeIsTypedAnotherWay(string browser)
    {
        var page = await OpenAsync(browser, "/refused-values");
        var fields = page.GetByRole(AriaRole.Region, new() { Name = "Kept" });
        var start = fields.Tb().DateTimePicker("Start");
        foreach (var (box, typed, shown) in new[]
        {
            (Box(fields, "Date"), "1/1/26", "1/1/2026"),
            (Box(fields, "Time"), "9 am", "9:00 AM"),
            (start.DateInput, "1/1/26", "1/1/2026"), (start.TimeInput, "9 am", "9:00 AM"),
        })
        {
            await box.FillAsync(typed);
            await box.BlurAsync();

            await Expect(box).ToHaveValueAsync(shown);
        }
    }
}
