using Trailblazor.Docs.Examples;

namespace Trailblazor.Tests.Docs;

public class ApiDocsTests
{
    public static TheoryData<string> Types => new(ExampleCatalog.All.SelectMany(example => example.Api)
        .Concat(GuideCatalog.All.SelectMany(guide => guide.Api)).Distinct()
        .Select(type => type.AssemblyQualifiedName!));

    public static TheoryData<string> Enums => new(Types.Select(row => row.Data)
        .Where(type => Type.GetType(type)!.IsEnum));

    [Fact]
    public void Describe_ShouldListAnInterfacesPropertiesEventsAndIndexers_WhenGivenAnInterface()
    {
        var theme = ApiDocs.Describe(typeof(IThemeService)).Members;
        var localizer = ApiDocs.Describe(typeof(ITbLocalizer)).Members;

        Assert.Equal(["Mode { get; }", "Palette { get; }", "Density { get; }", "IsDark { get; }", "event Changed",
            "LoadAsync()", "SetModeAsync(ThemeMode mode)", "SetPaletteAsync(Palette palette)",
            "SetDensityAsync(Density density)"],
            theme.Select(member => member.Name));
        Assert.Equal(["this[string key] { get; }", "Plural(string key, int count)"],
            localizer.Select(member => member.Name));
        Assert.All(theme.Concat(localizer), member => Assert.NotEmpty(member.Description));
    }

    [Fact]
    public void Describe_ShouldListAHandlesPropertiesAndGenericMethods_WhenGivenATypeWithoutAConstructor()
    {
        var reference = ApiDocs.Describe(typeof(DialogReference<>)).Members;
        var dialogs = ApiDocs.Describe(typeof(IDialogService)).Members;

        Assert.Equal(["Title { get; set; }", "Options { get; }", "HasWindow { get; }", "Modal { get; set; }",
            "Size { get; set; }", "Width { get; set; }", "Position { get; set; }", "WindowState { get; set; }",
            "ShowHeader { get; set; }", "CloseButton { get; set; }", "Minimizable { get; set; }",
            "Maximizable { get; set; }", "Draggable { get; set; }", "Resizable { get; set; }", "Busy { get; set; }",
            "ContentType { get; }",
            "Parameters { get; }", "IsClosing { get; }", "Result { get; }", "event WindowStateChanged",
            "CancelAsync()", "ConfirmAsync()", "CloseAsync(TResult value)",
            "Update<TDialog>(Action<DialogParameters<TDialog>> parameters)"],
            reference.Select(member => member.Name));
        Assert.Contains(dialogs, member => member.Name.StartsWith("Show<TDialog, TResult>(string? title = null,",
            StringComparison.Ordinal));
        Assert.All(reference.Concat(dialogs), member => Assert.NotEmpty(member.Description));
    }

    [Fact]
    public void Describe_ShouldMarkAnOutParameterAndKeepItsNullability_WhenGivenAMethodWithOne()
    {
        var layout = ApiDocs.Describe(typeof(DockLayout)).Members;

        var parse = Assert.Single(layout, member => member.ShortName == "TryParse");
        Assert.Equal("TryParse(string? json, out DockLayout? layout)", parse.Name);
        Assert.NotEmpty(parse.Description);
    }

    [Theory, MemberData(nameof(Types))]
    public void Describe_ShouldGiveEveryMemberADescription_WhenGivenATypeTheDocsTable(string type)
    {
        var api = ApiDocs.Describe(Type.GetType(type)!);

        Assert.All(api.Members, member => Assert.NotEmpty(member.Description));
    }

    // A code editor shows the summary without the table's Default column.
    [Theory, MemberData(nameof(Types))]
    public void Describe_ShouldSayWhatIsOnByDefault_WhenGivenATypeTheDocsTable(string type)
    {
        var on = ApiDocs.Describe(Type.GetType(type)!).Members
            .Where(member => member is { Type: "bool", Default: "true" });

        Assert.All(on, member => Assert.Matches("(?i)(on|true) by default|defaults to true", member.Description));
    }

    [Theory, MemberData(nameof(Types))]
    public void Describe_ShouldGiveTheTypeASummary_WhenGivenATypeTheDocsTable(string type)
    {
        var api = ApiDocs.Describe(Type.GetType(type)!);

        Assert.NotEmpty(api.Summary);
    }

