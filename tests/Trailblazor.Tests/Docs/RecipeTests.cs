using System.Globalization;
using System.Text.Json.Nodes;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Trailblazor.Docs.Examples;
using Trailblazor.Docs.Recipes;
using Trailblazor.Docs.Shared;
using Trailblazor.Docs.Layout;

namespace Trailblazor.Tests.Docs;

public class RecipeTests : DocsTest
{
    [Fact]
    public void NavMenu_ShouldListRecipesApartFromGuides_WhenRendered()
    {
        var cut = Render<NavMenu>();

        var headings = Texts(cut.FindAll(".docs-nav__heading"));
        var guides = cut.FindAll(".docs-nav__list")[0].QuerySelectorAll("a");
        var recipes = cut.FindAll(".docs-nav__list")[1].QuerySelectorAll("a");

        Assert.Equal(["Guides", "Recipes"], headings.Take(2));
        Assert.DoesNotContain(guides, link => link.GetAttribute("href")!.StartsWith("recipes/"));
        Assert.Equal(GuideCatalog.All.Where(guide => guide.IsRecipe).Select(guide => guide.Path),
            recipes.Select(link => link.GetAttribute("href")));
    }

    public static TheoryData<string> Recipes =>
        new(GuideCatalog.All.Where(guide => guide.IsRecipe).Select(guide => guide.Path));

    [Theory, MemberData(nameof(Recipes))]
    public void Recipe_ShouldKeepItsDemosCodeBehindShowCode_WhenRendered(string path)
    {
        var cut = PageAt(path);

        var framed = cut.FindAll(".docs-example__code pre").Select(block => block.GetAttribute("aria-label")).ToList();
        var loose = cut.FindAll(".docs-code pre").Where(block => block.Closest(".docs-example__code") is null)
            .Select(block => block.GetAttribute("aria-label"));

        Assert.All(cut.FindAll(".docs-example"), demo => Assert.Contains("docs-example--frame", demo.ClassList));
        Assert.All(cut.FindAll(".docs-example__code"), code => Assert.True(code.HasAttribute("hidden")));
        Assert.Empty(loose.Intersect(framed));
        // The page shows the demo the catalog lists for it, which the source checks rely on.
        Assert.Equal(GuideCatalog.All.Single(guide => guide.Path == path).Demo is { } demo ? [demo] : [],
            cut.FindComponents<ExampleFrame>().Select(frame => frame.Instance.Section));
        // A recipe's demo has no preview page of its own.
        Assert.Empty(cut.FindAll(".docs-example__alone"));
    }

    [Fact]
    public void GridDatabaseRecipe_ShouldShowCodeThatQueriesAndRefreshes_WhenRendered()
    {
        var cut = PageAt("recipes/grid-from-database");

        var code = string.Join(' ', cut.FindAll("pre").Select(block => block.TextContent));

        Assert.Contains("ToListAsync", code);
        Assert.Contains("RefreshAsync", code);
        Assert.Contains("class HikeContext", code);
        Assert.Contains("AddDbContextFactory", code);
    }

    // The ties' ids run against the order they're added in, so only the id in the sort puts them in order.
    private static readonly Hike[] Hikes =
    [
        new() { Id = 3, Date = new(2026, 6, 1), Trail = "Pine Hollow loop", Hours = 3 },
        new() { Id = 2, Date = new(2026, 6, 2), Trail = "Cedar Flats", Hours = 1 },
        new() { Id = 1, Date = new(2026, 6, 3), Trail = "Eagle Ridge", Hours = 3 },
    ];

    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(5);

