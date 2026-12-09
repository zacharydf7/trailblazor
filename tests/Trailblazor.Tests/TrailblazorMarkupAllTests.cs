using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor.Tests;

public class TrailblazorMarkupAllTests : BunitContext
{
    private static readonly IReadOnlyList<string> Towns = ["Pine", "Oak"];

    public TrailblazorMarkupAllTests() => this.AddTrailblazor();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void All_ShouldFindEachFieldOnlyThroughItsOwnDriver_WhenOneOfEachKindIsInTheMarkup(bool interactive)
    {
        if (!interactive)
        {
            SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        }

        var cut = Render(EveryField);

        // A transfer list's list boxes and a date picker's or tree select's calendar and tree are parts of those.
        var found = Fields.Select(driver => $"{driver.Name}: " + string.Join(", ", All(cut, driver)
            .Select(field => field is TbFieldDriver named ? named.Label : "unlabeled")));
        Assert.Equal(new Dictionary<string, string>
        {
            [nameof(TbTextFieldDriver)] = "Text, Code", [nameof(TbSelectDriver)] = "Select, Multi select",
            [nameof(TbListBoxDriver)] = "List box, Multi list box", [nameof(TbTransferListDriver)] = "Transfer",
            [nameof(TbCheckboxDriver)] = "Checkbox, Switch", [nameof(TbCheckboxGroupDriver)] = "Checkbox group",
            [nameof(TbRadioGroupDriver)] = "Radio group", [nameof(TbRatingDriver)] = "Rating",
            [nameof(TbToggleGroupDriver)] = "unlabeled, unlabeled", [nameof(TbNumberFieldDriver)] = "Number",
            [nameof(TbDurationFieldDriver)] = "Duration",
            [nameof(TbSliderDriver)] = "Slider", [nameof(TbRangeSliderDriver)] = "Range",
            [nameof(TbMultiSliderDriver)] = "Multi slider",
            [nameof(TbRecurrenceEditorDriver)] = "Recurrence",
            [nameof(TbAutocompleteDriver)] = "Autocomplete", [nameof(TbMentionInputDriver)] = "Mention",
            [nameof(TbCascaderDriver)] = "Cascader", [nameof(TbColorPickerDriver)] = "Color",
            [nameof(TbFileUploadDriver)] = "File", [nameof(TbTagInputDriver)] = "Tags",
            [nameof(TbCalendarDriver)] = "Calendar", [nameof(TbSignaturePadDriver)] = "Signature",
            [nameof(TbRichTextEditorDriver)] = "Rich text", [nameof(TbMarkdownEditorDriver)] = "Markdown",
            [nameof(TbTimePickerDriver)] = "Time", [nameof(TbDatePickerDriver)] = "Date",
            [nameof(TbDateTimePickerDriver)] = "Date and time", [nameof(TbDateRangePickerDriver)] = "Date range",
            [nameof(TbTreeSelectDriver)] = "Tree select, Multi tree select", [nameof(TbTreeDriver)] = "",
        }.Select(expected => $"{expected.Key}: {expected.Value}"), found);
    }

    [Fact]
    public async Task All_ShouldLeaveOutTheFieldsAComponentRendersForItself_WhenGridsPagersAndBuildersShowThem()
    {
        var cut = Render(builder =>
        {
            Field<TbTextField<string>>(builder, "Name");
            Grid(builder, "Hikes", GridFilterMode.Row);
            Grid(builder, "Walks", GridFilterMode.Menu);
            Component<TbPagination>(builder, ("AriaLabel", "Pages"), ("PageCount", 10), ("Compact", true));
            Field<TbTransferList<string>>(builder, "Crew", ("Items", Towns), ("Filterable", true));
            Field<TbQueryBuilder>(builder, "Search", ("Fields", QueryField.For<Hike>()));
        });
        await cut.Tb().Grid("Hikes").EditRowAsync("Pine");
        await cut.Tb().QueryBuilder("Search").AddConditionAsync();

        var found = Fields.Select(driver => $"{driver.Name}: " + string.Join(", ", All(cut, driver)
            .Select(field => field is TbFieldDriver named ? named.Label : "unlabeled")))
            .Where(listed => !listed.EndsWith(": ", StringComparison.Ordinal));

        // The grids' search, page size, filter and editing fields, the pager's page box, the transfer list's filters
        // and the query builder's fields are theirs.
        Assert.Equal(["TbTextFieldDriver: Name", "TbTransferListDriver: Crew"], found);
    }

