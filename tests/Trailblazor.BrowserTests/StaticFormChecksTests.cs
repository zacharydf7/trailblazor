#if NET11_0_OR_GREATER
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// Blazor's own script checks a static form in the browser from .NET 11 on. Nothing here runs on .NET 10.
public class StaticFormChecksTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // What a screen reader and a style can tell about a field: its input's state, the texts that describe it, and its
    // error's markup.
    private const string FieldState = """
        input => {
            const root = input.closest('.tb-field');
            const describing = (input.getAttribute('aria-describedby') ?? '').split(' ').filter(id => id)
                .map(id => document.getElementById(id).textContent.trim());
            const errors = [...root.querySelectorAll('[data-part=error]')].map(error => [error.className,
                error.checkVisibility(), error.getAttribute('role') || '', error.getAttribute('aria-live') ?? 'off',
                ...[...error.children].map(message =>
                    [message.dataset.part, message.innerHTML.includes('<svg'), message.textContent.trim()])]);
            return JSON.stringify(
                [root.className, input.getAttribute('aria-invalid'), describing, input.className, errors]);
        }
        """;

    // A page with an interactive part is updated in another way after an enhanced post than one with none.
    public static TheoryData<string, bool> Posts => new(
        from browser in AllBrowsers.Names from enhanced in new[] { true, false } select (browser, enhanced));

    [Theory, MemberData(nameof(Posts))]
    public async Task Submit_ShouldShowWhatTheServerWouldWithoutPosting_WhenFieldsAreWrong(string browser,
        bool enhanced)
    {
        var (page, posts) = await OpenFormAsync(browser, enhanced);
        await page.Tb().TextField("Email").EnterAsync("nobody");

        await Save(page).ClickAsync();

        await Expect(Input(page, "Name")).ToBeFocusedAsync();
        string[] messages =
            ["Name is required.", "Enter an email address.", "Say who to call.", "Difficulty is required."];
        await Expect(Items(page)).ToHaveTextAsync(messages);
        Assert.Empty(posts);
        await Expect(Save(page)).Not.ToHaveAttributeAsync("aria-busy", "true");
        var checkedHere = await StatesAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Save unchecked" }).ClickAsync();
        await Expect(Items(page)).ToHaveTextAsync([.. messages, "Season is required."]);

        Assert.Single(posts);
        Assert.Equal(await StatesAsync(page), checkedHere);
    }

    [Theory, MemberData(nameof(Posts))]
    public async Task Edit_ShouldClearTheMessageAndLetTheFormPost_WhenItPutsTheFieldRight(string browser, bool enhanced)
    {
        var (page, posts) = await OpenFormAsync(browser, enhanced);
        await Save(page).ClickAsync();
        await Expect(Items(page)).ToHaveCountAsync(3);

        await Input(page, "Name").PressSequentiallyAsync("Fern");
        await Expect(Items(page)).ToHaveTextAsync(["Say who to call.", "Difficulty is required."]);
        await Expect(Input(page, "Name")).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(Input(page, "Name")).ToHaveAccessibleDescriptionAsync("As on the sign.");
        await page.Locator(".tb-validation-summary").GetByRole(AriaRole.Link, new() { Name = "Say who to call." })
            .ClickAsync();
        await Expect(Input(page, "Contact")).ToBeFocusedAsync();
        await Input(page, "Contact").FillAsync("Ada");
        await page.GetByLabel("Difficulty").SelectOptionAsync("Hard");
        await Expect(page.Locator(".tb-validation-summary")).ToBeHiddenAsync();
        await page.GetByLabel("Summer").CheckAsync();
        await Save(page).ClickAsync();

        // The budget posts as "1,200", which Blazor's script can't read as a number, so the server checks its range.
        await Expect(page.GetByTestId("saved")).ToHaveTextAsync("Fern, 1200, Hard, Summer");
        Assert.Single(posts);
    }

    public static TheoryData<string, bool> Pages => new(
        from browser in AllBrowsers.Names from interactive in new[] { true, false } select (browser, interactive));

    // Blazor updates a page with an interactive part, such as this layout's TbRoot, in another way than one with none,
    // so the other run takes the marks of the interactive parts out of the page.
    [Theory, MemberData(nameof(Pages))]
    public async Task Message_ShouldShowOnce_WhenTheServerAndTheBrowserTakeTurnsFindingMistakes(string browser,
        bool interactive)
    {
        var (page, posts) = await OpenFormAsync(browser, enhanced: true, interactive);
        await FillAsync(page, "Ridge loop");
        await Save(page).ClickAsync();
        await Expect(Items(page)).ToHaveTextAsync(["Ridge loop is taken."]);
        await Expect(Input(page, "Name")).ToBeFocusedAsync();

        await Input(page, "Name").FillAsync("");
        await Save(page).ClickAsync();
        await Expect(Items(page)).ToHaveTextAsync(["Name is required."]);
        await Expect(Error(page, "Name")).ToHaveTextAsync("Name is required.");
        await Input(page, "Name").FillAsync("Lake loop");
        await Expect(Error(page, "Name")).ToBeHiddenAsync();
        await Save(page).ClickAsync();

        await Expect(Error(page, "Name")).ToHaveTextAsync("Lake loop is taken.");
        await Expect(Error(page, "Name").Locator("[data-part=message]")).ToHaveCountAsync(1);
        await Expect(Items(page)).ToHaveTextAsync(["Lake loop is taken."]);
        await Expect(Input(page, "Name")).ToBeFocusedAsync();

        await Input(page, "Name").FillAsync("Fern");
        await Save(page).ClickAsync();
        await Expect(page.GetByTestId("saved")).ToHaveTextAsync("Fern, 1200, Hard, Summer");
        await Expect(page.Locator(".tb-validation-summary")).ToBeHiddenAsync();
        await Expect(page.Locator(".tb-field__error").Filter(new() { Visible = true })).ToHaveCountAsync(0);
        Assert.Equal(3, posts.Count);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Submit_ShouldKeepTheServersOtherMessages_WhenTheBrowserFindsMoreMistakes(string browser)
    {
        var (page, _) = await OpenFormAsync(browser);
        await FillAsync(page, "Fern", season: false);
        await Save(page).ClickAsync();
        await Expect(Items(page)).ToHaveTextAsync(["Season is required."]);
        await Expect(page.GetByLabel("Summer")).ToBeFocusedAsync();

        await Expect(Input(page, "Email")).ToHaveAccessibleDescriptionAsync("Looks right.");

        await Input(page, "Email").FillAsync("nobody");
        await Input(page, "Notes").FillAsync("Bring plenty of water");
        await Save(page).ClickAsync();

        // The season's group stands between the two in the form.
        await Expect(Items(page)).ToHaveTextAsync(
            ["Enter an email address.", "Season is required.", "Keep it to 12."]);
        await Expect(page.GetByText("Looks right.")).ToBeHiddenAsync();
        await Expect(Input(page, "Email")).ToHaveAccessibleDescriptionAsync("Enter an email address.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Reset_ShouldClearTheMessages_WhenTheServerAndTheBrowserFoundThem(string browser)
    {
        var (page, _) = await OpenFormAsync(browser);
        await FillAsync(page, "Fern");
        await page.GetByLabel("Budget").FillAsync("9000");
        await Save(page).ClickAsync();
        await Expect(Items(page)).ToHaveTextAsync(["The field Budget must be between 0 and 5000."]);
        await Expect(page.GetByLabel("Budget")).ToBeFocusedAsync();

        await Input(page, "Name").FillAsync("");
        await Save(page).ClickAsync();
        await Expect(Items(page)).ToHaveCountAsync(2);

        await page.GetByRole(AriaRole.Button, new() { Name = "Start over" }).ClickAsync();

        await Expect(page.Locator(".tb-validation-summary")).ToBeHiddenAsync();
        await Expect(Error(page, "Name")).ToBeHiddenAsync();
        // The app marks the permit itself.
        await Expect(page.Locator(".tb-field--invalid")).ToHaveTextAsync(["Permit"]);
        await Expect(page.Locator("[aria-invalid=true]")).ToHaveCountAsync(1);
    }

    private async Task<(IPage Page, List<string> Posts)> OpenFormAsync(string browser, bool enhanced = false,
        bool interactive = true)
    {
        var page = await OpenStaticAsync(browser, $"/static-form-checks?Enhanced={enhanced}");
        var posts = new List<string>();
        await page.RouteAsync("**/static-form-checks*", async route =>
        {
            if (route.Request.Method == "POST")
            {
                posts.Add(route.Request.Url);
            }

            if (interactive)
            {
                await route.ContinueAsync();
                return;
            }

            var answer = await route.FetchAsync();
            var html = System.Text.RegularExpressions.Regex.Replace(await answer.TextAsync(), "<!--Blazor:.*?-->", "",
                System.Text.RegularExpressions.RegexOptions.Singleline);
            await route.FulfillAsync(new() { Response = answer, Body = html });
        });
        await page.ReloadAsync();
        await page.EvaluateAsync("() => import(new URL('_content/Trailblazor/static-form.js', document.baseURI))");
        return (page, posts);
    }

    private static async Task FillAsync(IPage page, string name, bool season = true)
    {
        await Input(page, "Name").FillAsync(name);
        await Input(page, "Contact").FillAsync("Ada");
        await page.GetByLabel("Difficulty").SelectOptionAsync("Hard");
        if (season)
        {
            await page.GetByLabel("Summer").CheckAsync();
        }
    }

    private static async Task<List<string>> StatesAsync(IPage page)
    {
        var states = new List<string>();
        foreach (var name in new[] { "Name", "Email", "Contact", "Permit", "Budget", "Difficulty" })
        {
            states.Add(await Field(page, name).EvaluateAsync<string>(FieldState));
        }

        return states;
    }

    private static ILocator Input(IPage page, string name) =>
        page.GetByRole(AriaRole.Textbox, new() { Name = name, Exact = true });

    private static ILocator Field(IPage page, string name) =>
        page.Locator(".tb-field").Filter(new() { HasText = name }).Locator("[data-part=input]");

    private static ILocator Error(IPage page, string name) =>
        page.Locator(".tb-field").Filter(new() { Has = Input(page, name) }).Locator("[data-part=error]");

    private static ILocator Save(IPage page) =>
        page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true });

    private static ILocator Items(IPage page) => page.Locator(".tb-validation-summary [data-part=item]");
}
#endif
