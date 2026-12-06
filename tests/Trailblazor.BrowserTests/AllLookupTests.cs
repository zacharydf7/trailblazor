using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// AllAsync lists every component a locator drives in the scope, in document order, and nothing of another kind.
public class AllLookupTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static readonly Type[] Fields =
    [
        typeof(TbTextFieldLocator), typeof(TbSelectLocator), typeof(TbListBoxLocator), typeof(TbTransferListLocator),
        typeof(TbCheckboxLocator), typeof(TbCheckboxGroupLocator), typeof(TbRadioGroupLocator), typeof(TbRatingLocator),
        typeof(TbToggleGroupLocator), typeof(TbNumberFieldLocator), typeof(TbDurationFieldLocator),
        typeof(TbRecurrenceEditorLocator), typeof(TbSliderLocator),
        typeof(TbRangeSliderLocator), typeof(TbAutocompleteLocator), typeof(TbMentionInputLocator),
        typeof(TbCascaderLocator), typeof(TbColorPickerLocator), typeof(TbFileUploadLocator), typeof(TbTagInputLocator),
        typeof(TbCalendarLocator), typeof(TbSignaturePadLocator), typeof(TbRichTextEditorLocator),
        typeof(TbMarkdownEditorLocator), typeof(TbTimePickerLocator), typeof(TbDatePickerLocator),
        typeof(TbDateTimePickerLocator), typeof(TbDateRangePickerLocator), typeof(TbTreeSelectLocator),
        typeof(TbTreeLocator), typeof(TbGridLocator), typeof(TbTabsLocator),
    ];

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AllAsync_ShouldFindEachFieldOnlyThroughItsOwnLocator_WhenOneOfEachKindIsOnThePage(string browser)
    {
        var page = await OpenAsync(browser, "/every-field");
        await page.Tb().Grid("Hikes").EditRowAsync("Pine");
        await page.Tb().QueryBuilder("Search").AddConditionAsync();

        var found = new List<string>();
        foreach (var locator in Fields)
        {
            var labels = new List<string>();
            foreach (var field in await AllAsync(page.Tb(), locator))
            {
                labels.Add(field is TbFieldLocator named ? await named.LabelAsync() : "unlabeled");
            }

            found.Add($"{locator.Name}: {string.Join(", ", labels)}");
        }

        // A required field's asterisk isn't part of its label. The fields, tree and tabs that the transfer list, the
        // date picker, the tree select, the grid, the pager, the query builder and the ribbon render are theirs.
        Assert.Equal(
        [
            "TbTextFieldLocator: Text, Code, Name, Email", "TbSelectLocator: Select, Multi select",
            "TbListBoxLocator: List box", "TbTransferListLocator: Transfer", "TbCheckboxLocator: Checkbox, Switch",
            "TbCheckboxGroupLocator: Checkbox group", "TbRadioGroupLocator: Radio group", "TbRatingLocator: Rating",
            "TbToggleGroupLocator: unlabeled", "TbNumberFieldLocator: Number",
            "TbDurationFieldLocator: Duration", "TbRecurrenceEditorLocator: Recurrence", "TbSliderLocator: Slider",
            "TbRangeSliderLocator: Range", "TbAutocompleteLocator: Autocomplete", "TbMentionInputLocator: Mention",
            "TbCascaderLocator: Cascader", "TbColorPickerLocator: Color", "TbFileUploadLocator: File",
            "TbTagInputLocator: Tags", "TbCalendarLocator: Calendar", "TbSignaturePadLocator: Signature",
            "TbRichTextEditorLocator: Rich text", "TbMarkdownEditorLocator: Markdown", "TbTimePickerLocator: Time",
            "TbDatePickerLocator: Date", "TbDateTimePickerLocator: Date and time",
            "TbDateRangePickerLocator: Date range", "TbTreeSelectLocator: Tree select",
            "TbTreeLocator: unlabeled", "TbGridLocator: unlabeled", "TbTabsLocator: unlabeled",
        ], found);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AllAsync_ShouldFindTheDateTimePickerAndReadItsLabel_WhenThePageIsStatic(string browser)
    {
        // A static date and time picker is the browser's own box, without the picker's group of boxes.
        var page = await OpenStaticAsync(browser, "/static-date-time-picker");

        var pickers = await page.Tb().AllAsync<TbDateTimePickerLocator>();

        Assert.Equal("Starts", await pickers.Single().LabelAsync());
        Assert.Equal("Starts", await page.Tb().DateTimePicker("Starts").LabelAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AllAsync_ShouldListOnlyTheFieldsInTheScopeAndDriveEach_WhenCalledOnALocator(string browser)
    {
        var page = await OpenAsync(browser, "/every-field");
        var contact = page.GetByRole(AriaRole.Region, new() { Name = "Contact" });

        var fields = await contact.Tb().AllAsync<TbTextFieldLocator>();
        // Pick by a read, awaited in a loop, since each read is a call to the browser.
        TbTextFieldLocator? email = null;
        foreach (var field in fields)
        {
            email = await field.LabelAsync() == "Email" ? field : email;
        }

        await email!.EnterAsync("ada@example.com");

        Assert.Equal(2, fields.Count);
        Assert.Equal("ada@example.com", await page.Tb().TextField("Email").TextAsync());
        Assert.Equal("", await page.Tb().TextField("Name").TextAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AllAsync_ShouldFindTheButtonsAndLinksAndNoGrid_WhenCalledOnTheirSection(string browser)
    {
        var page = await OpenAsync(browser, "/every-field");
        var actions = page.GetByRole(AriaRole.Region, new() { Name = "Actions" }).Tb();

        var buttons = await actions.AllAsync<TbButtonLocator>();
        var links = await actions.AllAsync<TbLinkLocator>();

        await Expect(buttons[0].Element).ToHaveAccessibleNameAsync("Save");
        await Expect(buttons[1].Element).ToHaveAccessibleNameAsync("Close");
        await Expect(links.Single().Element).ToHaveAccessibleNameAsync("Guide");
        Assert.Equal(2, buttons.Count);
        Assert.Empty(await actions.AllAsync<TbGridLocator>());
    }

    private static async Task<IEnumerable<object>> AllAsync(TrailblazorPage page, Type locator)
    {
        var listing = (Task)typeof(TrailblazorPage).GetMethod(nameof(TrailblazorPage.AllAsync))!
            .MakeGenericMethod(locator).Invoke(page, [])!;
        await listing;
        return (IEnumerable<object>)listing.GetType().GetProperty("Result")!.GetValue(listing)!;
    }
}