    [Fact]
    public void All_ShouldListTheAppsFields_WhenTheyAreInAGridsToolbar()
    {
        var cut = Render(builder => Component<TbDataGrid<Hike>>(builder, ("AriaLabel", "Hikes"),
            ("Items", (IReadOnlyList<Hike>)[new("Pine")]), ("ToolbarContent", (RenderFragment)(toolbar =>
            {
                Field<TbMarkdownEditor>(toolbar, "Notes");
                Field<TbTextField<string>>(toolbar, "Name");
            })), ("ChildContent", (RenderFragment)(columns =>
            {
                columns.OpenComponent<TbColumn<Hike, object?>>(0);
                columns.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field),
                    (System.Linq.Expressions.Expression<Func<Hike, object?>>)(hike => hike.Name));
                columns.CloseComponent();
            }))));

        // A markdown editor's root is its editor part, as a grid's cell editor is, but it's the app's own field.
        var found = cut.Tb().All<TbMarkdownEditorDriver>().Select(field => field.Label)
            .Concat(cut.Tb().All<TbTextFieldDriver>().Select(field => field.Label));

        Assert.Equal(["Notes", "Name"], found);
    }

    // A new field's driver joins the test above, which fails until All lists that field.
    [Fact]
    public void Fields_ShouldNameEveryFieldDriver_WhenTheTestingPackageIsScanned()
    {
        var unlisted = typeof(TbFieldDriver).Assembly.GetExportedTypes()
            .Where(type => type.IsSubclassOf(typeof(TbFieldDriver)) && !Fields.Contains(type))
            .Select(type => type.Name);

        Assert.Empty(unlisted);
    }

    // A field's Playwright helper lists the labels of the fields of its kind when its label isn't found, so every
    // field's locator needs its kind, which the kit keeps internal.
    [Fact]
    public void Kinds_ShouldNameEveryFieldLocator_WhenThePlaywrightPackageIsScanned()
    {
        var find = typeof(Trailblazor.Testing.Playwright.TrailblazorPage).Assembly
            .GetType("Trailblazor.Testing.Playwright.Kinds")!.GetMethod("Find")!;

        var unlisted = typeof(Trailblazor.Testing.Playwright.TbFieldLocator).Assembly.GetExportedTypes()
            .Where(type => type.IsSubclassOf(typeof(Trailblazor.Testing.Playwright.TbFieldLocator)))
            .Where(type => find.Invoke(null, [type]) is null).Select(type => type.Name);

        Assert.Empty(unlisted);
    }

    [Fact]
    public async Task All_ShouldListTheFieldsInDocumentOrderAndDriveEach_WhenSeveralAreOfOneKind()
    {
        string? email = null;
        var cut = Render(builder =>
        {
            Field<TbTextField<string>>(builder, "Name", ("Required", true));
            Field<TbTextField<string>>(builder, "Email", ("ValueChanged",
                EventCallback.Factory.Create<string?>(this, (string? typed) => email = typed)));
            Field<TbTextField<string>>(builder, "Notes", ("AriaLabel", "Notes"));
        });

        var fields = cut.Tb().All<TbTextFieldDriver>();
        await fields[1].EnterAsync("ada@example.com");

        // A required field's asterisk isn't part of its label.
        Assert.Equal(["Name", "Email", "Notes"], fields.Select(field => field.Label));
        Assert.Equal("ada@example.com", email);
        Assert.Equal(["Email"], cut.Tb().All<TbTextFieldDriver>().Where(field => field.Label.StartsWith('E'))
            .Select(field => field.Label));
    }

    [Fact]
    public void All_ShouldListOnlyTheFieldsInTheScope_WhenCalledWithin()
    {
        var cut = Render(builder =>
        {
            builder.OpenElement(0, "section");
            builder.AddAttribute(1, "id", "billing");
            Field<TbTextField<string>>(builder, "Billing name");
            builder.CloseElement();
            builder.OpenElement(2, "section");
            builder.AddAttribute(3, "id", "shipping");
            Field<TbTextField<string>>(builder, "Shipping name");
            Field<TbTextField<string>>(builder, "Shipping street");
            builder.CloseElement();
        });

        var shipping = cut.Tb().Within(() => cut.Find("#shipping")).All<TbTextFieldDriver>();

        Assert.Equal(["Shipping name", "Shipping street"], shipping.Select(field => field.Label));
    }

    [Fact]
    public void All_ShouldReturnAnEmptyList_WhenNoneOfTheKindIsInTheMarkup()
    {
        var cut = Render(builder => Field<TbTextField<string>>(builder, "Name"));

        Assert.Empty(cut.Tb().All<TbSelectDriver>());
    }

    [Fact]
    public void All_ShouldThrow_WhenGivenADriverItDoesNotList()
    {
        var cut = Render(builder => Field<TbTextField<string>>(builder, "Name"));

        var error = Assert.Throws<NotSupportedException>(() => cut.Tb().All<TbDialogDriver>());

        Assert.Equal("All lists fields, toggle groups, buttons, links, data grids, trees and tabs, not "
            + "TbDialogDrivers; find one by its name instead.", error.Message);
    }

    [Fact]
    public void All_ShouldFindButtonsLinksGridsTreesAndTabs_WhenTheMarkupHoldsThemAndTheirLookAlikes()
    {
        var cut = Render(builder =>
        {
            Component<TbButton>(builder, ("ChildContent", Text("Save")));
            Component<TbIconButton>(builder, ("AriaLabel", "Close"), ("Icon", BuiltInIcons.Close));
            Component<TbLink>(builder, ("Href", "/guide"), ("ChildContent", Text("Guide")));
            Component<TbDataGrid<string>>(builder, ("AriaLabel", "Trails"), ("Items", Towns),
                ("ChildContent", (RenderFragment)(columns =>
                {
                    columns.OpenComponent<TbColumn<string, object?>>(0);
                    columns.AddAttribute(1, nameof(TbColumn<string, object?>.Title), "Name");
                    columns.AddAttribute(2, nameof(TbColumn<string, object?>.Field),
                        (System.Linq.Expressions.Expression<Func<string, object?>>)(town => town));
                    columns.CloseComponent();
                })));
            Component<TbTreeView<string, string>>(builder, ("AriaLabel", "Outline"),
                ("ChildContent", (RenderFragment)(items =>
                {
                    items.OpenComponent<TbTreeItem<string>>(0);
                    items.AddAttribute(1, nameof(TbTreeItem<string>.Text), "Part one");
                    items.CloseComponent();
                })));
            Field<TbTreeSelect<string, string>>(builder, "Area", ("Items", Towns),
                ("ItemText", (Func<string, string>)(town => town)));
            Component<TbTabs>(builder, ("AriaLabel", "Views"), ("ChildContent", Tab("Map")));
            Component<TbRibbon>(builder, ("AriaLabel", "Planner"), ("ChildContent", (RenderFragment)(tabs =>
            {
                tabs.OpenComponent<TbRibbonTab>(0);
                tabs.AddAttribute(1, nameof(TbRibbonTab.Title), "Home");
                tabs.CloseComponent();
            })));
        });

        var found = (string.Join(", ", cut.Tb().All<TbButtonDriver>().Select(button => Choices(button.Element))),
            cut.Tb().All<TbLinkDriver>().Count, cut.Tb().All<TbGridDriver>().Count, cut.Tb().All<TbTreeDriver>().Count,
            string.Join(", ", cut.Tb().All<TbTabsDriver>()
                .Select(tabs => tabs.Element.QuerySelector("[role=tablist]")!.GetAttribute("aria-label"))));

        // A tree select's tree is part of it, and a ribbon's tabs are part of the ribbon.
        Assert.Equal(("Save, Close", 1, 1, 1, "Views"), found);
    }

    private static void Grid(RenderTreeBuilder builder, string name, GridFilterMode filters) =>
        Component<TbDataGrid<Hike>>(builder, ("AriaLabel", name), ("Items", (IReadOnlyList<Hike>)[new("Pine")]),
            ("ShowSearch", true), ("PageSize", (int?)10), ("PageSizes", (IReadOnlyList<int>)[10, 20]),
            ("FilterMode", filters), ("EditMode", GridEditMode.Row), ("ChildContent", (RenderFragment)(columns =>
            {
                columns.OpenComponent<TbColumn<Hike, object?>>(0);
                columns.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field),
                    (System.Linq.Expressions.Expression<Func<Hike, object?>>)(hike => hike.Name));
                columns.AddAttribute(2, nameof(TbColumn<Hike, object?>.Filterable), true);
                columns.AddAttribute(3, nameof(TbColumn<Hike, object?>.Editable), true);
                columns.CloseComponent();
            })));

    public sealed class Hike(string name)
    {
        public string Name { get; set; } = name;
    }

    private static string Choices(AngleSharp.Dom.IElement button) =>
        button.GetAttribute("aria-label") ?? button.TextContent.Trim();

    private static IEnumerable<object> All(IRenderedComponent<IComponent> cut, Type driver) =>
        (IEnumerable<object>)typeof(TrailblazorMarkup).GetMethod(nameof(TrailblazorMarkup.All))!
            .MakeGenericMethod(driver).Invoke(cut.Tb(), [])!;

    private static readonly Type[] Fields =
    [
        typeof(TbTextFieldDriver), typeof(TbSelectDriver), typeof(TbListBoxDriver), typeof(TbTransferListDriver),
        typeof(TbCheckboxDriver), typeof(TbCheckboxGroupDriver), typeof(TbRadioGroupDriver), typeof(TbRatingDriver),
        typeof(TbToggleGroupDriver), typeof(TbNumberFieldDriver), typeof(TbDurationFieldDriver), typeof(TbSliderDriver),
        typeof(TbRangeSliderDriver), typeof(TbMultiSliderDriver), typeof(TbRecurrenceEditorDriver),
        typeof(TbAutocompleteDriver), typeof(TbMentionInputDriver), typeof(TbCascaderDriver),
        typeof(TbColorPickerDriver), typeof(TbFileUploadDriver), typeof(TbTagInputDriver), typeof(TbCalendarDriver),
        typeof(TbSignaturePadDriver), typeof(TbRichTextEditorDriver), typeof(TbMarkdownEditorDriver),
        typeof(TbTimePickerDriver), typeof(TbDatePickerDriver), typeof(TbDateTimePickerDriver),
        typeof(TbDateRangePickerDriver), typeof(TbTreeSelectDriver), typeof(TbTreeDriver),
    ];

    private static readonly RenderFragment EveryField = builder =>
    {
        Field<TbTextField<string>>(builder, "Text");
        Field<TbCodeField>(builder, "Code");
        Field<TbSelect<string>>(builder, "Select");
        Field<TbMultiSelect<string>>(builder, "Multi select");
        Field<TbListBox<string>>(builder, "List box");
        Field<TbMultiListBox<string>>(builder, "Multi list box");
        Field<TbTransferList<string>>(builder, "Transfer", ("Items", Towns));
        Field<TbCheckbox<bool>>(builder, "Checkbox");
        Field<TbSwitch>(builder, "Switch");
        Field<TbCheckboxGroup<string>>(builder, "Checkbox group");
        Field<TbRadioGroup<string>>(builder, "Radio group");
        Field<TbRating>(builder, "Rating");
        Field<TbToggleGroup<string>>(builder, "Toggle group");
        Field<TbMultiToggleGroup<string>>(builder, "Multi toggle group");
        Field<TbNumberField<int>>(builder, "Number");
        Field<TbDurationField<TimeSpan>>(builder, "Duration");
        Field<TbSlider<int>>(builder, "Slider");
        Field<TbRangeSlider<int>>(builder, "Range");
        Field<TbMultiSlider<int>>(builder, "Multi slider", ("Value", new[] { 20, 60 }));
        Field<TbRecurrenceEditor>(builder, "Recurrence", ("Value", "FREQ=WEEKLY;COUNT=3;BYDAY=MO"));
        Field<TbAutocomplete<string>>(builder, "Autocomplete", ("Items", Towns));
        Field<TbMentionInput>(builder, "Mention");
        Field<TbCascader<string>>(builder, "Cascader");
        Field<TbColorPicker>(builder, "Color");
        Field<TbFileUpload>(builder, "File");
        Field<TbTagInput>(builder, "Tags");
        Field<TbCalendar<DateOnly>>(builder, "Calendar");
        Field<TbSignaturePad>(builder, "Signature");
        Field<TbRichTextEditor>(builder, "Rich text");
        Field<TbMarkdownEditor>(builder, "Markdown");
        Field<TbTimePicker<TimeOnly>>(builder, "Time");
        Field<TbDatePicker<DateOnly>>(builder, "Date");
        Field<TbDateTimePicker<DateTime>>(builder, "Date and time");
        Field<TbDateRangePicker<DateOnly>>(builder, "Date range");
        Field<TbTreeSelect<string, string>>(builder, "Tree select", ("Items", Towns),
            ("ItemText", (Func<string, string>)(town => town)));
        Field<TbMultiTreeSelect<string, string>>(builder, "Multi tree select", ("Items", Towns),
            ("ItemText", (Func<string, string>)(town => town)));
    };

    private static void Field<TComponent>(RenderTreeBuilder builder, string label,
        params (string Name, object Value)[] more)
        where TComponent : IComponent => Component<TComponent>(builder, [("Label", label), .. more]);

    private static void Component<TComponent>(RenderTreeBuilder builder, params (string Name, object Value)[] more)
        where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(0);
        foreach (var (name, value) in more)
        {
            builder.AddAttribute(1, name, value);
        }

        builder.CloseComponent();
    }

    private static RenderFragment Text(string text) => builder => builder.AddContent(0, text);

    private static RenderFragment Tab(string text) => builder =>
    {
        builder.OpenComponent<TbTab>(0);
        builder.AddAttribute(1, nameof(TbTab.Text), text);
        builder.AddAttribute(2, nameof(TbTab.ChildContent), Text($"{text} panel"));
        builder.CloseComponent();
    };
}