    [Fact]
    public void Describe_ShouldListAParameterWithItsTypeDefaultAndDescription_WhenGivenAComponent()
    {
        var variant = ApiDocs.Describe(typeof(TbButton)).Members.Single(member => member.Name == "Variant");

        Assert.Equal(("Variant", "Variant.Filled"), (variant.Type, variant.Default));
        Assert.StartsWith("How strongly the button is drawn", variant.Description);
    }

    [Fact]
    public void Describe_ShouldShowTypeParametersAndInheritedParameters_WhenGivenAGenericField()
    {
        var api = ApiDocs.Describe(typeof(TbSelect<>));

        Assert.Equal("TbSelect<TValue>", api.Name);
        Assert.Equal("Value", api.Members[0].Name);
        Assert.Contains(api.Members, member => member is { Name: "Value", Type: "TValue?" });
        Assert.Contains(api.Members, member => member is { Name: "Label", Type: "string?" });
        Assert.DoesNotContain(api.Members, member => member.Name is "Class" or "Style");
    }

    // Each as its declaration writes it: NullabilityInfo would put a ? on every TValue.
    [Theory]
    [InlineData(typeof(TbAutocomplete<>), "Items", "IEnumerable<TValue>?")]
    [InlineData(typeof(TbAutocomplete<>), "ItemTemplate", "RenderFragment<TValue>?")]
    [InlineData(typeof(TbAutocomplete<>), "Validation", "Func<TValue?, IEnumerable<string>>?")]
    [InlineData(typeof(TbAutocomplete<>), "ValueChanged", "EventCallback<TValue>")]
    [InlineData(typeof(TbTreeView<,>), "KeySelector", "Func<TItem, TKey>?")]
    [InlineData(typeof(TbMultiSelect<>), "Value", "IReadOnlyList<TItem>?")]
    [InlineData(typeof(TbTextField<>), "MaskTokens", "IReadOnlyDictionary<char, MaskToken>?")]
    [InlineData(typeof(TbNumberField<>), "Min", "decimal?")]
    public void Describe_ShouldMarkOnlyWhatTheDeclarationMarks_WhenATypeHasATypeParameter(Type type, string name,
        string expected) =>
        Assert.Equal(expected, ApiDocs.Describe(type).Members.Single(member => member.Name == name).Type);

    [Fact]
    public void Describe_ShouldMarkTheRightParts_WhenANullableValueTypeOrAnIndexerComesFirst()
    {
        var members = ApiDocs.Describe(typeof(IMarked)).Members;

        Assert.Equal("Func<int?, string, string?>", members.Single(member => member.ShortName == "Read").Type);
        Assert.Equal("this[string key] { get; }", members.Single(member => member.ShortName == "this").Name);
    }

    [Fact]
    public void Describe_ShouldMarkARequiredParameter_WhenTheComponentRequiresIt()
    {
        var label = ApiDocs.Describe(typeof(TbChipGroup)).Members.Single(member => member.Name == "AriaLabel");

        Assert.True(label.Required);
    }

    [Fact]
    public void Describe_ShouldListTheSettableProperties_WhenGivenAnOptionsType()
    {
        var api = ApiDocs.Describe(typeof(DialogOptions));

        Assert.Contains(api.Members, member => member is { Name: "Modal", Type: "bool", Default: "true" });
        Assert.Contains(api.Members, member => member is { Name: "DismissOnEscape", Type: "bool?", Default: "" });
    }

    [Fact]
    public void Describe_ShouldListReadOnlyPropertiesAndMethods_WhenGivenATypeWithAPublicConstructor()
    {
        var controller = ApiDocs.Describe(typeof(Trailblazor.PdfViewer.PdfViewerController));
        var query = ApiDocs.Describe(typeof(QueryGroup)).Members.Select(member => member.ShortName);
        var state = ApiDocs.Describe(typeof(GridState)).Members.Select(member => member.ShortName);

        Assert.Contains(controller.Members, member => member is { Name: "PageCount { get; }", Default: "" });
        Assert.Contains(controller.Members, member => member.ShortName == "CopyDocumentToAsync");
        Assert.Equal(["Read-only properties", "Events", "Methods"],
            controller.Groups.Select(group => group.Name).Where(name => name != "Properties"));
        Assert.Contains("ToExpression", query);
        Assert.Contains("ToODataFilter", query);
        Assert.Contains("ToQueryParameters", state);
        Assert.DoesNotContain(controller.Members, member => member.ShortName is "GetHashCode" or "GetType");
    }