    private IRenderedComponent<HikeLog> RenderHikeLog(Hike[] hikes, IInterceptor? interceptor = null)
    {
        var database = Guid.NewGuid().ToString();
        Services.AddDbContextFactory<HikeContext>(options =>
        {
            options.UseInMemoryDatabase(database);
            if (interceptor is not null)
            {
                options.AddInterceptors(interceptor);
            }
        });
        using var context = Services.GetRequiredService<IDbContextFactory<HikeContext>>().CreateDbContext();
        context.Hikes.AddRange(hikes);
        context.SaveChanges();
        var cut = Render<HikeLog>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-part=row]")), QueryTimeout);
        return cut;
    }

    private static IReadOnlyList<string> TrailsIn(IRenderedComponent<HikeLog> cut) =>
        [.. cut.FindAll("tr[data-part=row] td[data-column=Trail]").Select(cell => cell.TextContent.Trim())];

    [Fact]
    public void HikeLog_ShouldBreakTiesByTheId_WhenAColumnIsSortedDescending()
    {
        var cut = RenderHikeLog(Hikes);

        cut.Find("th[data-title=Hours] [data-part=sort]").Click();
        cut.WaitForAssertion(() => Assert.Equal("Cedar Flats", TrailsIn(cut)[0]), QueryTimeout);
        cut.Find("th[data-title=Hours] [data-part=sort]").Click();

        cut.WaitForAssertion(() => Assert.Equal(["Eagle Ridge", "Pine Hollow loop", "Cedar Flats"], TrailsIn(cut)),
            QueryTimeout);
    }

    [Fact]
    public async Task HikeLog_ShouldShowOnlyMatchingRows_WhenATrailIsTyped()
    {
        var cut = RenderHikeLog(Hikes);

        await cut.Tb().Grid("Hike log").FilterAsync("Trail", "Ridge");

        cut.WaitForAssertion(() => Assert.Equal(["Eagle Ridge"], TrailsIn(cut)), QueryTimeout);
    }

    [Fact]
    public void HikeLog_ShouldShowTheNextPageAndTheFullCount_WhenThereAreMoreRowsThanFit()
    {
        var hikes = Enumerable.Range(1, 25).Select(id =>
            new Hike { Id = id, Date = new(2026, 6, 1), Trail = $"Trail {id}", Hours = 1 }).ToArray();
        var cut = RenderHikeLog(hikes);
        Assert.Equal(20, TrailsIn(cut).Count);
        Assert.Contains("of 25", cut.Find("[data-part=summary]").TextContent);

        cut.Find("button[aria-label='Page 2']").Click();

        cut.WaitForAssertion(() => Assert.Equal(["Trail 21", "Trail 22", "Trail 23", "Trail 24", "Trail 25"],
            TrailsIn(cut)), QueryTimeout);
    }

    [Fact]
    public void HikeLog_ShouldShowTheNewRow_WhenAHikeIsSaved()
    {
        var cut = RenderHikeLog(Hikes);

        Button(cut, "Log today's hike").Click();

        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll("[data-part=row]").Count), QueryTimeout);
    }

    [Fact]
    public void HikeLog_ShouldLogAndSayItFailedWithoutAddingARow_WhenASaveFails()
    {
        var log = new FakeLogger<HikeLog>();
        Services.AddSingleton<ILogger<HikeLog>>(log);
        var cut = RenderHikeLog(Hikes, new FailingSave());

        Button(cut, "Log today's hike").Click();

        cut.WaitForAssertion(() => Assert.Contains("Couldn't save the hike.", cut.Markup), QueryTimeout);
        Assert.Equal(3, cut.FindAll("[data-part=row]").Count);
        Assert.Equal("Couldn't save the hike.", log.LatestRecord.Message);
        Assert.IsType<InvalidOperationException>(log.LatestRecord.Exception);

        Button(cut, "Log today's hike").Click();

        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll("[data-part=row]").Count), QueryTimeout);
        Assert.DoesNotContain("Couldn't save the hike.", cut.Markup);
    }

    [Fact]
    public void HikeLog_ShouldLogAndShowTheFailedRow_WhenALoadFails()
    {
        var log = new FakeLogger<HikeLog>();
        Services.AddSingleton<ILogger<HikeLog>>(log);
        Services.AddSingleton<IDbContextFactory<HikeContext>>(new FailingFactory());

        var cut = Render<HikeLog>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-part=failed]")), QueryTimeout);
        Assert.Equal("Couldn't load the hike log.", log.LatestRecord.Message);
        Assert.IsType<InvalidOperationException>(log.LatestRecord.Exception);
    }

    // Fails the first save, so the test can try again.
    private sealed class FailingSave : SaveChangesInterceptor
    {
        private bool _failed;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (_failed)
            {
                return ValueTask.FromResult(result);
            }

            _failed = true;
            throw new InvalidOperationException("The database is offline.");
        }
    }

    private sealed class FailingFactory : IDbContextFactory<HikeContext>
    {
        public HikeContext CreateDbContext() => throw new InvalidOperationException("The database is offline.");
    }

    [Fact]
    public async Task FilterGrid_ShouldShowOnlyMatchingRows_WhenAFilterChanges()
    {
        var cut = Render<RecipeFilterGridExample>();
        cut.WaitForAssertion(() => Assert.Contains("Pine Hollow loop", cut.Markup), TimeSpan.FromSeconds(5));

        await cut.Find("input[type=search]").InputAsync(new() { Value = "ridge" });

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Eagle Ridge traverse", cut.Markup);
            Assert.DoesNotContain("Pine Hollow loop", cut.Markup);
        }, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task FilterGrid_ShouldGoBackToTheFirstPage_WhenAFilterChangesOnALaterPage()
    {
        var cut = Render<RecipeFilterGridExample>();
        cut.WaitForAssertion(() => Assert.Contains("Pine Hollow loop", cut.Markup), TimeSpan.FromSeconds(5));
        await cut.Find("button[aria-label='Page 2']").ClickAsync(new());
        cut.WaitForAssertion(() => Assert.DoesNotContain("Pine Hollow loop", cut.Markup), TimeSpan.FromSeconds(5));

        // Five trails match, so a grid left on page 2 would show only the last of them.
        await cut.Find("input[type=search]").InputAsync(new() { Value = "a" });

        cut.WaitForAssertion(() => Assert.Contains("Eagle Ridge traverse", cut.Markup), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task EditDialog_ShouldCloseWithWhatWasEntered_WhenSaved()
    {
        var dialog = await this.ShowDialogAsync<RecipeEditDialog, (string Name, int Kilometers)>("Edit",
            parameters => parameters.Set(content => content.Name, "Cedar Flats").Set(content => content.Kilometers, 4));
        await dialog.Content.Find("input[type=text]").ChangeAsync(new() { Value = "Cedar Meadows" });

        await dialog.Content.Find("form").SubmitAsync();

        var result = await dialog.Reference.Result;
        Assert.True(result.Confirmed);
        Assert.Equal(("Cedar Meadows", 4), result.Value);
    }

    [Fact]
    public async Task EditDialog_ShouldCloseWithoutAValue_WhenCanceled()
    {
        var dialog = await this.ShowDialogAsync<RecipeEditDialog, (string Name, int Kilometers)>("Edit",
            parameters => parameters.Set(content => content.Name, "Cedar Flats").Set(content => content.Kilometers, 4));

        await Button(dialog.Content, "Cancel").ClickAsync(new());

        Assert.False((await dialog.Reference.Result).Confirmed);
    }

    [Fact]
    public async Task EditDialog_ShouldStayOpenAndSayWhatIsMissing_WhenTheNameIsCleared()
    {
        var dialog = await this.ShowDialogAsync<RecipeEditDialog, (string Name, int Kilometers)>("Edit",
            parameters => parameters.Set(content => content.Name, "Cedar Flats").Set(content => content.Kilometers, 4));
        await dialog.Content.Find("input[type=text]").ChangeAsync(new() { Value = "" });

        await dialog.Content.Find("form").SubmitAsync();

        Assert.Equal("Enter the trail's name.", dialog.Content.Find("[data-part=error]").TextContent.Trim());
        Assert.False(dialog.Reference.Result.IsCompleted);
    }

    [Fact]
    public async Task EditExample_ShouldUpdateTheRow_WhenTheDialogSaves()
    {
        var cut = Render<RecipeEditExample>();
        var click = Button(cut, "Edit Cedar Flats").ClickAsync(new());

        await Services.GetRequiredService<FakeDialogService>().Last<RecipeEditDialog, (string Name, int Kilometers)>()
            .CloseAsync(("Cedar Meadows", 5));
        await click;

        Assert.Equal(["Edit Pine Hollow loop", "Edit Cedar Meadows"],
            cut.FindAll("tbody button").Select(button => button.GetAttribute("aria-label")));
        Assert.Contains("5", cut.FindAll("tbody tr")[1].TextContent);
    }

    [Fact]
    public async Task EditExample_ShouldLeaveTheRowAlone_WhenTheDialogIsCanceled()
    {
        var cut = Render<RecipeEditExample>();
        var click = Button(cut, "Edit Cedar Flats").ClickAsync(new());

        await Services.GetRequiredService<FakeDialogService>().Last<RecipeEditDialog, (string Name, int Kilometers)>()
            .CancelAsync();
        await click;

        Assert.Contains("Cedar Flats", cut.FindAll("tbody tr")[1].TextContent);
    }

    [Fact]
    public void EditExample_ShouldNameEachRowsButton_WhenRendered()
    {
        var cut = Render<RecipeEditExample>();

        Assert.Equal(["Edit Pine Hollow loop", "Edit Cedar Flats"],
            cut.FindAll("tbody button").Select(button => button.GetAttribute("aria-label")));
    }

    [Fact]
    public async Task DeleteExample_ShouldRemoveTheTrailAndFocusTheList_WhenConfirmed()
    {
        Services.GetRequiredService<FakeDialogService>().Answer = _ => true;
        var cut = Render<RecipeDeleteExample>();

        await Button(cut, "Delete Cedar Flats").ClickAsync(new());

        Assert.DoesNotContain("Cedar Flats", cut.Find("[role=group]").TextContent);
        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public async Task DeleteExample_ShouldRestoreEachTrailInItsPlace_WhenUndoneOutOfOrder()
    {
        Services.GetRequiredService<FakeDialogService>().Answer = _ => true;
        var root = Render<TbRoot>();
        var cut = Render<RecipeDeleteExample>();
        await Button(cut, "Delete Fern Gully").ClickAsync(new());
        await Button(cut, "Delete Cedar Flats").ClickAsync(new());
        await Button(cut, "Delete Pine Hollow loop").ClickAsync(new());
        Assert.Empty(cut.FindAll("[role=group] button"));

        foreach (var trail in new[] { "Fern Gully", "Pine Hollow loop", "Cedar Flats" })
        {
            var toast = root.FindAll("[data-part=toast]").Single(toast => toast.TextContent.Contains(trail));
            await toast.QuerySelectorAll("button").Single(button => button.TextContent.Trim() == "Undo").ClickAsync(new());
        }

        cut.WaitForAssertion(() => Assert.Equal(
            ["Delete Pine Hollow loop", "Delete Cedar Flats", "Delete Fern Gully"],
            cut.FindAll("[role=group] button").Select(button => button.GetAttribute("aria-label"))));
    }

    [Fact]
    public async Task DeleteExample_ShouldKeepTheTrail_WhenNotConfirmed()
    {
        Services.GetRequiredService<FakeDialogService>().Answer = _ => false;
        var cut = Render<RecipeDeleteExample>();

        await Button(cut, "Delete Cedar Flats").ClickAsync(new());

        Assert.Contains("Cedar Flats", cut.Find("[role=group]").TextContent);
    }

    [Fact]
    public async Task SettingsExample_ShouldMarkTheTabThatNeedsFixing_WhenASaveFails()
    {
        var cut = Render<RecipeSettingsExample>();

        await cut.Find("form").SubmitAsync();

        Assert.Equal("Has errors", cut.Tb().Tabs("Settings sections").ErrorOf("Profile"));
        Assert.Equal("Enter a display name.", cut.Tb().TextField("Display name").Error);
    }

    [Fact]
    public async Task MasterDetailExample_ShouldShowTheTrailsDetails_WhenATrailIsSelected()
    {
        var cut = Render<RecipeMasterDetailExample>();

        await cut.Tb().Tree("Trails by region").Item("North ridge", "Eagle Ridge traverse").ClickAsync(new());

        Assert.Contains("18 kilometers.", cut.Find("[aria-label='Trail details']").TextContent);
    }

    [Fact]
    public void Search_ShouldFindTheRecipes_WhenGivenTheirCategory()
    {
        var results = DocsSearch.Find("recipes");

        Assert.Equal(GuideCatalog.All.Where(guide => guide.IsRecipe).Select(guide => guide.Title),
            results.Where(result => result.Match == SearchMatch.Title).Select(result => result.Page));
    }

    [Fact]
    public void MasterDetailExample_ShouldAskForAChoice_WhenNothingIsSelected()
    {
        var cut = Render<RecipeMasterDetailExample>();

        Assert.Contains("Choose a trail", cut.Find("[aria-label='Trail details']").TextContent);
        Assert.Equal("polite", cut.Find("[aria-label='Trail details']").GetAttribute("aria-live"));
    }

    [Fact]
    public async Task FileImportExample_ShouldPutEveryRowInTheGrid_WhenTheFileOutlastsAProgressUpdate()
    {
        var root = Render<TbRoot>();
        var cut = Render<RecipeFileImportExample>();
        var lines = Enumerable.Range(1, 250).Select(at => $"Trail {at},{at}.5").Append("half a line");

        await cut.Tb().FileUpload("Trail list").ChooseAsync(
            InputFileContent.CreateFromText(string.Join('\n', lines), "trails.csv"));

        cut.WaitForAssertion(() => Assert.Equal("1–10 of 250", cut.Find("[data-part=summary]").TextContent.Trim()));
        Assert.Equal(["Line 251, \"half a line\", isn't a name and a length."],
            cut.FindAll("[role=alert] li").Select(item => item.TextContent));
        Assert.Contains("Imported 250 trails.", root.Find("[data-part=toast]").TextContent);
    }

    [Fact]
    public async Task FileImportExample_ShouldListTenSkippedLinesAndCountTheRest_WhenNoLineIsATrail()
    {
        var root = Render<TbRoot>();
        var cut = Render<RecipeFileImportExample>();
        var lines = Enumerable.Range(1, 12).Select(at => $"Note {at}");

        await cut.Tb().FileUpload("Trail list").ChooseAsync(
            InputFileContent.CreateFromText(string.Join('\n', lines), "notes.csv"));

        cut.WaitForAssertion(() => Assert.Equal(10, cut.FindAll("[role=alert] li").Count));
        Assert.Contains("And 2 more.", cut.Find("[role=alert]").TextContent);
        Assert.Empty(cut.FindAll("table"));
        Assert.Contains("No trails were imported.", root.Find("[data-part=toast]").TextContent);
    }

    [Fact]
    public async Task WizardExample_ShouldBookTheStay_WhenEachStepIsFilledIn()
    {
        var cut = Render<RecipeWizardExample>();
        var booking = cut.Tb().Stepper("Book a hut stay");
        var night = DateOnly.FromDateTime(DateTime.Today).AddDays(7);

        await cut.Tb().Select("Hut").ChooseAsync("Ridge hut");
        await cut.Tb().DatePicker("Night").ChooseAsync(night);
        await booking.NextAsync();
        await cut.Tb().NumberField("Hikers").EnterAsync("3");
        await cut.Tb().TextField("Name for the booking").EnterAsync("Robin Hale");
        await booking.NextAsync();
        Assert.Equal("3", cut.Tb().DescriptionList().ValueOf("Hikers"));
        var finishing = booking.FinishAsync();
        cut.WaitForAssertion(() => Assert.Contains(cut.FindAll("[role=status]"),
            status => status.TextContent == "Booking your stay…"));
        await finishing;

        cut.WaitForAssertion(() => Assert.Contains($"Ridge hut on {night:D}, for 3 hikers, under Robin Hale.",
            cut.Find("[data-part=completed]").TextContent));
    }

    [Fact]
    public async Task WizardExample_ShouldStayOnReviewUntilTheGroupFits_WhenTheHutHasTooFewBeds()
    {
        var cut = Render<RecipeWizardExample>();
        var booking = cut.Tb().Stepper("Book a hut stay");
        await cut.Tb().Select("Hut").ChooseAsync("Summit hut");
        await cut.Tb().DatePicker("Night").ChooseAsync(DateOnly.FromDateTime(DateTime.Today).AddDays(7));
        await booking.NextAsync();
        await cut.Tb().NumberField("Hikers").EnterAsync("5");
        await cut.Tb().TextField("Name for the booking").EnterAsync("Robin Hale");
        await booking.NextAsync();

        await booking.FinishAsync();

        cut.WaitForAssertion(() => Assert.Contains("Summit hut has only 4 beds left that night.",
            cut.Tb().Alert("wasn't booked").Text));
        Assert.Equal("Review", booking.Current);
        Assert.Equal(["Choose another hut or night.", "Book fewer hikers."],
            cut.FindAll("[data-part=error]").Select(error => error.TextContent));

        await booking.GoToAsync("Group");
        await cut.Tb().NumberField("Hikers").EnterAsync("4");
        Assert.Empty(cut.FindAll("[data-part=error]"));
        await booking.NextAsync();
        await booking.FinishAsync();

        cut.WaitForAssertion(() => Assert.Contains("for 4 hikers", cut.Find("[data-part=completed]").TextContent));
    }

    // The figures' numbers, percentages and dates are written the way this culture writes them.
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    [Fact]
    public async Task DashboardExample_ShouldShowTheLastSevenNights_WhenLoaded()
    {
        CultureInfo.CurrentCulture = English;
        var cut = Render<RecipeDashboardExample>();

        await cut.Tb().AsyncContent("the bookings").WaitUntilLoadedAsync();

        var booked = cut.Tb().Statistic("Beds booked");
        Assert.Equal(("253", "no change on the 7 nights before"), (booked.Value, booked.Delta));
        Assert.Equal(("67%", "July 31"), (cut.Tb().Statistic("Beds filled").Value,
            cut.Tb().Statistic("Busiest night").Value));
        Assert.Contains("Of 378 beds on offer", cut.Markup);
        Assert.Contains("51 beds booked", cut.Markup);
        Assert.Equal(7, cut.Tb().Chart("Beds booked each night").Places.Count);
        Assert.Equal("114", cut.Tb().PieChart("Beds booked by hut").Value("Lower hut"));
    }

    [Fact]
    public async Task DashboardExample_ShouldLoadTheLastThirtyNights_WhenThatPeriodIsChosen()
    {
        CultureInfo.CurrentCulture = English;
        var cut = Render<RecipeDashboardExample>();
        var bookings = cut.Tb().AsyncContent("the bookings");
        await bookings.WaitUntilLoadedAsync();

        await cut.Tb().ToggleGroup("Period").ChooseAsync("30 nights");
        await bookings.WaitUntilLoadedAsync();

        var booked = cut.Tb().Statistic("Beds booked");
        Assert.Equal(("1,078", "up 2% on the 30 nights before"), (booked.Value, booked.Delta));
        Assert.Equal(30, cut.Tb().Chart("Beds booked each night").Places.Count);
        Assert.Equal("480", cut.Tb().PieChart("Beds booked by hut").Value("Lower hut"));
    }

    [Fact]
    public void ContactExample_ShouldHideTheHoneypotFromSightScreenReadersTabAndAutofill_WhenRendered()
    {
        var cut = Render<RecipeContactExample>();

        var trap = cut.Find("input[name='Question.Postscript']");
        var wrapper = trap.Closest("[aria-hidden=true]");

        Assert.NotNull(wrapper);
        Assert.Contains("tb-visually-hidden", wrapper.ClassList);
        Assert.Equal("-1", trap.GetAttribute("tabindex"));
        Assert.Equal("off", trap.GetAttribute("autocomplete"));
        // The fields people fill in stay outside the hidden wrapper.
        Assert.All(cut.FindAll("input:not([name='Question.Postscript']), textarea"),
            input => Assert.Null(input.Closest("[aria-hidden=true]")));
    }

    [Fact]
    public async Task ContactExample_ShouldConfirmTheQuestion_WhenTheEmailAndQuestionAreFilledIn()
    {
        var cut = Render<RecipeContactExample>();
        await cut.Tb().TextField("Your email").EnterAsync("robin@example.com");
        await cut.Tb().TextField("Question").EnterAsync("Is the ridge hut open in May?");

        await cut.Find("form").SubmitAsync();

        Assert.Equal("Sent. The warden will answer at robin@example.com.", cut.Find("output").TextContent);
    }

    [Fact]
    public async Task SignInExample_ShouldTellPasswordManagersWhatToFillAndShowThePassword_WhenRendered()
    {
        var cut = Render<RecipeSignInExample>();

        Assert.Equal("username webauthn", cut.Find("input[type=email]").GetAttribute("autocomplete"));
        Assert.Equal("current-password", cut.Find("input[type=password]").GetAttribute("autocomplete"));
        await cut.Tb().TextField("Password").ShowPasswordAsync();
        Assert.True(cut.Tb().TextField("Password").IsPasswordShown);
    }

    [Fact]
    public async Task SignInExample_ShouldAskForEachFieldAndThenConfirm_WhenSubmittedEmptyAndThenFilledIn()
    {
        var cut = Render<RecipeSignInExample>();
        await cut.Tb().Form("Log in").SubmitAsync();

        Assert.Equal(["Enter your email.", "Enter your password."], cut.Tb().Form("Log in").Errors);
        await cut.Tb().TextField("Email").EnterAsync("robin@example.com");
        await cut.Tb().TextField("Password").EnterAsync("Ridge-hut-2026!");
        await cut.Tb().Form("Log in").SubmitAsync();

        Assert.Equal("Filled in. Your app's page would now sign in robin@example.com.", cut.Find("output").TextContent);
    }

    private static JsonNode JsonIn(IRenderedComponent<RecipeJsonExample> cut) =>
        JsonNode.Parse(cut.Tb().TextField("Settings").Text!)!;

    private static IReadOnlyList<string?> HutsIn(IRenderedComponent<RecipeJsonExample> cut) =>
        [.. JsonIn(cut)["huts"]!.AsArray().Select(hut => hut?.GetValue<string>())];

    [Fact]
    public async Task JsonExample_ShouldSayWhichLineAndColumnIsWrongAndEmptyTheTree_WhenTheTextIsntValidJson()
    {
        var cut = Render<RecipeJsonExample>();

        // The é takes two bytes, which the column counts as one character.
        await cut.Tb().TextField("Settings").EnterAsync("{\n  \"siteName\": \"Café\", \"waitlist\": }");

        Assert.Equal("This isn't valid JSON: check line 2, column 35.", cut.Tb().TextField("Settings").Error);
        Assert.Empty(cut.Tb().Tree("Settings as a tree").Texts);
        Assert.Contains("Fix the JSON above", cut.Tb().Tree("Settings as a tree").Element.TextContent);
    }

    [Fact]
    public async Task JsonExample_ShouldSayAKeyIsRepeated_WhenAnObjectHasTheSameKeyTwice()
    {
        var cut = Render<RecipeJsonExample>();

        await cut.Tb().TextField("Settings").EnterAsync("{\"maxNights\": 3, \"maxNights\": 4}");

        Assert.Equal("An object in the JSON has the same key twice.", cut.Tb().TextField("Settings").Error);
    }

    [Fact]
    public async Task JsonExample_ShouldPrettyPrintTheText_WhenFormatIsPressed()
    {
        var cut = Render<RecipeJsonExample>();
        await cut.Tb().TextField("Settings").EnterAsync("{\"maxNights\":3,\"huts\":[\"Lower hut\"],\"note\":\"é+\"}");

        await cut.Tb().Button("Format").ClickAsync();

        Assert.Equal("{\n  \"maxNights\": 3,\n  \"huts\": [\n    \"Lower hut\"\n  ],\n  \"note\": \"é+\"\n}",
            cut.Tb().TextField("Settings").Text!.ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task JsonExample_ShouldShowEachValueInItsFieldAndWriteWhatsSaved_WhenAValueIsEdited()
    {
        var cut = Render<RecipeJsonExample>();
        var maxNights = cut.Tb().InPlaceEditor("maxNights");
        Assert.Equal("3", maxNights.Text);
        Assert.Equal("\"Ridge hut\"", cut.Tb().InPlaceEditor("huts[1]").Text);

        await maxNights.EditAsync();
        await cut.Tb().TextField("maxNights").EnterAsync("4");
        await maxNights.SaveAsync();
        Assert.Equal("4", maxNights.Text);
        await maxNights.EditAsync();
        await cut.Tb().TextField("maxNights").EnterAsync("[4, 5]");
        await maxNights.SaveAsync();

        Assert.Equal("[4,5]", JsonIn(cut)["maxNights"]!.ToJsonString());
        Assert.Equal(["[0]", "[1]"], cut.Tb().Tree("Settings as a tree").Branch("JSON", "maxNights").Texts);
    }

    [Fact]
    public async Task JsonExample_ShouldAddANullValueWhereAsked_WhenAnAddButtonIsPressed()
    {
        var cut = Render<RecipeJsonExample>();

        await cut.Tb().Button("Add at huts[1]").ClickAsync();
        await cut.Tb().Button("Add to season after opens").ClickAsync();
        await cut.Tb().Button("Add to season").ClickAsync();

        Assert.Equal(["Lower hut", null, "Ridge hut", "Summit hut"], HutsIn(cut));
        Assert.Equal("""{"opens":"05-01","newKey":null,"closes":"10-15","newKey2":null}""",
            JsonIn(cut)["season"]!.ToJsonString());
    }

    [Fact]
    public async Task JsonExample_ShouldAddTheFirstValue_WhenTheSlotInsideAnEmptyObjectOrArrayIsPressed()
    {
        var cut = Render<RecipeJsonExample>();
        await cut.Tb().TextField("Settings").EnterAsync("""{"a": {}, "b": []}""");

        await cut.Tb().Button("Add the first key to a").ClickAsync();
        await cut.Tb().Button("Add at b[0]").ClickAsync();

        Assert.Equal("""{"a":{"newKey":null},"b":[null]}""", JsonIn(cut).ToJsonString());
    }

    [Fact]
    public async Task JsonExample_ShouldTakeTheValueOutOfTheJson_WhenItsRemoveButtonIsPressed()
    {
        var cut = Render<RecipeJsonExample>();

        await cut.Tb().Button("Remove huts[0]").ClickAsync();
        await cut.Tb().Button("Remove season").ClickAsync();

        Assert.Equal(["Ridge hut", "Summit hut"], HutsIn(cut));
        Assert.Null(JsonIn(cut)["season"]);
        Assert.Equal(["siteName", "maxNights", "waitlist", "huts", "closedDates", "discounts"],
            JsonIn(cut).AsObject().Select(pair => pair.Key));
    }

    [Fact]
    public async Task JsonExample_ShouldReorderTheArray_WhenAnItemIsMovedDown()
    {
        var cut = Render<RecipeJsonExample>();

        await cut.Tb().Tree("Settings as a tree").MoveDownAsync("JSON", "huts", "[0]");

        Assert.Equal(["Ridge hut", "Lower hut", "Summit hut"], HutsIn(cut));
    }

    [Fact]
    public async Task JsonExample_ShouldMoveTheItemIntoTheArray_WhenAnArrayItemMovesIntoAnotherArray()
    {
        var cut = Render<RecipeJsonExample>();
        var tree = cut.Tb().Tree("Settings as a tree");
        await cut.Tb().TextField("Settings").EnterAsync("""{"a": [1], "b": [2]}""");

        await tree.DragIntoAsync(["JSON", "b", "[0]"], ["JSON", "a"]);
        Assert.Equal("""{"a":[1,2],"b":[]}""", JsonIn(cut).ToJsonString());
        await cut.Tb().TextField("Settings").EnterAsync("[[1, 2], 3]");
        await tree.MoveInAsync("JSON", "[1]");

        Assert.Equal("[[1,2,3]]", JsonIn(cut).ToJsonString());
    }

    [Fact]
    public async Task JsonExample_ShouldRefuseTheMoveAndSayWhy_WhenTheTargetObjectHasTheKey()
    {
        var cut = Render<RecipeJsonExample>();
        await cut.Tb().TextField("Settings").EnterAsync("""{"a": {"x": 1}, "b": {"x": 2}}""");

        await cut.Tb().Tree("Settings as a tree").DragIntoAsync(["JSON", "b", "x"], ["JSON", "a"]);

        Assert.Equal("""{"a":{"x":1},"b":{"x":2}}""", JsonIn(cut).ToJsonString());
        Assert.Contains("This object already has x.", Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task JsonExample_ShouldNameEachValueByItsPath_WhenAnArrayHoldsObjects()
    {
        var cut = Render<RecipeJsonExample>();

        Assert.Equal("\"EARLY\"", cut.Tb().InPlaceEditor("discounts[0].code").Text);
        Assert.Equal("\"GROUP\"", cut.Tb().InPlaceEditor("discounts[1].code").Text);
        Assert.Equal("\"05-01\"", cut.Tb().InPlaceEditor("season.opens").Text);
        await cut.Tb().Button("Remove discounts[1].code").ClickAsync();

        Assert.Equal("""[{"code":"EARLY","percent":10},{"percent":15}]""", JsonIn(cut)["discounts"]!.ToJsonString());
    }

    [Fact]
    public async Task JsonExample_ShouldOfferNoMove_WhenAnArrayItemWouldLeaveItsArrayForAnObject()
    {
        var cut = Render<RecipeJsonExample>();

        // Moving out of huts would put the item in the root object, where it would need a key, so the menu turns that off.
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Tree("Settings as a tree").MoveOutAsync("JSON", "huts", "[0]"));

        Assert.Equal(["Lower hut", "Ridge hut", "Summit hut"], HutsIn(cut));
    }

    [Fact]
    public async Task JsonExample_ShouldRefuseAKeyItsObjectHasAndRenameOtherwise_WhenAKeyIsRenamed()
    {
        var cut = Render<RecipeJsonExample>();
        var tree = cut.Tb().Tree("Settings as a tree");

        await tree.RenameAsync(["JSON", "maxNights"], "siteName");
        Assert.Equal("This object already has siteName.", cut.Find("[data-part=rename-error]").TextContent);
        await cut.Find("[data-part=rename]").TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "Escape" });
        await tree.RenameAsync(["JSON", "maxNights"], "MaxNights");

        Assert.Equal(["siteName", "season", "MaxNights", "waitlist", "huts", "closedDates", "discounts"],
            JsonIn(cut).AsObject().Select(pair => pair.Key));
    }
}
