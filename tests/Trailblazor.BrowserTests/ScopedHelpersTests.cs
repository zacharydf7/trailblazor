using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class ScopedHelpersTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    // TrailblazorMarkupTests finds the same two controls by the same names in bUnit, which keeps the kits' naming
    // rules together.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tb_ShouldFindAFieldAndAButtonByTheElementsThatNameThem_WhenTheyUseAriaLabelledBy(string browser)
    {
        var page = await OpenAsync(browser, "/named-by");

        // A field is found by any one of the elements that label it, and a button by all of them joined.
        await page.Tb().TextField("Trip").EnterAsync("Bring water");
        await page.Tb().Button("Delete Ridge loop").ClickAsync();

        await Expect(page.GetByTestId("state")).ToHaveTextAsync("Bring water / 1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tb_ShouldFindTheFieldInTheDialog_WhenTheDialogIsTheScope(string browser)
    {
        var page = await OpenAsync(browser, "/scoped-helpers");
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Edit" });

        await dialog.Tb().Select("Trail").ChooseAsync("Ridge");

        await Expect(page.GetByTestId("dialog-trail")).ToHaveTextAsync("Ridge");
        await Expect(page.GetByTestId("page-trail")).ToHaveTextAsync("none");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tb_ShouldDriveTheFieldTheLocatorFinds_WhenGivenALocatorInsteadOfALabel(string browser)
    {
        var page = await OpenAsync(browser, "/scoped-helpers");
        var texts = await OpenAsync(browser, "/examples/text-field");
        var towns = await OpenAsync(browser, "/examples/autocomplete");
        var stove = page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Stove" });

        await page.Tb().NumberField(stove.GetByLabel("Count")).EnterAsync("3");
        await texts.Tb().TextField(texts.GetByLabel("Campsite")).EnterAsync("Pine");
        await towns.Tb().Autocomplete(towns.GetByLabel("Trailhead")).ChooseAsync("cedar", "Cedar Flats River valley");

        await Expect(page.GetByTestId("counts")).ToHaveTextAsync("0,3");
        await Expect(texts.GetByLabel("Campsite")).ToHaveValueAsync("Pine");
        await Expect(towns.GetByText("Starting at:")).ToHaveTextAsync("Starting at: Cedar Flats");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tb_ShouldFindTheFieldInTheRow_WhenAGridRowIsTheScope(string browser)
    {
        var page = await OpenAsync(browser, "/scoped-helpers");
        var stove = page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Stove" });

        await stove.Tb().NumberField("Count").EnterAsync("3");

        await Expect(page.GetByTestId("counts")).ToHaveTextAsync("0,3");
    }

    private async Task<IFrameLocator> FramedAsync(string browser, string path) =>
        (await OpenAsync(browser, $"/framed/{path}")).FrameLocator("iframe[title=Framed]");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tb_ShouldFindTheListOrBoxAFieldOpens_WhenAFrameIsTheScope(string browser)
    {
        var comment = (await FramedAsync(browser, "slow-callbacks")).Tb().MentionInput("Slow comment");
        var notes = (await FramedAsync(browser, "rich-text-mentions")).Tb().RichTextEditor("Notes");
        var leader = await FramedAsync(browser, "examples/smart-paste/basic");

        await comment.TypeAsync("Hi @an");
        await comment.ChooseAsync("Ana Lopez");
        await notes.MentionAsync(" @ad", "Adam Ant");
        await leader.Tb().SmartPaste().PasteAsync("Robin Vale, robin@ridge.example, 555-0100, a party of 4");

        Assert.StartsWith("Hi @Ana Lopez", await comment.TextAsync());
        Assert.Contains("Adam Ant", await notes.HtmlAsync());
        Assert.Equal("Robin Vale", await leader.Tb().TextField("Leader's name").TextAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tb_ShouldFindTheDialogAnActionOpensOrAnswers_WhenAFrameIsTheScope(string browser)
    {
        var classes = await FramedAsync(browser, "examples/scheduler/recurring");
        var trip = await FramedAsync(browser, "examples/stepper");
        var hike = await FramedAsync(browser, "examples/tabs");
        var slow = await FramedAsync(browser, "dialog-slow");

        await classes.Tb().Scheduler("Climbing wall classes").MoveAsync("Youth team",
            new DateTime(2026, 6, 16, 17, 0, 0), RecurrenceScope.AllEvents);
        await trip.Tb().Stepper("Trip checkout").NextAsync();
        await trip.Tb().TextField("Name on the card").EnterAsync("Robin Hale");
        await trip.Tb().Stepper("Trip checkout").GoToAsync("Trip");
        await hike.Tb().TextField("Journal entry").EnterAsync("Bring extra water.");
        await hike.Tb().Tabs("Hike planner").SelectAsync("Schedule");
        await slow.Tb().Button("Open notes").ClickAsync();
        await slow.Tb().Dialog("Slow notes").ChooseAsync("Close");

        await Expect(classes.Locator("output")).ToHaveTextAsync("Moved every Youth team to Tue Jun 16, 5:00 PM");
        await Expect(trip.GetByRole(AriaRole.Alertdialog, new() { Name = "Leave payment?" })).ToBeVisibleAsync();
        await Expect(hike.GetByRole(AriaRole.Alertdialog, new() { Name = "Leave the journal?" })).ToBeVisibleAsync();
        Assert.Equal("closed 1", await slow.GetByTestId("slow").TextContentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tb_ShouldPressDragCopyAndFollowInTheFrame_WhenAFrameIsTheScope(string browser)
    {
        var journal = await FramedAsync(browser, "ribbon-key-tips");
        var bookings = await FramedAsync(browser, "examples/scheduler/moving");
        var wall = bookings.Tb().Scheduler("Climbing wall bookings");
        var hikes = (await FramedAsync(browser, "grid-cells")).Tb().Grid("Hikes");
        var names = await FramedAsync(browser, "accessible-names");

        await journal.Tb().Ribbon("Journal").PressKeyTipsAsync("H", "N");
        await wall.ShowViewAsync(SchedulerView.Month);
        await wall.DragAsync("Youth team", new DateOnly(2026, 6, 24));
        await (await hikes.CellAsync("Eagle Ridge", "Region")).FocusAsync();
        var copied = await hikes.CopyAsync();
        await names.Tb().Button("Check").ClickAsync();
        await names.Tb().ValidationSummary().FollowAsync("Pick a trail.");

        await Expect(journal.GetByTestId("last")).ToHaveTextAsync("New entry");
        await Expect(bookings.Locator("output"))
            .ToHaveTextAsync("Moved Youth team to Wed Jun 24, 4:00 PM to 5:30 PM");
        Assert.Equal("North ridge", copied);
        await Expect(names.GetByLabel("Trail", new() { Exact = true })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tb_ShouldFindTheFieldsInTheFrame_WhenAFrameIsTheScope(string browser)
    {
        var page = await OpenAsync(browser, "/frame-helpers");
        var frame = page.FrameLocator("iframe[title=Helpers]");

        await frame.GetByRole(AriaRole.Dialog, new() { Name = "Edit" }).Tb().Select("Trail").ChooseAsync("Pine");
        await frame.Tb().Grid("Orders").Row("Tent").Tb().NumberField("Count").EnterAsync("2");
        await frame.Tb().Grid("Orders").SortAsync("Name");

        await Expect(frame.GetByTestId("dialog-trail")).ToHaveTextAsync("Pine");
        await Expect(frame.GetByTestId("counts")).ToHaveTextAsync("2,0");
        await Expect(frame.GetByRole(AriaRole.Row).Nth(1)).ToContainTextAsync("Stove");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tb_ShouldDragItemsAndRowsInTheFrame_WhenTheFrameIsSetInFromThePage(string browser)
    {
        var page = await OpenAsync(browser, "/frame-helpers");
        var frame = page.FrameLocator("iframe[title=Sortable]");

        await frame.Tb().Sortable("Rules").DragAfterAsync("Block spam", "Star the team");
        await frame.Tb().Grid("Route stops").DragRowBeforeAsync("Summit Gate", "Trailhead");

        await Expect(frame.GetByTestId("order"))
            .ToHaveTextAsync("Flag invoices, Star the team, Block spam, Catch-all");
        var stops = frame.GetByRole(AriaRole.Table, new() { Name = "Route stops" })
            .Locator("tbody td[data-column=stop]");
        await Expect(stops).ToHaveTextAsync(["Summit Gate", "Trailhead", "Lake camp"]);
    }
}