    [Fact]
    public void Describe_ShouldListEachMethodWithItsSignatureAndDescription_WhenGivenAServiceInterface()
    {
        var api = ApiDocs.Describe(typeof(IBrowserService));

        Assert.Equal(["Methods"], api.Groups.Select(group => group.Name));
        Assert.NotEmpty(api.Summary);
        Assert.All(api.Members, member => Assert.NotEmpty(member.Description));
        Assert.Contains(api.Members, member => member is
        {
            Name: "SaveAsync(Stream content, string fileName, string? contentType = null)", Type: "Task<bool>",
        });
        Assert.Contains(api.Members, member => member is { Name: "PickColorAsync()", Type: "Task<string?>" });
        Assert.Contains(api.Members, member => member.Name == "ScrollIntoViewAsync(ElementReference element, "
            + "ScrollAlignment alignment = ScrollAlignment.Nearest, bool smooth = false)");
        Assert.Contains(api.Members, member => member is
        {
            Name: "ObserveViewportAsync(Func<Viewport, Task> onChange)", Type: "Task<IAsyncDisposable>",
        });
    }

    [Fact]
    public void Describe_ShouldListPublicMethodsButNotThoseEveryComponentHas_WhenGivenAComponent()
    {
        var grid = ApiDocs.Describe(typeof(TbDataGrid<>)).Groups.Single(group => group.Name == "Methods").Members;
        var button = ApiDocs.Describe(typeof(TbButton)).Groups.Single(group => group.Name == "Methods").Members;

        Assert.Contains(grid, member => member is { Name: "RefreshAsync()", Type: "Task" });
        Assert.Contains(grid, member => member is { Name: "RenderRows()", Type: "void" });
        Assert.Contains(grid, member => member.Name.StartsWith("ScrollToAsync(", StringComparison.Ordinal)
            && member.Id == "tbdatagrid-scrolltoasync");
        Assert.Contains(button, member => member.Name.StartsWith("FocusAsync(", StringComparison.Ordinal));
        Assert.DoesNotContain(grid.Concat(button),
            member => member.Name.StartsWith("SetParametersAsync", StringComparison.Ordinal)
                || member.Name.StartsWith("Dispose", StringComparison.Ordinal));
    }

    [Fact]
    public void Describe_ShouldGroupValuesContentEventsAndMethods_WhenGivenAComponent()
    {
        var groups = ApiDocs.Describe(typeof(TbButton)).Groups;

        Assert.Equal(["Parameters", "Content", "Events", "Methods"], groups.Select(group => group.Name));
        Assert.Equal([true, false, false, false], groups.Select(group => group.Defaults));
        Assert.Contains(groups[1].Members, member => member.Name == "ChildContent");
        Assert.Contains(groups[2].Members,
            member => member is { Name: "OnClick", Type: "EventCallback<MouseEventArgs>" });
        Assert.DoesNotContain(groups[0].Members,
            member => member.Type.StartsWith("EventCallback", StringComparison.Ordinal)
                || member.Type.StartsWith("RenderFragment", StringComparison.Ordinal));
        Assert.Contains(ApiDocs.Describe(typeof(TbChip)).Groups.Single(group => group.Name == "Events").Members,
            member => member is { Name: "OnRemove", Type: "EventCallback" });
    }

    [Fact]
    public void Describe_ShouldListPropertiesThatArentParameters_WhenAComponentHasThem()
    {
        var groups = ApiDocs.Describe(typeof(TbDockManager)).Groups;

        var properties = groups.Single(group => group.Name == "Properties");
        Assert.Equal(["Parameters", "Content", "Events", "Properties", "Methods"], groups.Select(group => group.Name));
        Assert.Contains(properties.Members, member => member is { Name: "PoppedOut { get; }",
            Type: "IReadOnlyList<string>" } && member.Description.Length > 0);
        Assert.Contains(properties.Members, member => member.Name == "LayoutToSave { get; }");
        Assert.DoesNotContain(ApiDocs.Describe(typeof(TbButton)).Groups, group => group.Name == "Properties");
    }

    [Fact]
    public void Describe_ShouldListEnumValuesAndMarkTheDefault_WhenAParameterIsAnEnum()
    {
        var variant = ApiDocs.Describe(typeof(TbButton)).Members.Single(member => member.Name == "Variant");

        Assert.Equal(Enum.GetNames<Variant>(), variant.Values.Select(value => value.Name));
        Assert.Equal(["Filled"], variant.Values.Where(value => value.Default).Select(value => value.Name));
        Assert.Empty(ApiDocs.Describe(typeof(TbButton)).Members.Single(member => member.Name == "Disabled").Values);
    }

    [Theory, MemberData(nameof(Enums))]
    public void Describe_ShouldListEveryValue_WhenGivenAnEnumTheDocsTable(string type)
    {
        var values = Assert.Single(ApiDocs.Describe(Type.GetType(type)!).Groups);

        Assert.Equal("Values", values.Name);
        Assert.Equal(Enum.GetNames(Type.GetType(type)!).Order(), values.Members.Select(value => value.Name).Order());
    }

    [Fact]
    public void Describe_ShouldGiveAnEnumsNumbers_WhenTheyAreNotJustCounted()
    {
        var rotation = Assert.Single(ApiDocs.Describe(typeof(Trailblazor.PdfViewer.PageRotation)).Groups);
        var variant = Assert.Single(ApiDocs.Describe(typeof(Variant)).Groups);

        Assert.Equal("Number", rotation.TypeHeading);
        Assert.Equal(["0", "90", "180", "270"], rotation.Members.Select(value => value.Type));
        Assert.Null(variant.TypeHeading);
    }

    [Theory, MemberData(nameof(Types))]
    public void Describe_ShouldShowEveryDefaultThatHasText_WhenGivenATypeTheDocsTable(string type)
    {
        var groups = ApiDocs.Describe(Type.GetType(type)!).Groups;

        Assert.All(groups.SelectMany(group => group.Members), member => Assert.DoesNotMatch(@"= [,)]", member.Name));
        Assert.All(groups.Where(group => group.Defaults).SelectMany(group => group.Members), member =>
        {
            var value = Type.GetType(type)!.GetProperties().First(property => property.Name == member.ShortName)
                .PropertyType;
            if (value.IsPrimitive || value.IsEnum || value == typeof(TimeOnly) || value == typeof(TimeSpan))
            {
                Assert.NotEmpty(member.Default);
            }
        });
    }

    [Fact]
    public void Describe_ShouldShowTheDefault_WhenItIsALongAStructATimeFlagsOrAList()
    {
        var controller = ApiDocs.Describe(typeof(Trailblazor.PdfViewer.PdfViewerController)).Members;
        var scheduler = ApiDocs.Describe(typeof(TbScheduler<>)).Members;
        var editor = ApiDocs.Describe(typeof(TbRichTextEditor)).Members;

        Assert.Contains(controller, member => member.Name == "CopyDocumentToAsync(Stream destination, "
            + "long maximumSize = 1073741824, CancellationToken cancellationToken = default)");
        Assert.Contains(scheduler, member => member is { Name: "WorkDayStart", Default: "08:00" });
        Assert.Contains(editor, member => member is { Name: "Blocks" } && member.Default.StartsWith(
            "RichTextBlocks.Headings | RichTextBlocks.Quotes |", StringComparison.Ordinal));
        Assert.Contains(editor, member => member is { Name: "ImageSchemes", Default: "[\"https\", \"http\"]" });
    }

    [Theory, MemberData(nameof(Types))]
    public void Describe_ShouldGiveEveryMemberItsOwnAnchorUnderTheType_WhenGivenATypeTheDocsTable(string type)
    {
        var api = ApiDocs.Describe(Type.GetType(type)!);

        Assert.All(api.Members, member => Assert.StartsWith($"{api.Id}-", member.Id));
        Assert.Equal(api.Members.Count, api.Members.Select(member => member.Id).Distinct().Count());
    }

    [Fact]
    public void Describe_ShouldListWhatADerivedClassUses_WhenGivenAnAbstractBase()
    {
        var content = ApiDocs.Describe(typeof(TbDialogContent<>));

        var derived = Assert.Single(content.Groups, group => group.Name == "For derived classes").Members;
        Assert.Equal(["Dialog", "DefaultTitle", "OnDismissAsync"], derived.Select(member => member.ShortName));
        Assert.All(derived, member => Assert.NotEmpty(member.Description));
    }

    [Fact]
    public void Describe_ShouldLeaveOutTheOverridesOfBlazorsMethods_WhenGivenTheFieldBase()
    {
        var field = ApiDocs.Describe(typeof(TbFieldBase<>));

        var derived = Assert.Single(field.Groups, group => group.Name == "For derived classes").Members;
        Assert.Equal(["InputId", "ControlAttributes", "InputName", "InputDescribedBy", "ShowsInvalid", "IsRequired",
            "RequiredDescription", "DescribedWithRequired", "SetValueAsync", "CommitEdit", "Layout"],
            derived.Select(member => member.ShortName));
        Assert.All(derived, member => Assert.NotEmpty(member.Description));
    }

    [Fact]
    public void Describe_ShouldLinkACrossReference_WhenItsTargetHasATable()
    {
        var items = ApiDocs.Describe(typeof(TbDataGrid<>)).Members.Single(member => member.Name == "Items");

        Assert.Contains("[TbDataGrid.RefreshAsync](components/data-grid/api#tbdatagrid-refreshasync)",
            items.Description);
    }

    [Fact]
    public void Describe_ShouldNameAndLinkABaseMemberByTheTableThatHoldsIt_WhenTheBaseHasNoTable()
    {
        var summary = ApiDocs.Describe(typeof(GridState)).Summary;

        Assert.Contains("[TbColumn.FilterBy](components/data-grid/api#tbcolumn-filterby)", summary);
    }

    [Fact]
    public void Describe_ShouldUseTheSeeElementsOwnText_WhenTheCrefHasText()
    {
        var summary = ApiDocs.Describe(typeof(TbColumnGroup<>)).Summary;

        Assert.Contains("[columns](components/data-grid/api#tbcolumn)", summary);
    }

    [Fact]
    public void Describe_ShouldListRequiredParametersFirst_WhenAComponentInheritsOthers()
    {
        var parameters = ApiDocs.Describe(typeof(TbColumn<,>)).Groups.Single(group => group.Name == "Parameters");

        Assert.Equal("Field", parameters.Members[0].ShortName);
        Assert.True(parameters.Members[0].Required);
    }

    [Fact]
    public void Describe_ShouldLinkToTheOverloadsOwnRow_WhenOverloadsDifferOnlyInTypeParameters()
    {
        var members = ApiDocs.Describe(typeof(IDialogService)).Members;
        var show = members.Single(member => member.Name.StartsWith("Show<TDialog>(", StringComparison.Ordinal));

        Assert.Equal("idialogservice-show-1", show.Id);
        Assert.Contains("(components/dialog/api#idialogservice-show-2)", show.Description);
    }

    [Fact]
    public void Describe_ShouldLinkACrossReferenceToAGuide_WhenItsTargetIsTabledThere()
    {
        var check = ApiDocs.Describe(typeof(IBrowserService)).Members
            .Single(member => member.ShortName == "CanPickColorAsync");

        Assert.Contains("[IBrowserService.PickColorAsync](guides/browser#ibrowserservice-pickcolorasync)",
            check.Description);
    }

    [Fact]
    public void Describe_ShouldWriteACrossReferenceAsItsShortName_WhenASummaryHasOne()
    {
        var size = ApiDocs.Describe(typeof(DialogOptions)).Members.Single(member => member.Name == "Size");

        Assert.Contains("DialogSize.Medium", size.Description);
    }

    // Most of it is nullable, so the compiler stores that for the type and marks only what differs.
    private interface IMarked
    {
        Func<int?, string, string?> Read { get; }

        string? First { get; }

        string? Second { get; }

        string? this[string key] { get; }
    }
}
