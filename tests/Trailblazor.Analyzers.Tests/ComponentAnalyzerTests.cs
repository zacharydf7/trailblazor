using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.CodeAnalysis;
using static Trailblazor.Analyzers.Tests.Analysis;

namespace Trailblazor.Analyzers.Tests;

public class ComponentAnalyzerTests
{
    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNoAccessibleName_WhenAnIconButtonsAriaLabelIsBlank()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbIconButton>(0);
            __builder.AddComponentParameter(1, nameof(TbIconButton.Icon), default(Icon));
            __builder.AddComponentParameter(2, nameof(TbIconButton.AriaLabel), " ");
            __builder.CloseComponent();
            """);

        Assert.Equal(["TB001"], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldLeaveTheNameToRunTime_WhenItIsNotALiteral()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbIconButton>(0);
            __builder.AddComponentParameter(1, nameof(TbIconButton.Icon), default(Icon));
            __builder.AddComponentParameter(2, nameof(TbIconButton.AriaLabel), _name);
            __builder.CloseComponent();
            """, "private string _name = \"\";");

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldLeaveAMissingNameToRazor_WhenTheParameterIsEditorRequired()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbIconButton>(0);
            __builder.AddComponentParameter(1, nameof(TbIconButton.Icon), default(Icon));
            __builder.CloseComponent();
            """);

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNoAccessibleName_WhenAnIconMenuHasNoAriaLabelOrTrigger()
    {
        var diagnostics = await RunAsync("""
            __builder.OpenComponent<TbMenu>(0);
            __builder.AddComponentParameter(1, nameof(TbMenu.Icon), default(Icon));
            __builder.CloseComponent();
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB001", diagnostic.Id);
        Assert.Equal("TbMenu has no accessible name. Set AriaLabel or Trigger.", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("TbMenu", "Icon", "Label", "")]
    [InlineData("TbPopover", "Icon", "Label", "")]
    [InlineData("TbPopconfirm", "Icon", "Label", "")]
    [InlineData("TbPopconfirm", "Icon", "", "TbPopconfirm has no accessible name. Set AriaLabel or Trigger.")]
    [InlineData("TbMenu", "Icon", "AriaLabel", "")]
    [InlineData("TbPopover", "", "AriaLabel", "TbPopover has no accessible name. Set Label or Trigger.")]
    [InlineData("TbPopover", "", "Label", "")]
    [InlineData("TbPopconfirm", "", "", "TbPopconfirm has no accessible name. Set Label or Trigger.")]
    [InlineData("TbPopconfirm", "Icon", "AriaLabel", "")]
    [InlineData("TbToolbarButton", "", "AriaLabel", "TbToolbarButton has no accessible name. Set Label.")]
    [InlineData("TbToolbarButton", "Icon", "Label", "TbToolbarButton has no accessible name. Set AriaLabel.")]
    public async Task ComponentAnalyzer_ShouldAskForTheNameItsButtonUses_WhenAnIconIsOrIsntSet(string component,
        string icon, string name, string expected)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<{{component}}>(0);
            {{(icon == "" ? "" : "__builder.AddComponentParameter(1, \"Icon\", (Icon?)default(Icon));")}}
            {{(name == "" ? "" : $"__builder.AddComponentParameter(2, \"{name}\", \"Trail\");")}}
            __builder.CloseComponent();
            """);

        Assert.Equal(expected == "" ? [] : [expected], diagnostics.Select(diagnostic => diagnostic.GetMessage()));
    }

    [Theory]
    [InlineData("Anchor", "Title", "")]
    [InlineData("AnchorPoint", "PanelLabelledBy", "")]
    [InlineData("AnchorPoint", "", "TbPopover has no accessible name. Set Title or PanelLabelledBy.")]
    [InlineData("Anchor", "Label", "")]
    public async Task ComponentAnalyzer_ShouldAskForThePanelsName_WhenAPopoverHasAnAnchorAndNoTrigger(string anchor,
        string name, string expected)
    {
        var value = anchor == "Anchor" ? "default(ElementReference)" : "new ViewportPoint(10, 20)";
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<TbPopover>(0);
            __builder.AddComponentParameter(1, "{{anchor}}", {{value}});
            {{(name == "" ? "" : $"__builder.AddComponentParameter(2, \"{name}\", \"Trail\");")}}
            __builder.CloseComponent();
            """);

        Assert.Equal(expected == "" ? [] : [expected], diagnostics.Select(diagnostic => diagnostic.GetMessage()));
    }

    [Theory]
    [InlineData("Label", "")]
    [InlineData("AriaLabel", "")]
    [InlineData("", "TbToggleGroup has no accessible name. Set Label or AriaLabel.")]
    public async Task ComponentAnalyzer_ShouldReportAToggleGroupOnlyWithoutEitherName_WhenGivenOneOrNone(string name,
        string expected)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<TbToggleGroup<string>>(0);
            {{(name == "" ? "" : $"__builder.AddComponentParameter(1, \"{name}\", \"Map view\");")}}
            __builder.CloseComponent();
            """);

        Assert.Equal(expected == "" ? [] : [expected], diagnostics.Select(diagnostic => diagnostic.GetMessage()));
    }

    [Theory]
    [InlineData("_compact ? default(Icon) : null")]
    [InlineData("_icon")]
    public async Task ComponentAnalyzer_ShouldTakeEitherName_WhenTheIconMayBeNullAsThePageRuns(string icon)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbMenu>(0);
            __builder.AddComponentParameter(1, "Icon", {{icon}});
            __builder.AddComponentParameter(2, "Label", "Trail");
            __builder.CloseComponent();
            """, "private bool _compact; private Icon? _icon;");

        Assert.Empty(ids);
    }

    [Theory]
    [InlineData("TbCarousel", "AriaLabel")]
    [InlineData("TbVirtualList<string>", "AriaLabel")]
    [InlineData("TbFab", "Label")]
    [InlineData("TbSpeedDial", "Label")]
    [InlineData("TbStep", "Title")]
    [InlineData("TbAvatar", "Name")]
    public async Task ComponentAnalyzer_ShouldReportNoAccessibleName_WhenTheNameItThrowsWithoutIsBlank(
        string component, string name)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<{{component}}>(0);
            __builder.AddComponentParameter(1, "{{name}}", " ");
            __builder.CloseComponent();
            """);

        Assert.Equal(["TB001"], ids);
    }

    [Theory]
    [InlineData("true", "")]
    [InlineData("_decorative", "")]
    [InlineData("false", "TB001")]
    public async Task ComponentAnalyzer_ShouldNameAnAvatarOnlyWhenItIsntDecorative_WhenItHasNoName(string decorative,
        string expected)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbAvatar>(0);
            __builder.AddComponentParameter(1, "Decorative", {{decorative}});
            __builder.CloseComponent();
            """, "private bool _decorative;");

        Assert.Equal(expected == "" ? [] : [expected], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAMenuHasATrigger()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbMenu>(0);
            __builder.AddComponentParameter(1, nameof(TbMenu.Trigger),
                (RenderFragment<MenuTrigger>)(trigger => _ => { }));
            __builder.CloseComponent();
            """);

        Assert.Empty(ids);
    }

    [Theory]
    [InlineData(nameof(TbTreeView<string, string>.AriaLabel))]
    [InlineData("aria-labelledby")]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenATreeIsGivenAName(string name)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbTreeView<string, string>>(0);
            __builder.AddComponentParameter(1, "{{name}}", "Trails");
            __builder.CloseComponent();
            """);

        Assert.Empty(ids);
    }

    // The tree's own aria-label, from AriaLabel, replaces one written on the component.
    [Theory]
    [InlineData(nameof(TbTreeView<string, string>.Items), "new[] { \"North\" }")]
    [InlineData("aria-label", "\"Trails\"")]
    public async Task ComponentAnalyzer_ShouldReportNoAccessibleName_WhenATreeHasNoNameItUses(string name, string value)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbTreeView<string, string>>(0);
            __builder.AddComponentParameter(1, "{{name}}", {{value}});
            __builder.CloseComponent();
            """);

        Assert.Equal(["TB001"], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAttributesAreSplatted()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbTreeView<string, int>>(0);
            __builder.AddMultipleAttributes(1, _attributes);
            __builder.CloseComponent();
            """, "private Dictionary<string, object> _attributes = new();");

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReadTheMarkupsValue_WhenAGenericComponentIsBuiltByATypeInferenceHelper()
    {
        var ids = await IdsAsync("""
            TypeInference.CreateTbTreeView_0<string, string>(__builder, 0, 1, "");
            """, """
            private static class TypeInference
            {
                public static void CreateTbTreeView_0<TItem, TKey>(RenderTreeBuilder __builder, int seq, int __seq0,
                    string __arg0) where TKey : notnull
                {
                    __builder.OpenComponent<TbTreeView<TItem, TKey>>(seq);
                    __builder.AddComponentParameter(__seq0, nameof(TbTreeView<TItem, TKey>.AriaLabel), __arg0);
                    __builder.CloseComponent();
                }
            }
            """);

        Assert.Equal(["TB001"], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldPointAtTheMarkup_WhenRazorMapsTheParameterName()
    {
        var diagnostics = await RunAsync("""
            __builder.OpenComponent<TbIconButton>(0);
            __builder.AddComponentParameter(1, nameof(TbIconButton.
            #line (4,15)-(4,24) "Page.razor"
            AriaLabel
            #line default
            #line hidden
            ), "");
            __builder.CloseComponent();
            """);

        var span = Assert.Single(diagnostics).Location.GetMappedLineSpan();
        Assert.Equal(("Page.razor", 3, 14), (span.Path, span.StartLinePosition.Line, span.StartLinePosition.Character));
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNoDialogTitle_WhenATbDialogsTitleIsBlank()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbDialog>(0);
            __builder.AddComponentParameter(1, nameof(TbDialog.Title), "");
            __builder.CloseComponent();
            """);

        Assert.Equal(["TB002"], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNoDialogTitle_WhenTheDialogServiceIsGivenABlankTitle()
    {
        var ids = await IdsAsync("", """
            [Inject]
            private IDialogService Dialogs { get; set; } = default!;

            private Task<bool> DeleteAsync() => Dialogs.ConfirmAsync("", "Delete the trail?");
            """);

        Assert.Equal(["TB002"], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNoDialogTitle_WhenADialogWithoutADefaultTitleIsOpenedWithoutOne()
    {
        var ids = await IdsAsync("", """
            [Inject]
            private IDialogService Dialogs { get; set; } = default!;

            private Task<bool> ShowAsync() => Dialogs.ShowAsync<NoticeDialog>();

            private sealed class NoticeDialog : TbDialogContent;
            """);

        Assert.Equal(["TB002"], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenTheDialogsContentOverridesDefaultTitle()
    {
        var ids = await IdsAsync("", """
            [Inject]
            private IDialogService Dialogs { get; set; } = default!;

            private Task<bool> ShowAsync() => Dialogs.ShowAsync<NoticeDialog>();

            private sealed class NoticeDialog : TbDialogContent
            {
                protected override string DefaultTitle => "Trail notice";
            }
            """);

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenTheDialogTypeIsATypeParameter()
    {
        var ids = await IdsAsync("", """
            [Inject]
            private IDialogService Dialogs { get; set; } = default!;

            private Task<bool> ShowAsync<TNotice>() where TNotice : TbDialogContent => Dialogs.ShowAsync<TNotice>();
            """);

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportValueWithoutValueChanged_WhenAnInputIsGivenOnlyAValue()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbTextField<string>>(0);
            __builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), "Trail");
            __builder.AddComponentParameter(2, nameof(TbTextField<string>.Value), "Pine Hollow");
            __builder.CloseComponent();
            """);

        Assert.Equal(["TB003"], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAnInputsValueIsBound()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbTextField<string>>(0);
            __builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), "Trail");
            __builder.AddComponentParameter(2, nameof(TbTextField<string>.Value), _trail);
            __builder.AddComponentParameter(3, nameof(TbTextField<string>.ValueChanged),
                EventCallback.Factory.Create<string>(this, value => _trail = value));
            __builder.CloseComponent();
            """, "private string _trail = \"\";");

        Assert.Empty(ids);
    }

    [Theory]
    [InlineData("ReadOnly", "true")]
    [InlineData("Disabled", "_locked")]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAnInputWithOnlyAValueCantBeChanged(string name,
        string value)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbTextField<string>>(0);
            __builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), "Trail");
            __builder.AddComponentParameter(2, nameof(TbTextField<string>.Value), "Pine Hollow");
            __builder.AddComponentParameter(3, "{{name}}", {{value}});
            __builder.CloseComponent();
            """, "private bool _locked = true;");

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportValueWithoutValueChanged_WhenDisabledIsFalse()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbCheckbox<bool>>(0);
            __builder.AddComponentParameter(1, nameof(TbCheckbox<bool>.Label), "Share");
            __builder.AddComponentParameter(2, nameof(TbCheckbox<bool>.Value), true);
            __builder.AddComponentParameter(3, nameof(TbCheckbox<bool>.Disabled), false);
            __builder.CloseComponent();
            """);

        Assert.Equal(["TB003"], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportValueWithoutValueChanged_WhenReadOnlyIsNotTheInputsParameter()
    {
        var diagnostics = await RunAsync("""
            __builder.OpenComponent<TbMenuRadioGroup<string>>(0);
            __builder.AddComponentParameter(1, nameof(TbMenuRadioGroup<string>.Label), "Sort by");
            __builder.AddComponentParameter(2, nameof(TbMenuRadioGroup<string>.Value), "name");
            __builder.AddComponentParameter(3, "ReadOnly", true);
            __builder.CloseComponent();
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB003", diagnostic.Id);
        Assert.EndsWith("Use @bind-Value or handle ValueChanged.", diagnostic.GetMessage());
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAComponentOutsideTrailblazorIsGivenOnlyAValue()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<Rating>(0);
            __builder.AddComponentParameter(1, nameof(Rating.Value), 3);
            __builder.CloseComponent();
            """, """
            public class Rating : ComponentBase
            {
                [Parameter]
                public int Value { get; set; }

                [Parameter]
                public EventCallback<int> ValueChanged { get; set; }
            }
            """);

        Assert.Empty(ids);
    }

    // An aria attribute written on a field goes on its wrapper, not its input.
    [Theory]
    [InlineData("""
        __builder.AddComponentParameter(1, nameof(TbTextField<string>.HelperText), "Where you start.");
        """)]
    [InlineData("""
        __builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), "");
        """)]
    [InlineData("""
        __builder.AddComponentParameter(1, "aria-labelledby", "trailhead-label");
        """)]
    public async Task ComponentAnalyzer_ShouldReportNoFieldLabel_WhenAFieldHasNoLabel(string parameters)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbTextField<string>>(0);
            {{parameters}}
            __builder.CloseComponent();
            """);

        Assert.Equal(["TB004"], ids);
    }

    [Theory]
    [InlineData("AriaLabel", "\"Trailhead\"")]
    [InlineData("InputAttributes", "new Dictionary<string, object> { [\"aria-label\"] = \"Trailhead\" }")]
    [InlineData("id", "\"trailhead\"")]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAFieldIsNamedAnotherWay(string name, string value)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbTextField<string>>(0);
            __builder.AddComponentParameter(1, "{{name}}", {{value}});
            __builder.CloseComponent();
            """);

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNoFieldLabel_WhenAnAppsOwnFieldHasNoLabel()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<ColorField>(0);
            __builder.CloseComponent();
            """, """
            public class ColorField : TbFieldBase<string>
            {
                public override ValueTask FocusAsync(bool preventScroll = false) => ValueTask.CompletedTask;
            }
            """);

        Assert.Equal(["TB004"], ids);
    }

    [Theory]
    [InlineData("TbSelect<string>")]
    [InlineData("TbMultiSlider<int>")]
    public async Task ComponentAnalyzer_ShouldReportNoFieldLabel_WhenAFieldWithNoOneInputIsGivenOnlyAnId(string field)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<{{field}}>(0);
            __builder.AddComponentParameter(1, "id", "size");
            __builder.CloseComponent();
            """);

        Assert.Equal(["TB004"], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenARadioGroupIsNamedByAnotherElement()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbRadioGroup<string>>(0);
            __builder.AddComponentParameter(1, nameof(TbRadioGroup<string>.Value), _speed);
            __builder.AddComponentParameter(2, nameof(TbRadioGroup<string>.ValueChanged),
                EventCallback.Factory.Create<string>(this, value => _speed = value));
            __builder.AddComponentParameter(3, "aria-labelledby", "speed-label");
            __builder.CloseComponent();
            """, "private string _speed = \"standard\";");

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenACheckboxIsNamedByItsContent()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbCheckbox<bool>>(0);
            __builder.AddComponentParameter(1, nameof(TbCheckbox<bool>.Value), _share);
            __builder.AddComponentParameter(2, nameof(TbCheckbox<bool>.ValueChanged),
                EventCallback.Factory.Create<bool>(this, value => _share = value));
            __builder.AddAttribute(3, "ChildContent", (RenderFragment)(content => content.AddContent(4, "Share")));
            __builder.CloseComponent();
            """, "private bool _share;");

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportTypeParameterAsAttribute_WhenAGenericComponentIsGivenT()
    {
        var diagnostics = await RunAsync("""
            __builder.OpenComponent<TbCheckbox<bool>>(0);
            __builder.AddComponentParameter(1, nameof(TbCheckbox<bool>.Label), "Agree");
            __builder.AddComponentParameter(2, "T", "bool");
            __builder.CloseComponent();
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB005", diagnostic.Id);
        Assert.Equal("TbCheckbox has no T parameter, so T doesn't set its type. To set the type, write "
            + "TValue=\"bool\".", diagnostic.GetMessage());
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldNameEachTypeParameter_WhenAComponentHasSeveral()
    {
        var diagnostics = await RunAsync("""
            __builder.OpenComponent<TbTreeView<string, string>>(0);
            __builder.AddComponentParameter(1, nameof(TbTreeView<string, string>.AriaLabel), "Trails");
            __builder.AddComponentParameter(2, "TId", "int");
            __builder.CloseComponent();
            """);

        Assert.EndsWith("write TItem=\"int\" or TKey=\"int\".", Assert.Single(diagnostics).GetMessage());
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAGenericComponentOutsideTrailblazorIsGivenT()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<Badge<int>>(0);
            __builder.AddComponentParameter(1, "T", "int");
            __builder.CloseComponent();
            """, """
            public class Badge<TValue> : ComponentBase
            {
                [Parameter(CaptureUnmatchedValues = true)]
                public Dictionary<string, object>? Attributes { get; set; }
            }
            """);

        Assert.Empty(ids);
    }

    [Theory]
    [InlineData("TItem")]
    [InlineData("TKey")]
    public async Task ComponentAnalyzer_ShouldReportTypeParameterAsAttribute_WhenASelectIsGivenAnotherTypeName(
        string name)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbSelect<string>>(0);
            __builder.AddComponentParameter(1, nameof(TbSelect<string>.Label), "Size");
            __builder.AddComponentParameter(2, "{{name}}", "string");
            __builder.CloseComponent();
            """);

        Assert.Equal(["TB005"], ids);
    }

    [Theory]
    [InlineData("TbTreeView<string, string>", "TKey")]
    [InlineData("TbCheckbox<bool>", "Title")]
    [InlineData("TbCheckbox<bool>", "T-shirt")]
    [InlineData("TbButton", "T")]
    public async Task ComponentAnalyzer_ShouldNotAskForATypeParameter_WhenAnAttributeIsNotAMistypedOne(
        string component, string name)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<{{component}}>(0);
            __builder.AddComponentParameter(1, "AriaLabel", "Trails");
            __builder.AddComponentParameter(2, "{{name}}", "string");
            __builder.CloseComponent();
            """);

        Assert.DoesNotContain("TB005", ids);
    }

    [Theory]
    [InlineData("TbRadio<string>", "TbRadio isn't inside a TbRadioGroup, so it throws as it renders")]
    [InlineData("TbCheckboxItem<string>", "TbCheckboxItem isn't inside a TbCheckboxGroup, so it throws as it renders")]
    [InlineData("TbOption<string>", "TbOption isn't inside a TbSelect or TbListBox, so it throws as it renders")]
    [InlineData("TbToggleItem<string>", "TbToggleItem isn't inside a TbToggleGroup, so it throws as it renders")]
    public async Task ComponentAnalyzer_ShouldReportOutsideItsParent_WhenAPagesItemHasNoList(string item,
        string expected)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<{{item}}>(0);
            __builder.AddComponentParameter(1, "Value", "Ridge");
            __builder.CloseComponent();
            """, attributes: Routed);

        Assert.Equal([expected], diagnostics.Select(diagnostic => diagnostic.GetMessage()));
    }

    private const string Routed = "[Route(\"/days\")]";

    private const string TabInStack = """
        __builder.OpenComponent<TbStack>(0);
        __builder.AddAttribute(1, "ChildContent", (RenderFragment)((__builder2) => {
            __builder2.OpenComponent<TbTab>(2);
            __builder2.AddComponentParameter(3, nameof(TbTab.Text), "Day one");
            __builder2.CloseComponent();
        }));
        __builder.CloseComponent();
        """;

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportOutsideItsParent_WhenAPagesTabIsInsideAnotherComponentOnly()
    {
        var diagnostics = await RunAsync(TabInStack, attributes: Routed);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB006", diagnostic.Id);
        Assert.Equal("TbTab isn't inside a TbTabs, so it throws as it renders", diagnostic.GetMessage());
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportOutsideItsParent_WhenAPagesDockPanelIsOutsideADock()
    {
        var diagnostics = await RunAsync("""
            __builder.OpenComponent<TbDockPanel>(0);
            __builder.AddComponentParameter(1, nameof(TbDockPanel.Id), "map");
            __builder.AddComponentParameter(2, nameof(TbDockPanel.Title), "Map");
            __builder.CloseComponent();
            """, attributes: Routed);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB006", diagnostic.Id);
        Assert.Equal("TbDockPanel isn't inside a TbDockManager, so it throws as it renders", diagnostic.GetMessage());
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportOutsideItsParent_WhenAPagesRibbonTabIsOutsideARibbon()
    {
        // A ribbon tab in plain tabs throws too, so the tabs don't count as its parent.
        var diagnostics = await RunAsync("""
            __builder.OpenComponent<TbTabs>(0);
            __builder.AddComponentParameter(1, nameof(TbTabs.AriaLabel), "Tools");
            __builder.AddAttribute(2, "ChildContent", (RenderFragment)((__builder2) => {
                __builder2.OpenComponent<TbRibbonTab>(3);
                __builder2.AddComponentParameter(4, nameof(TbRibbonTab.Title), "Home");
                __builder2.CloseComponent();
            }));
            __builder.CloseComponent();
            """, attributes: Routed);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB006", diagnostic.Id);
        Assert.Equal("TbRibbonTab isn't inside a TbRibbon, so it throws as it renders", diagnostic.GetMessage());
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenATabsContentHoldsTheTabThroughAnotherComponent()
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbTabs>(10);
            __builder.AddComponentParameter(11, nameof(TbTabs.AriaLabel), "Days");
            __builder.AddAttribute(12, "ChildContent", (RenderFragment)((__builder) => {
            {{TabInStack}}
            }));
            __builder.CloseComponent();
            """, attributes: Routed);

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenTheTabIsInsideAComponentOutsideTrailblazor()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<Layout>(0);
            __builder.AddAttribute(1, "ChildContent", (RenderFragment)((__builder2) => {
                __builder2.OpenComponent<TbTab>(2);
                __builder2.AddComponentParameter(3, nameof(TbTab.Text), "Day one");
                __builder2.CloseComponent();
            }));
            __builder.CloseComponent();
            """, attributes: Routed, members: """
            // It may render its content inside a TbTabs of its own.
            private sealed class Layout : ComponentBase
            {
                [Parameter]
                public RenderFragment? ChildContent { get; set; }
            }
            """);

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAComponentsOwnMarkupHasATabInAStack()
    {
        var ids = await IdsAsync(TabInStack);

        Assert.Empty(ids);
    }

    [Theory]
    [InlineData("TbDialog", "")]
    [InlineData("TbDrawer", "")]
    [InlineData("TbStack", "TB006")]
    public async Task ComponentAnalyzer_ShouldTakeADrawerAsADialog_WhenItHoldsADialogTitle(string holder,
        string expected)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<{{holder}}>(0);
            __builder.AddComponentParameter(1, "Title", "Filters");
            __builder.AddAttribute(2, "ChildContent", (RenderFragment)((__builder2) => {
                __builder2.OpenComponent<TbDialogTitle>(3);
                __builder2.AddAttribute(4, "ChildContent", (RenderFragment)(content => content.AddContent(5, "x")));
                __builder2.CloseComponent();
            }));
            __builder.CloseComponent();
            """, attributes: Routed);

        Assert.Equal(expected == "" ? [] : [expected], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAComponentsOwnMarkupStartsWithATab()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbTab>(0);
            __builder.AddComponentParameter(1, nameof(TbTab.Text), "Day one");
            __builder.CloseComponent();
            """);

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportOutsideItsParent_WhenAPageStartsWithATab()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbTab>(0);
            __builder.AddComponentParameter(1, nameof(TbTab.Text), "Day one");
            __builder.CloseComponent();
            """, attributes: Routed);

        Assert.Equal(["TB006"], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenTheTabComesFromARenderFragmentMember()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbStack>(0);
            __builder.AddAttribute(1, "ChildContent", Day);
            __builder.CloseComponent();
            """, """
            private RenderFragment Day => __builder2 =>
            {
                __builder2.OpenComponent<TbTab>(2);
                __builder2.AddComponentParameter(3, nameof(TbTab.Text), "Day one");
                __builder2.CloseComponent();
            };
            """, Routed);

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenTheTabPassesThroughAMethodOnItsWay()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbStack>(0);
            __builder.AddAttribute(1, "ChildContent", Wrap(__builder2 => {
                __builder2.OpenComponent<TbTab>(2);
                __builder2.AddComponentParameter(3, nameof(TbTab.Text), "Day one");
                __builder2.CloseComponent();
            }));
            __builder.CloseComponent();
            """, """
            // It may render the content inside a TbTabs of its own.
            private static RenderFragment Wrap(RenderFragment content) => content;
            """, Routed);

        Assert.Empty(ids);
    }

    // Razor opens a generic component whose types it infers in a helper, and passes the helper its content.
    [Theory]
    [InlineData("CreateTbTreeView_0", "")]
    [InlineData("CreateTbStack_0", "TB006")]
    public async Task ComponentAnalyzer_ShouldFollowTypeInferenceHelpers_WhenATreeItemsTypesAreInferred(
        string outer, string expected)
    {
        var ids = await IdsAsync($$"""
            TypeInference.{{outer}}(__builder, 0, 1, (__builder2) => {
                TypeInference.CreateTbTreeItem_1(__builder2, 2, 3, "pine");
            });
            """, """
            internal static class TypeInference
            {
                public static void CreateTbTreeView_0(RenderTreeBuilder __builder, int seq, int __seq0,
                    RenderFragment __arg0)
                {
                    __builder.OpenComponent<TbTreeView<string, string>>(seq);
                    __builder.AddComponentParameter(__seq0, "AriaLabel", "Trails");
                    __builder.AddComponentParameter(__seq0, "ChildContent", __arg0);
                    __builder.CloseComponent();
                }

                public static void CreateTbStack_0(RenderTreeBuilder __builder, int seq, int __seq0,
                    RenderFragment __arg0)
                {
                    __builder.OpenComponent<TbStack>(seq);
                    __builder.AddComponentParameter(__seq0, "ChildContent", __arg0);
                    __builder.CloseComponent();
                }

                public static void CreateTbTreeItem_1<TItem>(RenderTreeBuilder __builder, int seq, int __seq0,
                    TItem __arg0)
                {
                    __builder.OpenComponent<TbTreeItem<TItem>>(seq);
                    __builder.AddComponentParameter(__seq0, nameof(TbTreeItem<TItem>.Value), __arg0);
                    __builder.CloseComponent();
                }
            }
            """, Routed);

        Assert.Equal(expected == "" ? [] : [expected], ids);
    }

    // An option of one type in a list of another, with a group between them when grouped.
    private static string OptionIn(string list, string type, bool grouped = false)
    {
        var option = $$"""
            __builder2.OpenComponent<TbOption<{{type}}>>(6);
            __builder2.AddComponentParameter(7, "Value", default({{type}}));
            __builder2.CloseComponent();
            """;
        if (grouped)
        {
            option = $$"""
                __builder2.OpenComponent<TbOptionGroup>(3);
                __builder2.AddComponentParameter(4, "Label", "North");
                __builder2.AddAttribute(5, "ChildContent", (RenderFragment)((__builder2) => {
                {{option}}
                }));
                __builder2.CloseComponent();
                """;
        }

        return $$"""
            __builder.OpenComponent<{{list}}>(0);
            __builder.AddComponentParameter(1, "Label", "Trail");
            __builder.AddAttribute(2, "ChildContent", (RenderFragment)((__builder2) => {
            {{option}}
            }));
            __builder.CloseComponent();
            """;
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportItemTypeMismatch_WhenAnOptionsValueIsntItsSelectsType()
    {
        var diagnostics = await RunAsync(OptionIn("TbSelect<string>", "int"));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB007", diagnostic.Id);
        Assert.Equal("TbOption's value is int, but the TbSelect it's in holds string", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("TbSelect<int?>", "int", false, "")]
    [InlineData("TbSelect<int>", "int?", false, "")]
    [InlineData("TbSelect<long>", "int", false, "")]
    [InlineData("TbSelect<decimal?>", "double", false, "")]
    [InlineData("TbSelect<int>", "System.DayOfWeek", false, "TB007")]
    [InlineData("TbSelect<string>", "object", false, "")]
    [InlineData("TbMultiSelect<string>", "int", true, "TB007")]
    [InlineData("TbListBox<string>", "string", true, "")]
    [InlineData("TbMultiListBox<int>", "string", false, "TB007")]
    public async Task ComponentAnalyzer_ShouldReportAnOptionOnlyWhenItCantFit_WhenItIsInAList(string list,
        string type, bool grouped, string expected)
    {
        var ids = await IdsAsync(OptionIn(list, type, grouped));

        Assert.Equal(expected == "" ? [] : [expected], ids);
    }

    [Theory]
    [InlineData("int", "double", "2.5", "TB007")]
    [InlineData("int?", "double", "5.0", "")]
    [InlineData("byte", "int", "300", "TB007")]
    [InlineData("decimal", "int", "5", "")]
    [InlineData("decimal", "double", "2.5", "")]
    [InlineData("double", "decimal", "2.5m", "")]
    [InlineData("int", "double", "double.Parse(\"2.5\")", "")]
    public async Task ComponentAnalyzer_ShouldReportANumberOnlyWhenTheListsTypeCantHoldIt_WhenItsTypeIsAnother(
        string held, string type, string value, string expected)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbSelect<{{held}}>>(0);
            __builder.AddComponentParameter(1, "Label", "Price");
            __builder.AddAttribute(2, "ChildContent", (RenderFragment)((__builder2) => {
                __builder2.OpenComponent<TbOption<{{type}}>>(3);
                __builder2.AddComponentParameter(4, "Value", global::Microsoft.AspNetCore.Components.CompilerServices
                    .RuntimeHelpers.TypeCheck<{{type}}>({{value}}));
                __builder2.CloseComponent();
            }));
            __builder.CloseComponent();
            """);

        Assert.Equal(expected == "" ? [] : [expected], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportItemTypeMismatch_WhenAToggleItemIsntItsGroupsType()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbToggleGroup<string>>(0);
            __builder.AddComponentParameter(1, "AriaLabel", "Pace");
            __builder.AddAttribute(2, "ChildContent", (RenderFragment)((__builder2) => {
                __builder2.OpenComponent<TbToggleItem<int>>(3);
                __builder2.AddComponentParameter(4, "Value", 1);
                __builder2.CloseComponent();
            }));
            __builder.CloseComponent();
            """);

        Assert.Equal(["TB007"], ids);
    }

    [Theory]
    [InlineData("TbRadioGroup<string>", "TbRadio<int>")]
    [InlineData("TbCheckboxGroup<string>", "TbCheckboxItem<int>")]
    [InlineData("TbMenuRadioGroup<string>", "TbMenuRadioItem<int>")]
    public async Task ComponentAnalyzer_ShouldReportItemTypeMismatch_WhenAGroupsItemIsntItsType(string group,
        string item)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<{{group}}>(0);
            __builder.AddAttribute(1, "aria-label", "Pace");
            __builder.AddAttribute(2, "ChildContent", (RenderFragment)((__builder2) => {
                __builder2.OpenComponent<{{item}}>(3);
                __builder2.AddComponentParameter(4, "Value", 1);
                __builder2.CloseComponent();
            }));
            __builder.CloseComponent();
            """);

        Assert.Equal(["TB007"], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAComponentOutsideTrailblazorHoldsTheOption()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbSelect<string>>(0);
            __builder.AddComponentParameter(1, "Label", "Trail");
            __builder.AddAttribute(2, "ChildContent", (RenderFragment)((__builder2) => {
                __builder2.OpenComponent<Choices>(3);
                __builder2.AddAttribute(4, "ChildContent", (RenderFragment)((__builder3) => {
                    __builder3.OpenComponent<TbOption<int>>(5);
                    __builder3.AddComponentParameter(6, "Value", 1);
                    __builder3.CloseComponent();
                }));
                __builder2.CloseComponent();
            }));
            __builder.CloseComponent();
            """, """
            // It may put its content in a select of its own.
            private sealed class Choices : ComponentBase
            {
                [Parameter]
                public RenderFragment? ChildContent { get; set; }
            }
            """);

        Assert.Empty(ids);
    }

    // Razor infers both types in helpers: the select's from its bound value, the option's from its own value.
    [Theory]
    [InlineData("\"pine\"", "\"pine\"", "")]
    [InlineData("\"pine\"", "1", "TB007")]
    [InlineData("1", "2.5", "TB007")]
    [InlineData("1", "2.0", "")]
    public async Task ComponentAnalyzer_ShouldCompareInferredTypes_WhenRazorInfersTheSelectsAndOptionsTypes(
        string chosen, string value, string expected)
    {
        var ids = await IdsAsync($$"""
            TypeInference.CreateTbSelect_0(__builder, 0, 1, {{chosen}}, 2, (__builder2) => {
                TypeInference.CreateTbOption_1(__builder2, 3, 4, {{value}});
            });
            """, """
            internal static class TypeInference
            {
                public static void CreateTbSelect_0<TValue>(RenderTreeBuilder __builder, int seq, int __seq0,
                    TValue __arg0, int __seq1, RenderFragment __arg1)
                {
                    __builder.OpenComponent<TbSelect<TValue>>(seq);
                    __builder.AddComponentParameter(__seq0, "Label", "Trail");
                    __builder.AddComponentParameter(__seq0, nameof(TbSelect<TValue>.Value), __arg0);
                    __builder.AddComponentParameter(__seq0, "ReadOnly", true);
                    __builder.AddComponentParameter(__seq1, "ChildContent", __arg1);
                    __builder.CloseComponent();
                }

                public static void CreateTbOption_1<TValue>(RenderTreeBuilder __builder, int seq, int __seq0,
                    TValue __arg0)
                {
                    __builder.OpenComponent<TbOption<TValue>>(seq);
                    __builder.AddComponentParameter(__seq0, nameof(TbOption<TValue>.Value), __arg0);
                    __builder.CloseComponent();
                }
            }
            """);

        Assert.Equal(expected == "" ? [] : [expected], ids);
    }

    [Theory]
    [InlineData("TbSlider<string>", "TB008")]
    [InlineData("TbSlider<System.DayOfWeek>", "TB008")]
    [InlineData("TbRangeSlider<bool>", "TB008")]
    [InlineData("TbSlider<int?>", "")]
    [InlineData("TbRangeSlider<decimal>", "")]
    [InlineData("TbMultiSlider<string>", "TB008")]
    [InlineData("TbMultiSlider<double>", "")]
    public async Task ComponentAnalyzer_ShouldReportSliderNotANumber_WhenItsTypeIsntANumber(string slider,
        string expected)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<{{slider}}>(0);
            __builder.AddComponentParameter(1, "Label", "Distance");
            __builder.CloseComponent();
            """);

        Assert.Equal(expected == "" ? [] : [expected], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenTheListsTypeIsKnownOnlyAsThePageRuns()
    {
        var ids = await IdsAsync("", """
            private sealed class Picker<T> : ComponentBase
            {
                protected override void BuildRenderTree(RenderTreeBuilder __builder)
                {
                    __builder.OpenComponent<TbSelect<T>>(0);
                    __builder.AddComponentParameter(1, "Label", "Trail");
                    __builder.AddAttribute(2, "ChildContent", (RenderFragment)((__builder2) => {
                        __builder2.OpenComponent<TbOption<string>>(3);
                        __builder2.AddComponentParameter(4, "Value", "pine");
                        __builder2.CloseComponent();
                    }));
                    __builder.CloseComponent();
                }
            }
            """);

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportSliderNotANumber_WhenRazorInfersTheSlidersType()
    {
        var ids = await IdsAsync("""
            TypeInference.CreateTbSlider_0(__builder, 0, 1, "far");
            """, """
            internal static class TypeInference
            {
                public static void CreateTbSlider_0<TValue>(RenderTreeBuilder __builder, int seq, int __seq0,
                    TValue __arg0)
                {
                    __builder.OpenComponent<TbSlider<TValue>>(seq);
                    __builder.AddComponentParameter(__seq0, "Label", "Distance");
                    __builder.AddComponentParameter(__seq0, nameof(TbSlider<TValue>.Value), __arg0);
                    __builder.AddComponentParameter(__seq0, "ReadOnly", true);
                    __builder.CloseComponent();
                }
            }
            """);

        Assert.Equal(["TB008"], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenTheAppsOwnSliderHasNoTypeParameter()
    {
        var diagnostics = await RunAsync("""
            __builder.OpenComponent<PercentSlider>(0);
            __builder.AddComponentParameter(1, "Label", "Done");
            __builder.CloseComponent();
            """, "private sealed class PercentSlider : TbSlider<int>;");

        Assert.Empty(diagnostics);
    }

    // A named tree view of the given types, with the given parameters after its AriaLabel.
    private static string Tree(string types, string parameters) => $$"""
        __builder.OpenComponent<TbTreeView<{{types}}>>(0);
        __builder.AddComponentParameter(1, "AriaLabel", "Trails");
        {{parameters}}
        __builder.CloseComponent();
        """;

    private const string TreeItems = """
        __builder.AddAttribute(2, "ChildContent", (RenderFragment)((__builder2) => {
            __builder2.OpenComponent<TbTreeItem<string>>(3);
            __builder2.AddComponentParameter(4, "Value", "pine");
            __builder2.CloseComponent();
        }));
        """;

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportTreeSetup_WhenATreeTakesItemsAndTreeItems()
    {
        var diagnostics = await RunAsync(Tree("string, string", """
            __builder.AddComponentParameter(5, "Items", new[] { "cedar" });
            """ + TreeItems));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB009", diagnostic.Id);
        Assert.Equal("TbTreeView takes Items or TbTreeItems, not both", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("""__builder.AddComponentParameter(5, "Items", new[] { "cedar" });""", "")]
    [InlineData("""
        __builder.AddComponentParameter(5, "ParentKeySelector", (System.Func<string, string?>)(trail => null));
        __builder.AddComponentParameter(6, "ChildrenSelector",
            (System.Func<string, IEnumerable<string>?>)(trail => null));
        """, "takes a ParentKeySelector or a ChildrenSelector and LoadChildren, not both")]
    [InlineData("""
        __builder.AddComponentParameter(5, "ParentKeySelector", (System.Func<string, string?>)(trail => null));
        __builder.AddComponentParameter(6, "ChildrenSelector", System.DateTime.Now.Year > 2000 ? null
            : (System.Func<string, IEnumerable<string>?>)(trail => null));
        """, "")]
    [InlineData("""
        __builder.AddComponentParameter(5, "ParentKeySelector", (System.Func<string, string?>)(trail => null));
        __builder.AddComponentParameter(6, "ChildrenSelector", (System.Func<string, IEnumerable<string>?>)null);
        """, "")]
    [InlineData("""__builder.AddComponentParameter(5, "Virtualize", true);""" + TreeItems,
        "virtualizes only Items, since TbTreeItems draw their rows where they are written")]
    [InlineData("""__builder.AddComponentParameter(5, "Virtualize", false);""" + TreeItems, "")]
    [InlineData("""
        __builder.AddComponentParameter(5, "LoadChildren",
            (System.Func<string, System.Threading.CancellationToken, Task<IEnumerable<string>>>)((trail, _) => null!));
        """ + TreeItems, "takes Items or TbTreeItems, not both")]
    [InlineData("""
        __builder.AddComponentParameter(5, "ParentKeySelector", (System.Func<string, string?>)(trail => null));
        __builder.AddComponentParameter(6, "LoadChildren",
            (System.Func<string, System.Threading.CancellationToken, Task<IEnumerable<string>>>)((trail, _) => null!));
        """, "takes a ParentKeySelector or a ChildrenSelector and LoadChildren, not both")]
    public async Task ComponentAnalyzer_ShouldReportTreeSetupOnlyWhenParametersClash_WhenATreeIsSetUp(
        string parameters, string expected)
    {
        var diagnostics = await RunAsync(Tree("string, string", parameters));

        Assert.Equal(expected == "" ? [] : [$"TbTreeView {expected}"], diagnostics.Select(item => item.GetMessage()));
    }

    [Theory]
    [InlineData("string, string", "")]
    [InlineData("string, object", "")]
    [InlineData("int, object", "")]
    [InlineData("int, long", "TB009")]
    [InlineData("string, int", "TB009")]
    public async Task ComponentAnalyzer_ShouldAskForAKeySelector_WhenTheItemsArentTheirOwnKeys(string types,
        string expected)
    {
        var ids = await IdsAsync(Tree(types, ""));

        Assert.Equal(expected == "" ? [] : [expected], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenATreeHasAKeySelector()
    {
        var ids = await IdsAsync(Tree("string, int", """
            __builder.AddComponentParameter(5, "KeySelector", (System.Func<string, int>)(trail => 0));
            """));

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAComponentPassesItsOwnParametersToATree()
    {
        var ids = await IdsAsync(Tree("string, string", """
            __builder.AddComponentParameter(5, "Items", Trails);
            __builder.AddComponentParameter(6, "ChildContent", Rows);
            __builder.AddComponentParameter(7, "ParentKeySelector", Parents);
            """), """
            [Parameter]
            public IEnumerable<string> Trails { get; set; } = [];

            [Parameter]
            public RenderFragment? Rows { get; set; }

            [Parameter]
            public System.Func<string, string?>? Parents { get; set; }
            """);

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldAskForAKeySelector_WhenRazorInfersTypesThatArentTheirOwnKeys()
    {
        var ids = await IdsAsync("""
            TypeInference.CreateTbTreeView_0(__builder, 0, 1, new[] { 1, 2 }, 2, new List<string>());
            """, """
            internal static class TypeInference
            {
                public static void CreateTbTreeView_0<TItem, TKey>(RenderTreeBuilder __builder, int seq, int __seq0,
                    IEnumerable<TItem> __arg0, int __seq1, IReadOnlyCollection<TKey> __arg1) where TKey : notnull
                {
                    __builder.OpenComponent<TbTreeView<TItem, TKey>>(seq);
                    __builder.AddComponentParameter(__seq0, "AriaLabel", "Trails");
                    __builder.AddComponentParameter(__seq0, "Items", __arg0);
                    __builder.AddComponentParameter(__seq1, "SelectedKeys", __arg1);
                    __builder.CloseComponent();
                }
            }
            """);

        Assert.Equal(["TB009"], ids);
    }

    // Trail compares by reference. So do Camp and Ridge as a tree sees them, since each keeps object's GetHashCode,
    // and Shore, which keeps object's Equals. The others override both Equals and GetHashCode, or aren't classes.
    private const string KeyTypes = """
        public class Trail { }
        public class Camp : System.IEquatable<Camp>
        {
            public bool Equals(Camp? other) => other is not null;
        }
        #pragma warning disable CS0659
        public class Ridge
        {
            public override bool Equals(object? other) => other is Ridge;
        }
        #pragma warning restore CS0659
        public class Shore : System.IEquatable<Shore>
        {
            public bool Equals(Shore? other) => other is not null;
            public override int GetHashCode() => 0;
        }
        public record Route(string Name);
        public class Peak
        {
            public override bool Equals(object? other) => other is Peak;
            public override int GetHashCode() => 0;
        }
        public class Hut : Peak { }
        public struct Mark { }
        public interface ISpot { }
        """;

    [Theory]
    [InlineData("TbTreeView", "AriaLabel")]
    [InlineData("TbTreeSelect", "Label")]
    [InlineData("TbMultiTreeSelect", "Label")]
    public async Task ComponentAnalyzer_ShouldSuggestAKeySelector_WhenATreesItemsAreClassInstancesUsedAsTheirOwnKeys(
        string tree, string name)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<{{tree}}<Trail, Trail>>(0);
            __builder.AddComponentParameter(1, "{{name}}", "Trails");
            __builder.AddComponentParameter(2, "Items", new Trail[0]);
            __builder.CloseComponent();
            """, attributes: KeyTypes);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(("TB012", DiagnosticSeverity.Info), (diagnostic.Id, diagnostic.Severity));
        Assert.Equal($"{tree}'s items are their own keys and compare by reference, so what is open and selected is "
            + "lost when Items is loaded again. Give it a KeySelector.", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("Route, Route")]
    [InlineData("string, string")]
    [InlineData("Peak, Peak")]
    [InlineData("Hut, Hut")]
    [InlineData("Mark, Mark")]
    [InlineData("ISpot, ISpot")]
    [InlineData("object, object")]
    [InlineData("Trail, object")]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenATreesKeysHaveAnEqualityOfTheirOwnOrArentTheItemsType(
        string types)
    {
        var ids = await IdsAsync(Tree(types, ""), attributes: KeyTypes);

        Assert.Empty(ids);
    }

    [Theory]
    [InlineData("Camp")]
    [InlineData("Ridge")]
    [InlineData("Shore")]
    public async Task ComponentAnalyzer_ShouldSuggestAKeySelector_WhenAClassOverridesOnlyHalfOfItsEquality(
        string type)
    {
        var ids = await IdsAsync(Tree($"{type}, {type}", ""), attributes: KeyTypes);

        Assert.Equal(["TB012"], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenTheAppsOwnTreeSelectHasNoTypeParameter()
    {
        var diagnostics = await RunAsync("""
            __builder.OpenComponent<TrailPicker>(0);
            __builder.AddComponentParameter(1, "Label", "Trail");
            __builder.CloseComponent();
            """, "private sealed class TrailPicker : TbTreeSelect<Trail, Trail>;", KeyTypes);

        Assert.Empty(diagnostics);
    }

    [Theory]
    [InlineData("__builder.AddComponentParameter(5, \"KeySelector\", (System.Func<Trail, Trail>)(trail => trail));")]
    [InlineData("__builder.AddMultipleAttributes(5, new Dictionary<string, object>());")]
    [InlineData("__builder.AddAttribute(5, \"ChildContent\", (RenderFragment)((__builder2) => { }));")]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenATreeOfClassInstancesMayHaveItsKeysAnotherWay(
        string parameter)
    {
        var ids = await IdsAsync(Tree("Trail, Trail", parameter), attributes: KeyTypes);

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldSuggestAKeySelector_WhenRazorInfersAClassAsItsOwnKey()
    {
        var ids = await IdsAsync("""
            TypeInference.CreateTbTreeView_0(__builder, 0, 1, new Trail[0], 2, new List<Trail>());
            """, """
            internal static class TypeInference
            {
                public static void CreateTbTreeView_0<TItem, TKey>(RenderTreeBuilder __builder, int seq, int __seq0,
                    IEnumerable<TItem> __arg0, int __seq1, IReadOnlyCollection<TKey> __arg1) where TKey : notnull
                {
                    __builder.OpenComponent<TbTreeView<TItem, TKey>>(seq);
                    __builder.AddComponentParameter(__seq0, "AriaLabel", "Trails");
                    __builder.AddComponentParameter(__seq0, "Items", __arg0);
                    __builder.AddComponentParameter(__seq1, "SelectedKeys", __arg1);
                    __builder.CloseComponent();
                }
            }
            """, KeyTypes);

        Assert.Equal(["TB012"], ids);
    }

    [Fact]
    public void ComponentAnalyzer_ShouldNameOnlyComponentsThatExist_WhenItsListTableIsRead()
    {
        var library = typeof(TbButton).Assembly;

        var missing = ComponentAnalyzer.Listed.SelectMany(entry => new[] { entry.Item, entry.List })
            .Where(name => library.GetType(name) is null);

        Assert.Empty(missing);
    }

    [Theory]
    [InlineData("GetLabel()", "private string GetLabel() => \"Trail\";")]
    [InlineData("_model.Name", "private readonly (string Name, int Id) _model = (\"Trail\", 1);")]
    [InlineData("_label", "private string _label = \"Trail\";")]
    [InlineData("Labels.For(1)", "private static class Labels { public static string For(int id) => \"Trail\"; }")]
    public async Task ComponentAnalyzer_ShouldReportCodeAsText_WhenAStringParameterGetsCodeThePageCanSeeAsText(
        string text, string members)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<TbTextField<string>>(0);
            __builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), "{{text}}");
            __builder.CloseComponent();
            """, members);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB010", diagnostic.Id);
        Assert.Equal($"TbTextField's Label is the text \"{text}\". To use it as code, write Label=\"@{text}\".",
            diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("e.g.", "")]
    [InlineData("app.css", "")]
    [InlineData("Size(cm)", "")]
    [InlineData("Trailhead", "")]
    [InlineData("Name", "private string Name => \"Trail\";")]
    [InlineData("Pine Hollow (3)", "private string Pine => \"Trail\";")]
    [InlineData("Program.cs", "private sealed class Program { }")]
    [InlineData("Name(s)", "private string Name => \"Trail\";")]
    [InlineData("App.razor", "private const string App = \"App\";")]
    [InlineData("Trailblazor.Testing", "")]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAStringParametersTextOnlyLooksLikeCode(string text,
        string members)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbTextField<string>>(0);
            __builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), "{{text}}");
            __builder.CloseComponent();
            """, members);

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenTextShapedLikeCodeIsWrittenAsCSharp()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbTextField<string>>(0);
            #line 3 "Page.razor"
            __builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), "GetLabel()");
            #line default
            __builder.CloseComponent();
            """, "private string GetLabel() => \"Trail\";");

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAComponentOutsideTrailblazorGetsTextShapedLikeCode()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<Heading>(0);
            __builder.AddComponentParameter(1, nameof(Heading.Text), "GetLabel()");
            __builder.CloseComponent();
            """, """
            private string GetLabel() => "Trail";

            public class Heading : ComponentBase
            {
                [Parameter]
                public string? Text { get; set; }
            }
            """);

        Assert.Empty(ids);
    }

    private const string KnownList = "private string[] _regions = []; private bool _open; private int _least; "
        + "private Task<IEnumerable<string>> FindAsync(string text, System.Threading.CancellationToken stop) => "
        + "Task.FromResult<IEnumerable<string>>(_regions);";

    [Theory]
    [InlineData("")]
    [InlineData("__builder.AddComponentParameter(4, \"FreeText\", false);")]
    [InlineData("__builder.AddComponentParameter(4, \"MinCharacters\", 0);")]
    [InlineData("__builder.AddComponentParameter(4, \"ItemKeywords\", "
        + "(System.Func<string, IEnumerable<string>>)(region => [region]));")]
    [InlineData("__builder.AddComponentParameter(4, \"Start\", "
        + "(Microsoft.AspNetCore.Components.RenderFragment)(_ => { }));")]
    public async Task ComponentAnalyzer_ShouldSuggestAFilterableSelect_WhenAnAutocompleteOpensAKnownListOnFocus(
        string more)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<TbAutocomplete<string>>(0);
            __builder.AddComponentParameter(1, "Label", "Region");
            __builder.AddComponentParameter(2, "Items", _regions);
            __builder.AddComponentParameter(3, "OpenOnFocus", true);
            {{more}}
            __builder.CloseComponent();
            """, KnownList);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(("TB011", DiagnosticSeverity.Info), (diagnostic.Id, diagnostic.Severity));
        Assert.Equal("TbAutocomplete opens a known list on focus. A TbSelect with Filterable fits better.",
            diagnostic.GetMessage());
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldPointAtOpenOnFocus_WhenAnAutocompleteOpensAKnownListOnFocus()
    {
        var diagnostics = await RunAsync("""
            __builder.OpenComponent<TbAutocomplete<string>>(0);
            __builder.AddComponentParameter(1, "Label", "Region");
            __builder.AddComponentParameter(2, nameof(TbAutocomplete<string>.
            #line (6,30)-(6,35) "Page.razor"
            Items
            #line default
            #line hidden
            ), _regions);
            __builder.AddComponentParameter(3, nameof(TbAutocomplete<string>.
            #line (6,48)-(6,59) "Page.razor"
            OpenOnFocus
            #line default
            #line hidden
            ), true);
            __builder.CloseComponent();
            """, KnownList);

        var span = Assert.Single(diagnostics).Location.GetMappedLineSpan();
        Assert.Equal(("Page.razor", 5, 47), (span.Path, span.StartLinePosition.Line, span.StartLinePosition.Character));
    }

    [Theory]
    [InlineData("_regions", "true", "__builder.AddComponentParameter(4, \"Search\", "
        + "(System.Func<string, System.Threading.CancellationToken, Task<IEnumerable<string>>>)FindAsync);")]
    [InlineData("_regions", "true", "__builder.AddComponentParameter(4, \"FreeText\", true);")]
    [InlineData("_regions", "true", "__builder.AddComponentParameter(4, \"OnTextChanged\", "
        + "EventCallback.Factory.Create<string>(this, _ => { }));")]
    [InlineData("_regions", "true", "__builder.AddComponentParameter(4, \"Columns\", "
        + "new AutocompleteColumn<string>[0]);")]
    [InlineData("_regions", "true", "__builder.AddComponentParameter(4, \"MinCharacters\", 2);")]
    [InlineData("_regions", "true", "__builder.AddComponentParameter(4, \"MinCharacters\", _least);")]
    [InlineData("_regions", "true", "__builder.AddMultipleAttributes(4, new Dictionary<string, object>());")]
    [InlineData("_regions", "false", "")]
    [InlineData("_regions", "_open", "")]
    [InlineData("_regions", "", "")]
    [InlineData("_open ? _regions : null", "true", "")]
    [InlineData("", "true", "")]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAnAutocompleteIsStillATextField(string items,
        string opens, string more)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbAutocomplete<string>>(0);
            __builder.AddComponentParameter(1, "Label", "Region");
            {{(items == "" ? "" : $"__builder.AddComponentParameter(2, \"Items\", {items});")}}
            {{(opens == "" ? "" : $"__builder.AddComponentParameter(3, \"OpenOnFocus\", {opens});")}}
            {{more}}
            __builder.CloseComponent();
            """, KnownList);

        Assert.Empty(ids);
    }

    [Fact]
    public void ComponentAnalyzer_ShouldNameOnlyComponentsThatExist_WhenItsHostTableIsRead()
    {
        var library = typeof(TbButton).Assembly;

        var missing = ComponentAnalyzer.Hosted.SelectMany(entry => new[] { entry.Child, entry.Host })
            .Where(name => library.GetType(name) is null);

        Assert.Empty(missing);
    }

    private const string GridItems = """__builder.AddComponentParameter(1, "Items", new[] { "cedar" });""";

    private const string GridProvider = """
        __builder.AddComponentParameter(2, "DataProvider",
            (System.Func<GridRequest, System.Threading.CancellationToken, Task<GridResult<string>>>)(
                (request, _) => null!));
        """;

    private const string GridGroups = """__builder.AddComponentParameter(3, "Groups", new[] { "Region" });""";

    private const string GridChildren = """
        __builder.AddComponentParameter(4, "ChildrenSelector",
            (System.Func<string, IEnumerable<string>?>)(trail => null));
        """;

    private const string GridLoadChildren = """
        __builder.AddComponentParameter(4, "LoadChildren",
            (System.Func<string, System.Threading.CancellationToken, Task<IEnumerable<string>>>)((trail, _) => null!));
        """;

    private const string GridVirtualize = """__builder.AddComponentParameter(5, "Virtualize", true);""";

    private const string GridHeight = """__builder.AddComponentParameter(6, "Height", "20rem");""";

    private const string GridVirtualColumns = """__builder.AddComponentParameter(6, "VirtualizeColumns", true);""";

    [Theory]
    [InlineData(GridItems, "")]
    [InlineData(GridProvider, "")]
    [InlineData(GridItems + GridProvider, "takes Items or a DataProvider, not both")]
    [InlineData(GridProvider + GridGroups, "")]
    [InlineData(GridProvider + GridGroups + GridVirtualize + GridHeight, "")]
    [InlineData(GridItems + GridGroups, "")]
    [InlineData(GridItems + GridChildren, "")]
    [InlineData(GridProvider + GridChildren, "with a ChildrenSelector takes its rows from Items; with a " +
        "DataProvider, load each row's children with LoadChildren")]
    [InlineData(GridItems + GridChildren + GridGroups, "with a ChildrenSelector can't group its rows or move them")]
    [InlineData(GridItems + GridChildren + """
        __builder.AddComponentParameter(7, "OnMove",
            EventCallback.Factory.Create<SortableMove<string>>(this, _ => { }));
        """, "with a ChildrenSelector can't group its rows or move them")]
    [InlineData(GridItems + GridChildren + """__builder.AddComponentParameter(7, "PageSize", 20);""",
        "with a ChildrenSelector can't split Items into pages; set Virtualize to show many rows, or take the top " +
        "rows from a DataProvider")]
    [InlineData(GridItems + GridChildren + """__builder.AddComponentParameter(7, "PageSize", (int?)null);""", "")]
    [InlineData(GridItems + GridLoadChildren, "")]
    [InlineData(GridProvider + GridLoadChildren, "")]
    [InlineData(GridProvider + GridLoadChildren + """__builder.AddComponentParameter(7, "PageSize", 20);""", "")]
    [InlineData(GridProvider + GridLoadChildren + GridVirtualize + GridHeight, "")]
    [InlineData(GridItems + GridLoadChildren + """__builder.AddComponentParameter(7, "PageSize", 20);""",
        "with a LoadChildren can't split Items into pages; set Virtualize to show many rows, or take the top rows " +
        "from a DataProvider")]
    [InlineData(GridProvider + GridChildren + GridLoadChildren, "takes a ChildrenSelector or LoadChildren, not both")]
    [InlineData(GridItems + GridChildren + GridLoadChildren, "takes a ChildrenSelector or LoadChildren, not both")]
    [InlineData(GridItems + GridVirtualize + GridHeight + """
        __builder.AddComponentParameter(7, "DetailTemplate", (RenderFragment<string>)(trail => __builder2 => { }));
        """, "that virtualizes its rows can't have a DetailTemplate; open each row's details in a TbDrawer, as the " +
        "data grid page's \"Details of virtual rows\" example does")]
    [InlineData(GridItems + GridVirtualize, "that virtualizes its rows needs a Height or Fill, and no PageSize")]
    [InlineData(GridItems + GridVirtualize + GridHeight, "")]
    [InlineData(GridItems + GridVirtualize + """__builder.AddComponentParameter(7, "Fill", true);""", "")]
    [InlineData(GridItems + GridVirtualize + GridHeight + """__builder.AddComponentParameter(7, "PageSize", 20);""",
        "that virtualizes its rows needs a Height or Fill, and no PageSize")]
    [InlineData(GridItems + """__builder.AddComponentParameter(5, "Virtualize", false);""", "")]
    [InlineData(GridItems + GridVirtualize + """
        __builder.AddMultipleAttributes(7, new Dictionary<string, object> { ["Height"] = "20rem" });
        """, "")]
    [InlineData(GridItems + """
        __builder.AddComponentParameter(7, "AllMatching", new GridSelection(new GridRequest(0, null, []), []));
        """, "with Items can't use AllMatching; set SelectAllPages to select every matching row into SelectedItems")]
    [InlineData(GridProvider + """__builder.AddComponentParameter(7, "SelectAllPages", true);""",
        "with a DataProvider can't use SelectAllPages, since its rows aren't all loaded; bind AllMatching")]
    [InlineData(GridItems + """__builder.AddComponentParameter(7, "SelectAllPages", true);""", "")]
    [InlineData(GridProvider + """__builder.AddComponentParameter(7, "ExpandedGroupLevels", 1);""",
        "with a DataProvider can't use ExpandedGroupLevels, since each group's rows load as it opens")]
    [InlineData(GridItems + GridVirtualColumns + """
        __builder.AddComponentParameter(7, "StackBelow", (Breakpoint?)Breakpoint.Md);
        """, "that virtualizes its rows or columns can't stack its rows")]
    [InlineData(GridItems + GridVirtualize + GridHeight + """
        __builder.AddComponentParameter(7, "StackBelow", (Breakpoint?)Breakpoint.Sm);
        """, "that virtualizes its rows or columns can't stack its rows")]
    [InlineData(GridItems + GridVirtualColumns + """
        __builder.AddComponentParameter(7, "StackBelow", (Breakpoint?)Breakpoint.Xs);
        """, "")]
    [InlineData(GridItems + """__builder.AddComponentParameter(7, "StackBelow", (Breakpoint?)Breakpoint.Md);""", "")]
    public async Task ComponentAnalyzer_ShouldReportGridSetupOnlyWhenParametersClash_WhenAGridIsSetUp(
        string parameters, string expected)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<TbDataGrid<string>>(0);
            {{parameters}}
            __builder.CloseComponent();
            """);

        Assert.Equal(expected == "" ? [] : [$"TbDataGrid {expected}"], diagnostics.Select(item => item.GetMessage()));
        Assert.All(diagnostics, diagnostic => Assert.Equal("TB013", diagnostic.Id));
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAComponentPassesItsOwnParametersToAGrid()
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbDataGrid<string>>(0);
            __builder.AddComponentParameter(1, "Items", Trails);
            {{GridProvider}}
            __builder.CloseComponent();
            """, """
            [Parameter]
            public IEnumerable<string>? Trails { get; set; }
            """);

        Assert.Empty(ids);
    }

    // A grid that takes row clicks, with what a page sets beside OnRowClick and writes inside the grid.
    private static string ClickedGrid(string columns, string settings = "") => $$"""
        __builder.OpenComponent<TbDataGrid<string>>(0);
        {{GridItems}}
        __builder.AddComponentParameter(2, nameof(TbDataGrid<string>.OnRowClick),
            EventCallback.Factory.Create<string>(this, _ => { }));
        {{settings}}
        __builder.AddComponentParameter(30, "ChildContent", (RenderFragment)((__builder2) => {
            __builder2.OpenComponent<TbColumn<string, int>>(31);
            __builder2.AddComponentParameter(32, "Title", "Length");
            __builder2.CloseComponent();
            {{columns}}
        }));
        __builder.CloseComponent();
        """;

    // A column whose cells hold what the page writes in them.
    private static string TemplateColumn(string cell) => $$"""
        __builder2.OpenComponent<TbTemplateColumn<string>>(33);
        __builder2.AddAttribute(34, "CellTemplate", (RenderFragment<string>)((context) => (__builder3) => {
            {{cell}}
        }));
        __builder2.CloseComponent();
        """;

    public static TheoryData<string, string> PointerOnlyGrids() => new()
    {
        { "", "" },
        { "", """__builder.AddComponentParameter(3, "CellNavigation", false);""" },
        { TemplateColumn("__builder3.AddContent(35, context);"), "" },
        { TemplateColumn("""
            __builder3.OpenElement(35, "strong");
            __builder3.AddAttribute(36, "class", "trail");
            __builder3.AddMarkupContent(37, "<em>Open</em>");
            __builder3.CloseElement();
            __builder3.OpenComponent<TbBadge>(38);
            __builder3.AddAttribute(39, "ChildContent", (RenderFragment)((__builder4) => {
                __builder4.AddContent(40, "New");
            }));
            __builder3.CloseComponent();
            """), "" },
        // An empty grid's button does nothing to a row.
        { "", """
            __builder.AddComponentParameter(3, "EmptyContent", (RenderFragment)((__builder2) => {
                __builder2.OpenElement(4, "button");
                __builder2.CloseElement();
            }));
            """ },
    };

    [Theory]
    [MemberData(nameof(PointerOnlyGrids))]
    public async Task ComponentAnalyzer_ShouldSuggestAWayFromTheKeyboard_WhenOnlyAPointerCanClickAGridsRows(
        string columns, string settings)
    {
        var diagnostic = Assert.Single(await RunAsync(ClickedGrid(columns, settings)));

        Assert.Equal("Only a pointer can click TbDataGrid's rows. Set CellNavigation, or put a button in each row " +
            "that does what OnRowClick does.", diagnostic.GetMessage());
        Assert.Equal(("TB023", DiagnosticSeverity.Info), (diagnostic.Id, diagnostic.Severity));
    }

    public static TheoryData<string, string> KeyboardGrids() => new()
    {
        { "", """__builder.AddComponentParameter(3, "CellNavigation", true);""" },
        { "", """__builder.AddComponentParameter(3, "CellNavigation", _flag);""" },
        { "", """__builder.AddComponentParameter(3, "CellSelection", true);""" },
        { "", GridChildren },
        { "", GridLoadChildren },
        { "", "__builder.AddMultipleAttributes(3, new Dictionary<string, object>());" },
        { "", """__builder.AddComponentParameter(3, "ToolbarContent", _content);""" },
        { "", """
            __builder.AddComponentParameter(3, "DetailTemplate",
                (RenderFragment<string>)((context) => (__builder2) => { }));
            """ },
        { "", """
            __builder.AddComponentParameter(3, "RowAttributes",
                (System.Func<string, IReadOnlyDictionary<string, object>?>)(trail => null));
            """ },
        { """
            __builder2.OpenComponent<TbColumn<string, int>>(33);
            __builder2.AddComponentParameter(34, "Editable", true);
            __builder2.CloseComponent();
            """, "" },
        { """
            __builder2.OpenComponent<TbColumn<string, int>>(33);
            __builder2.AddMultipleAttributes(34, new Dictionary<string, object>());
            __builder2.CloseComponent();
            """, "" },
        { """
            __builder2.OpenComponent<TbActionColumn<string>>(33);
            __builder2.CloseComponent();
            """, "" },
        { "__builder2.AddContent(33, _content);", "" },
        { "Write(__builder2);", "" },
        { """
            __builder2.OpenComponent<TbTemplateColumn<string>>(33);
            __builder2.AddAttribute(34, "CellTemplate", (RenderFragment<string>)Cell);
            __builder2.CloseComponent();
            """, "" },
        { TemplateColumn("""
            __builder3.OpenComponent<TbButton>(35);
            __builder3.AddAttribute(36, "aria-label", "Open");
            __builder3.CloseComponent();
            """), "" },
        { TemplateColumn("""
            __builder3.OpenElement(35, "a");
            __builder3.AddAttribute(36, "href", context);
            __builder3.CloseElement();
            """), "" },
        { TemplateColumn("""
            __builder3.OpenElement(35, "span");
            __builder3.AddAttribute(36, "tabindex", "0");
            __builder3.CloseElement();
            """), "" },
        { TemplateColumn("""
            __builder3.OpenElement(35, "span");
            __builder3.AddMultipleAttributes(36, new Dictionary<string, object>());
            __builder3.CloseElement();
            """), "" },
        { TemplateColumn("""
            __builder3.OpenElement(35, "app-button");
            __builder3.CloseElement();
            """), "" },
        { TemplateColumn("""__builder3.AddMarkupContent(35, "<a href=\"/map\">Map</a>");"""), "" },
        { TemplateColumn("""__builder3.AddMarkupContent(35, "<app-button>Map</app-button>");"""), "" },
        { TemplateColumn("__builder3.AddContent(35, (MarkupString)context);"), "" },
    };

    [Theory]
    [MemberData(nameof(KeyboardGrids))]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAGridsRowsMayBeReachedFromTheKeyboard(string columns,
        string settings) =>
        Assert.Empty(await IdsAsync(ClickedGrid(columns, settings), """
            private bool _flag = true;

            private RenderFragment _content = _ => { };

            private void Write(RenderTreeBuilder builder) { }

            private RenderFragment Cell(string trail) => _content;
            """));

    // Razor opens a grid and its columns in helpers when it infers their types.
    [Theory]
    [InlineData("false", "TB023")]
    [InlineData("true", "")]
    public async Task ComponentAnalyzer_ShouldReadAGridsColumns_WhenRazorInfersTheirTypes(string editable,
        string expected)
    {
        var ids = await IdsAsync($$"""
            TypeInference.CreateTbDataGrid_0(__builder, 0, 1, new[] { "cedar" }, 2,
                EventCallback.Factory.Create<string>(this, _ => { }), 3, (__builder2) => {
                    TypeInference.CreateTbColumn_1_CaptureParameters(trail => trail.Length, out var __arg0);
                    TypeInference.CreateTbColumn_1(__builder2, 4, 5, __arg0, 6, {{editable}});
                });
            """, """
            internal static class TypeInference
            {
                public static void CreateTbDataGrid_0<TItem>(RenderTreeBuilder __builder, int seq, int __seq0,
                    IEnumerable<TItem> __arg0, int __seq1, EventCallback<TItem> __arg1, int __seq2,
                    RenderFragment __arg2)
                {
                    __builder.OpenComponent<TbDataGrid<TItem>>(seq);
                    __builder.AddComponentParameter(__seq0, nameof(TbDataGrid<TItem>.Items), __arg0);
                    __builder.AddComponentParameter(__seq1, nameof(TbDataGrid<TItem>.OnRowClick), __arg1);
                    __builder.AddComponentParameter(__seq2, "ChildContent", __arg2);
                    __builder.CloseComponent();
                }

                public static void CreateTbColumn_1<TValue>(RenderTreeBuilder __builder, int seq, int __seq0,
                    System.Linq.Expressions.Expression<System.Func<string, TValue>> __arg0, int __seq1, bool __arg1)
                {
                    __builder.OpenComponent<TbColumn<string, TValue>>(seq);
                    __builder.AddComponentParameter(__seq0, "Field", __arg0);
                    __builder.AddComponentParameter(__seq1, "Editable", __arg1);
                    __builder.CloseComponent();
                }

                public static void CreateTbColumn_1_CaptureParameters<TValue>(
                    System.Linq.Expressions.Expression<System.Func<string, TValue>> __arg0,
                    out System.Linq.Expressions.Expression<System.Func<string, TValue>> __arg0_out) =>
                    __arg0_out = __arg0;
            }
            """);

        Assert.Equal(expected == "" ? [] : [expected], ids);
    }

    // A tooltip with its settings, around the content.
    private static string Tooltip(string content, string settings = "") => $$"""
        __builder.OpenComponent<TbTooltip>(0);
        __builder.AddComponentParameter(1, "Text", "3 photos were too large");
        {{settings}}
        __builder.AddComponentParameter(10, "ChildContent", (RenderFragment)((__builder2) => {
            {{content}}
        }));
        __builder.CloseComponent();
        """;

    private static string Chip(string parameter = "") => $$"""
        __builder2.OpenComponent<TbChip>(11);
        __builder2.AddComponentParameter(12, "Text", "Uploaded with errors");
        {{parameter}}
        __builder2.CloseComponent();
        """;

    public static TheoryData<string, string> PointerOnlyTooltips() => new()
    {
        { "__builder2.AddContent(11, \"Uploaded\");", "" },
        { Chip(), "" },
        { Chip(), "__builder.AddComponentParameter(2, \"Focusable\", false);" },
        // A button in the bubble doesn't count, since the keyboard can't reach it.
        { Chip(), """
            __builder.AddComponentParameter(2, "TextContent", (RenderFragment)((__builder2) => {
                __builder2.OpenElement(3, "button");
                __builder2.CloseElement();
            }));
            """ },
    };

    [Theory]
    [MemberData(nameof(PointerOnlyTooltips))]
    public async Task ComponentAnalyzer_ShouldSuggestATabStop_WhenNothingInATooltipTakesFocus(string content,
        string settings)
    {
        var diagnostic = Assert.Single(await RunAsync(Tooltip(content, settings)));

        Assert.Equal("The keyboard can't show this TbTooltip, since nothing it wraps takes focus. Put it around a " +
            "control, such as a button, or set Focusable.", diagnostic.GetMessage());
        Assert.Equal(("TB024", DiagnosticSeverity.Info), (diagnostic.Id, diagnostic.Severity));
    }

    public static TheoryData<string, string> KeyboardTooltips() => new()
    {
        { Chip(), "__builder.AddComponentParameter(2, \"Focusable\", true);" },
        { Chip(), "__builder.AddComponentParameter(2, \"Focusable\", _flag);" },
        { Chip(), "__builder.AddComponentParameter(2, \"Open\", true);" },
        { Chip(), "__builder.AddAttribute(2, \"tabindex\", \"0\");" },
        { Chip(), "__builder.AddMultipleAttributes(2, new Dictionary<string, object>());" },
        { Chip("__builder2.AddComponentParameter(13, \"Href\", \"/uploads\");"), "" },
        { Chip("__builder2.AddComponentParameter(13, \"OnRemove\", EventCallback.Factory.Create(this, () => { }));"),
            "" },
        { "__builder2.AddMarkupContent(11, \"<button>Upload</button>\");", "" },
        { "__builder2.AddMarkupContent(11, \"<span tabindex=\\\"0\\\">Uploaded</span>\");", "" },
        { "__builder2.AddContent(11, _content);", "" },
    };

    [Theory]
    [MemberData(nameof(KeyboardTooltips))]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenTheKeyboardMayReachATooltip(string content,
        string settings) =>
        Assert.Empty(await IdsAsync(Tooltip(content, settings), """
            private bool _flag = true;

            private RenderFragment _content = _ => { };
            """));

    [Fact]
    public void MarkupContent_ShouldNameTypesTheLibraryHas_WhenListingWhatHoldsNoControl()
    {
        var library = typeof(TbButton).Assembly;

        Assert.All(MarkupContent.DisplayOnly, name => Assert.NotNull(library.GetType(name)));
    }

    [Theory]
    [InlineData("Mod+", "can't be read: end each alternate with one key, after any of Mod, Ctrl, Alt, Shift and Meta, " +
        "as in \"Mod+S\", and separate alternates with spaces")]
    [InlineData("Hyper+S", "can't be read: end each alternate with one key, after any of Mod, Ctrl, Alt, Shift and " +
        "Meta, as in \"Mod+S\", and separate alternates with spaces")]
    [InlineData("Mod+S Hyper+K", "can't be read: end each alternate with one key, after any of Mod, Ctrl, Alt, Shift " +
        "and Meta, as in \"Mod+S\", and separate alternates with spaces")]
    [InlineData("Mod+S g", "are a key people type, with no Mod, Ctrl, Alt or Meta. Set AllowCharacterKey, and let " +
        "people turn the hotkey off.")]
    [InlineData("Alt+Shift+F Alt+Shift+T", "")]
    [InlineData("g", "are a key people type, with no Mod, Ctrl, Alt or Meta. Set AllowCharacterKey, and let people " +
        "turn the hotkey off.")]
    [InlineData("Shift+?", "are a key people type, with no Mod, Ctrl, Alt or Meta. Set AllowCharacterKey, and let " +
        "people turn the hotkey off.")]
    [InlineData("Space", "are a key people type, with no Mod, Ctrl, Alt or Meta. Set AllowCharacterKey, and let " +
        "people turn the hotkey off.")]
    [InlineData("Mod+S", "")]
    [InlineData("ctrl + shift + s", "")]
    [InlineData("Escape", "")]
    [InlineData("Shift+Enter", "")]
    [InlineData("F2", "")]
    public async Task ComponentAnalyzer_ShouldReportHotkeyKeys_WhenTheyCantBeReadOrAreACharacterKeyNotAllowed(
        string keys, string expected)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<TbHotkey>(0);
            __builder.AddComponentParameter(1, "Keys", "{{keys}}");
            __builder.CloseComponent();
            """);

        Assert.Equal(expected == "" ? [] : [$"TbHotkey's keys \"{keys}\" {expected}"],
            diagnostics.Select(item => item.GetMessage()));
        Assert.All(diagnostics, diagnostic => Assert.Equal("TB014", diagnostic.Id));
    }

    [Theory]
    [InlineData("Mod+T", "Mod+T")]
    [InlineData("ctrl + shift + n", "ctrl+shift+n")]
    [InlineData("Meta+W", "Meta+W")]
    [InlineData("Meta+Shift+N", "Meta+Shift+N")]
    [InlineData("Ctrl+Tab", "Ctrl+Tab")]
    [InlineData("Shift+Ctrl+Tab", "Shift+Ctrl+Tab")]
    [InlineData("Ctrl+PageDown", "Ctrl+PageDown")]
    [InlineData("Alt+F4 Ctrl+F4", "Alt+F4", "Ctrl+F4")]
    [InlineData("Mod+S Mod+W Alt+Shift+W Mod+N", "Mod+W", "Mod+N")]
    public async Task ComponentAnalyzer_ShouldReportEachAlternateOfAHotkey_WhenTheBrowserKeepsIt(string keys,
        params string[] kept)
    {
        var diagnostics = await RunAsync(Hotkey(keys));

        Assert.Equal(kept.Select(chord => $"TbHotkey's \"{chord}\" never fires in a Chrome or Edge tab, since the "
            + "browser uses it to open, close or switch tabs or windows. Choose other keys."),
            diagnostics.Select(item => item.GetMessage()));
        Assert.All(diagnostics, diagnostic => Assert.Equal("TB021", diagnostic.Id));
    }

    [Theory]
    [InlineData("Ctrl+Alt+E", "Ctrl+Alt is the same as AltGr, which types characters on many keyboards")]
    [InlineData("Shift+Alt+Mod+2", "Ctrl+Alt is the same as AltGr, which types characters on many keyboards")]
    [InlineData("Ctrl+Alt+Plus", "Ctrl+Alt is the same as AltGr, which types characters on many keyboards")]
    [InlineData("Ctrl+Alt+ArrowDown", "screen readers such as NVDA move through tables with it")]
    [InlineData("Ctrl+Alt+PageUp", "screen readers such as NVDA move through tables with it")]
    [InlineData("Ctrl+Alt+Space", "on a Mac, the VoiceOver screen reader starts its own commands with Ctrl+Alt")]
    [InlineData("Insert", "the NVDA and JAWS screen readers start their own commands with Insert")]
    [InlineData("Mod+Shift+P", "Firefox opens a private window with it")]
    public async Task ComponentAnalyzer_ShouldSuggestOtherKeys_WhenAHotkeysKeysDoNotWorkForEveryone(string keys,
        string reason)
    {
        var diagnostic = Assert.Single(await RunAsync(Hotkey(keys)));

        Assert.Equal($"TbHotkey's \"{keys}\" doesn't work for everyone: {reason}", diagnostic.GetMessage());
        Assert.Equal(("TB022", DiagnosticSeverity.Info), (diagnostic.Id, diagnostic.Severity));
    }

    [Theory]
    [InlineData("Alt+Shift+N Alt+W Mod+Alt+F2 Mod+P Shift+F4")]
    [InlineData("Mod+Enter ArrowDown Ctrl+ArrowDown Alt+ArrowDown PageDown Shift+PageDown")]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAHotkeysKeysAreThePagesToUse(string keys) =>
        Assert.Empty(await RunAsync(Hotkey(keys)));

    private static string Hotkey(string keys) => $$"""
        __builder.OpenComponent<TbHotkey>(0);
        __builder.AddComponentParameter(1, "Keys", "{{keys}}");
        __builder.CloseComponent();
        """;

    [Theory]
    [InlineData("""__builder.AddComponentParameter(2, "AllowCharacterKey", true);""")]
    [InlineData("""__builder.AddComponentParameter(2, "AllowCharacterKey", _allowed);""")]
    [InlineData("""
        __builder.AddMultipleAttributes(2, new Dictionary<string, object> { ["AllowCharacterKey"] = true });
        """)]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenACharacterKeyMayBeAllowed(string allow)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbHotkey>(0);
            __builder.AddComponentParameter(1, "Keys", "?");
            {{allow}}
            __builder.CloseComponent();
            """, "private bool _allowed;");

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldLeaveTheKeysToRunTime_WhenTheyAreNotText()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbHotkey>(0);
            __builder.AddComponentParameter(1, "Keys", _keys);
            __builder.CloseComponent();
            """, "private string _keys = \"g\";");

        Assert.Empty(ids);
    }

    private const string Submit = """
        __builder.AddComponentParameter(1, "OnSubmit",
            EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Forms.EditContext>(this, _ => { }));
        """;

    private const string ValidSubmit = """
        __builder.AddComponentParameter(2, "OnValidSubmit",
            EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Forms.EditContext>(this, _ => { }));
        """;

    private const string InvalidSubmit = """
        __builder.AddComponentParameter(3, "OnInvalidSubmit",
            EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Forms.EditContext>(this, _ => { }));
        """;

    [Theory]
    [InlineData(Submit, "")]
    [InlineData(ValidSubmit + InvalidSubmit, "")]
    [InlineData(Submit + ValidSubmit, "OnValidSubmit")]
    [InlineData(Submit + InvalidSubmit, "OnInvalidSubmit")]
    [InlineData(Submit + ValidSubmit + InvalidSubmit, "OnValidSubmit and OnInvalidSubmit")]
    public async Task ComponentAnalyzer_ShouldReportSubmitHandlers_WhenAFormHasOnSubmitBesideTheOthers(
        string parameters, string expected)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<TbForm>(0);
            {{parameters}}
            __builder.CloseComponent();
            """);

        Assert.Equal(expected == "" ? [] : [$"TbForm has OnSubmit beside {expected}, so it throws as it renders. " +
            "Check the form in OnSubmit with ValidateAsync, or remove OnSubmit."],
            diagnostics.Select(item => item.GetMessage()));
        Assert.All(diagnostics, diagnostic => Assert.Equal("TB015", diagnostic.Id));
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAComponentPassesItsOwnHandlersToAForm()
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbForm>(0);
            {{Submit}}
            __builder.AddComponentParameter(2, "OnValidSubmit",
                EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Forms.EditContext>(this, Saved));
            __builder.CloseComponent();
            """, """
            [Parameter]
            public EventCallback<Microsoft.AspNetCore.Components.Forms.EditContext> Saved { get; set; }
            """);

        Assert.Empty(ids);
    }

    private const string NameSources = """
        private enum ExportFormat { Csv, Pdf }
        private const string Export = "export";
        private readonly ExportFormat _format = ExportFormat.Csv;
        private readonly bool _pdf = true;
        private readonly int _id = 1;
        private string _name = "export";
        private readonly (string Name, int Id)[] _rows = [("Trail", 1)];
        private string GetName() => "export";

        public record Entry(string Name, string? TelemetryName);

        [Parameter]
        public string? TelemetryName { get; set; }

        [Parameter]
        public Entry Row { get; set; } = new("Trail", "trail");

        private readonly TbButton _button = new();
        private readonly Entry? _entry = null;
        """;

    [Theory]
    [InlineData("_name")]
    [InlineData("GetName()")]
    [InlineData("_rows[0].Name")]
    [InlineData("$\"row-{_id}\"")]
    [InlineData("\"row-\" + _id")]
    [InlineData("$\"export-{_format}-{_name}\"")]
    [InlineData("_pdf ? \"export-pdf\" : _name")]
    [InlineData("_format switch { ExportFormat.Pdf => \"export-pdf\", _ => GetName() }")]
    [InlineData("Row.Name")]
    [InlineData("TelemetryName ?? _name")]
    [InlineData("_entry?.Name")]
    public async Task ComponentAnalyzer_ShouldReportTelemetryNameFromData_WhenTheNameIsntAConstant(string value)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<TbButton>(0);
            __builder.AddComponentParameter(1, nameof(TbButton.TelemetryName), {{value}});
            __builder.CloseComponent();
            """, NameSources);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB016", diagnostic.Id);
        Assert.Equal("TbButton's TelemetryName is built from data, which splits its counts and can record what " +
            "people work on. Give it a constant name.", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("\"export-csv\"")]
    [InlineData("Export")]
    [InlineData("_pdf ? \"export-pdf\" : \"export-csv\"")]
    [InlineData("_format switch { ExportFormat.Pdf => \"export-pdf\", _ => Export }")]
    [InlineData("$\"export-{_format}\"")]
    [InlineData("$\"export-{_pdf}\"")]
    [InlineData("\"export-\" + _format")]
    [InlineData("TelemetryName")]
    [InlineData("Row.TelemetryName")]
    [InlineData("TelemetryName ?? \"export\"")]
    [InlineData("_entry?.TelemetryName")]
    [InlineData("_button.Class")]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenTheNameIsAConstantOrPassedAlong(string value)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbButton>(0);
            __builder.AddComponentParameter(1, nameof(TbButton.TelemetryName), {{value}});
            __builder.CloseComponent();
            """, NameSources);

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAComponentOutsideTrailblazorGetsANameFromData()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<Counter>(0);
            __builder.AddComponentParameter(1, nameof(Counter.TelemetryName), _name);
            __builder.CloseComponent();
            """, """
            private string _name = "export";

            public class Counter : ComponentBase
            {
                [Parameter]
                public string? TelemetryName { get; set; }
            }
            """);

        Assert.Empty(ids);
    }

    [Fact]
    public void ComponentAnalyzer_ShouldNameOnlyComponentsWithALabelAndAnIcon_WhenItsLabeledTableIsRead()
    {
        var library = typeof(TbButton).Assembly;

        var missing = ComponentAnalyzer.Labeled.Where(name => library.GetType(name) is not { } type
            || new[] { "Label", "AriaLabel", "Icon" }.Any(parameter => type.GetProperty(parameter) is null));

        Assert.Empty(missing);
    }

    [Theory]
    [InlineData("TbQrCode", "Size", "TbQrCode has no Size parameter, which was renamed. Write Width.")]
    [InlineData("TbOverlay", "visible", "TbOverlay has no visible parameter, which was renamed. Write Open.")]
    [InlineData("TbTreeView<string, string>", "IsSelectable",
        "TbTreeView has no IsSelectable parameter, which was renamed. Write ItemSelectable.")]
    [InlineData("TbAppShell", "MenuLabel",
        "TbAppShell has no MenuLabel parameter, which was renamed. Write Labels.Menu.")]
    [InlineData("TbSortable<string>", "Group",
        "TbSortable has no Group parameter, which was renamed. Write MoveGroup.")]
    [InlineData("TbSortable<string>", "ListId",
        "TbSortable has no ListId parameter, which was renamed. Write MoveListId.")]
    public async Task ComponentAnalyzer_ShouldReportRenamedParameter_WhenAnAttributeHasAParametersOldName(
        string component, string attribute, string expected)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<{{component}}>(0);
            __builder.AddAttribute(1, "{{attribute}}", "true");
            __builder.CloseComponent();
            """);

        var diagnostic = Assert.Single(diagnostics, diagnostic => diagnostic.Id == "TB017");
        Assert.Equal(expected, diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("TbQrCode", "Width")]
    [InlineData("TbOverlay", "open")]
    [InlineData("TbTabs", "Active")]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAnAttributeIsntARenamedParameterOfItsComponent(
        string component, string attribute)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<{{component}}>(0);
            __builder.AddAttribute(1, "{{attribute}}", "true");
            __builder.CloseComponent();
            """);

        Assert.DoesNotContain("TB017", ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenTheAppsOwnComponentHasAParameterWithTheOldName()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<SizedQrCode>(0);
            __builder.AddComponentParameter(1, nameof(SizedQrCode.Size), 200);
            __builder.CloseComponent();
            """, """
            public class SizedQrCode : TbQrCode
            {
                [Parameter]
                public int Size { get; set; }
            }
            """);

        Assert.DoesNotContain("TB017", ids);
    }

    [Theory]
    [InlineData("Lable")]
    [InlineData("OnClik")]
    [InlineData("hx-get")]
    public async Task ComponentAnalyzer_ShouldReportUnknownAttribute_WhenAnAttributeIsntAParameterOrHtml(
        string attribute)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<TbButton>(0);
            __builder.AddAttribute(1, "{{attribute}}", "Save");
            __builder.CloseComponent();
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB018", diagnostic.Id);
        Assert.Equal($"TbButton has no {attribute} parameter, and {attribute} isn't an HTML attribute, so it does " +
            "nothing.", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("class", "")]
    [InlineData("style", "")]
    [InlineData("aria-label", "")]
    [InlineData("data-testid", "")]
    [InlineData("onclick", "")]
    [InlineData("stroke-width", "")]
    [InlineData("variant", "")]
    [InlineData("hx-get", "hx-*, x-data")]
    [InlineData("x-data", "hx-*, x-data")]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAnAttributeIsAParameterHtmlOrTheAppsOwn(
        string attribute, string known)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<TbButton>(0);
            __builder.AddAttribute(1, "{{attribute}}", "Save");
            __builder.CloseComponent();
            """, knownAttributes: known);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportUnknownAttribute_WhenAComponentTakesNoOtherAttributes()
    {
        var diagnostics = await RunAsync("""
            __builder.OpenComponent<TbXAxis>(0);
            __builder.AddAttribute(1, "class", "axis");
            __builder.CloseComponent();
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB018", diagnostic.Id);
        Assert.Equal("TbXAxis has no class parameter and takes no other attributes, so it throws as it renders.",
            diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("TbOverlay", "Visible", "TB017")]
    [InlineData("TbCheckbox<bool>", "T", "TB005")]
    public async Task ComponentAnalyzer_ShouldLeaveTheAttributeToItsOwnRule_WhenItIsRenamedOrATypeParameter(
        string component, string attribute, string rule)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<{{component}}>(0);
            __builder.AddAttribute(1, "{{attribute}}", "true");
            __builder.CloseComponent();
            """);

        Assert.Contains(rule, ids);
        Assert.DoesNotContain("TB018", ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldWarn_WhenThePdfViewerGetsAnUnknownAttribute()
    {
        var diagnostics = await RunAsync("""
            __builder.OpenComponent<Trailblazor.PdfViewer.TbPdfViewer>(0);
            __builder.AddAttribute(1, "class", "guide");
            __builder.AddAttribute(2, "InitalPage", 3);
            __builder.CloseComponent();
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB018", diagnostic.Id);
        Assert.Equal("TbPdfViewer has no InitalPage parameter, and InitalPage isn't an HTML attribute, so it does " +
            "nothing.", diagnostic.GetMessage());
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportNothing_WhenAComponentOutsideTrailblazorGetsAnUnknownAttribute()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<Heading>(0);
            __builder.AddAttribute(1, "Lable", "Trail");
            __builder.CloseComponent();
            """, """
            public class Heading : ComponentBase
            {
                [Parameter(CaptureUnmatchedValues = true)]
                public Dictionary<string, object>? Attributes { get; set; }
            }
            """);

        Assert.Empty(ids);
    }

    [Theory]
    [InlineData("files\")\"")]
    [InlineData("Tools\"]\"")]
    [InlineData("{_trail}')'")]
    [InlineData("trail;")]
    public async Task ComponentAnalyzer_ShouldReportQuotesEndEarly_WhenANameHoldsWhatNoAttributeNameCan(
        string attribute)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<TbButton>(0);
            __builder.AddAttribute(1, "{{attribute.Replace("\"", "\\\"")}}", true);
            __builder.CloseComponent();
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB020", diagnostic.Id);
        Assert.Equal($"{attribute} on TbButton looks like the rest of an attribute cut short by a quote in its C#. "
            + "Write its C# as @(...), or put the other kind of quotes around the attribute.", diagnostic.GetMessage());
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportOnlyQuotesEndEarly_WhenAPlainLeftoverSitsBesideACutShortOne()
    {
        // What OnClick="() => Go("trail one")" leaves: trail and one")".
        var ids = await IdsAsync("""
            __builder.OpenComponent<TbButton>(0);
            __builder.AddAttribute(1, "trail", true);
            __builder.AddAttribute(2, "one\")\"", true);
            __builder.CloseComponent();
            """);

        Assert.Equal(["TB020"], ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportQuotesEndEarly_WhenTheComponentIsntTrailblazors()
    {
        var ids = await IdsAsync("""
            __builder.OpenComponent<Heading>(0);
            __builder.AddAttribute(1, "files\")\"", true);
            __builder.CloseComponent();
            """, """
            public class Heading : ComponentBase
            {
                [Parameter(CaptureUnmatchedValues = true)]
                public Dictionary<string, object>? Attributes { get; set; }
            }
            """);

        Assert.Equal(["TB020"], ids);
    }

    [Theory]
    [InlineData("data-trail-id", null)]
    [InlineData("aria-describedby", null)]
    [InlineData("x-on:click.prevent", "x-on:*")]
    public async Task ComponentAnalyzer_ShouldNotReportQuotesEndEarly_WhenANameIsAnAttributesOwn(string attribute,
        string? known)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<TbButton>(0);
            __builder.AddAttribute(1, "{{attribute}}", "trail");
            __builder.CloseComponent();
            """, knownAttributes: known);

        Assert.Empty(diagnostics);
    }

    [Theory]
    [InlineData("files\")\"")]
    [InlineData("trail;")]
    public async Task ComponentAnalyzer_ShouldReportQuotesEndEarly_WhenAnElementsAttributeNameHoldsWhatNoNameCan(
        string attribute)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenElement(0, "button");
            __builder.AddAttribute(1, "onclick", "go");
            __builder.AddEventPreventDefaultAttribute(2, "onclick", true);
            __builder.SetUpdatesAttributeName("value");
            __builder.AddAttribute(3, "{{attribute.Replace("\"", "\\\"")}}", true);
            __builder.AddContent(4, "Files");
            __builder.CloseElement();
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB020", diagnostic.Id);
        Assert.Equal($"{attribute} on <button> looks like the rest of an attribute cut short by a quote in its C#. "
            + "Write its C# as @(...), or put the other kind of quotes around the attribute.", diagnostic.GetMessage());
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldReportQuotesEndEarlyOnTheCutShortLine_WhenAnElementRunsOverLines()
    {
        // As Razor maps <button class="@_css" on line 1 and @onclick="() => Pick("files")"> on line 2.
        var diagnostics = await RunAsync("""
            __builder.OpenElement(0, "button");
            __builder.AddAttribute(1, "class",
            #line (1,16)-(1,20) "Page.razor"
            _css
            #line default
            );
            __builder.AddAttribute(2, "onclick",
            #line (2,20)-(2,31) "Page.razor"
            _css
            #line default
            );
            __builder.AddAttribute(3, "files\")\"");
            __builder.CloseElement();
            """, "private string _css = \"\";");

        Assert.Equal(1, Assert.Single(diagnostics).Location.GetMappedLineSpan().StartLinePosition.Line);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldNotReportQuotesEndEarly_WhenAnElementsAttributesAreItsOwn()
    {
        var ids = await IdsAsync("""
            __builder.OpenElement(0, "button");
            __builder.AddAttribute(1, "data-trail-id", "7");
            __builder.AddAttribute(2, "aria-describedby", "hint");
            __builder.AddAttribute(3, "onclick", "go");
            __builder.AddEventPreventDefaultAttribute(4, "onclick", true);
            __builder.AddEventStopPropagationAttribute(5, "onclick", true);
            __builder.AddContent(6, "Files");
            __builder.CloseElement();
            """);

        Assert.Empty(ids);
    }

    [Fact]
    public async Task ComponentAnalyzer_ShouldNameOnlyTheInnerElement_WhenANestedElementsAttributeIsCutShort()
    {
        var diagnostics = await RunAsync("""
            __builder.OpenElement(0, "div");
            __builder.AddAttribute(1, "class", "row");
            __builder.OpenElement(2, "span");
            __builder.AddAttribute(3, "files\")\"");
            __builder.CloseElement();
            __builder.CloseElement();
            """);

        Assert.StartsWith("files\")\" on <span> ", Assert.Single(diagnostics).GetMessage());
    }

    [Fact]
    public void Renames_ShouldNameOnlyRemovedParametersAndTheirReplacements_WhenTheMapIsRead()
    {
        var library = typeof(TbButton).Assembly;

        var problems = Renames.All.Select(entry => library.GetType(entry.Type) is not { } type ? entry.Type
            : type.GetProperty(entry.Old, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
                is not null ? $"{entry.Type}.{entry.Old} is still there"
            : type.GetProperty(Regex.Match(entry.New, @"^\w+").Value) is null ? $"{entry.Type}.{entry.New} is missing"
            : null).OfType<string>();

        Assert.Empty(problems);
    }

    [Fact]
    public void Renames_ShouldListEveryRenamedParameter_WhenTheChangelogIsRead()
    {
        var library = typeof(TbButton).Assembly;
        var components = library.GetTypes().Where(type => typeof(IComponent).IsAssignableFrom(type)).ToList();
        var changes = File.ReadLines(Path.Combine(Dotnet.RepositoryRoot, "CHANGELOG.md"))
            .SkipWhile(line => line != "### Renamed and removed").Skip(1).TakeWhile(line => !line.StartsWith("### "))
            .Select(line => Regex.Match(line, "^- (?<old>.+?) → (?<new>.+)$")).Where(change => change.Success);

        // A replacement that starts with "The" or "Nothing" removes the parameter rather than renaming it.
        var renamed = changes.Where(change => !Regex.IsMatch(change.Groups["new"].Value, "^(The |Nothing)"))
            .SelectMany(change => NamedMembers(change.Groups["old"].Value))
            .Where(member => components.Where(type => NameOf(type) == member.Type) is var types && types.Any()
                && types.All(type => type.GetProperty(member.Name) is null));
        var missing = renamed.Where(member => !Renames.All.Any(entry =>
            NameOf(library.GetType(entry.Type)!) == member.Type && entry.Old == member.Name));

        Assert.NotEmpty(renamed);
        Assert.Empty(missing);
    }

    // Reads "TbTreeView.IsDisabled and TbTreeSelect.IsDisabled" or "TbStepper.Active and ActiveChanged".
    private static IEnumerable<(string Type, string Name)> NamedMembers(string old)
    {
        string? type = null;
        foreach (var piece in Regex.Split(old, ", | and "))
        {
            var member = Regex.Match(piece, @"^(?:(?<type>Tb\w+)\.)?(?<name>[A-Z]\w*)$");
            type = !member.Success ? null : member.Groups["type"].Success ? member.Groups["type"].Value : type;
            if (type is not null)
            {
                yield return (type, member.Groups["name"].Value);
            }
        }
    }

    private static string NameOf(Type type) => type.Name.Split('`')[0];

    [Theory]
    [InlineData("TbDataGrid<string>", "TbDataGrid")]
    [InlineData("TbTreeView<string, string>", "TbTreeView")]
    [InlineData("TbScheduler<string>", "TbScheduler")]
    public async Task ComponentAnalyzer_ShouldReportPrerenderByReflection_WhenATrimmedAppSetsPrerenderKeyAlone(
        string component, string name)
    {
        var diagnostics = await RunAsync($$"""
            __builder.OpenComponent<{{component}}>(0);
            __builder.AddComponentParameter(1, "AriaLabel", "Trails");
            __builder.AddComponentParameter(2, "PrerenderKey", "trails");
            __builder.CloseComponent();
            """, trims: true);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("TB019", diagnostic.Id);
        Assert.Equal($"{name} keeps its prerendered items by reflection, which trimming can break. Set PrerenderJson "
            + "to the metadata a JsonSerializerContext generates for its item type.", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("""__builder.AddComponentParameter(3, "PrerenderJson", Json);""", true)]
    [InlineData("""__builder.AddMultipleAttributes(3, Attributes);""", true)]
    [InlineData("", false)]
    public async Task ComponentAnalyzer_ShouldNotReportPrerenderByReflection_WhenGivenJsonOrAnUntrimmedApp(
        string json, bool trims)
    {
        var ids = await IdsAsync($$"""
            __builder.OpenComponent<TbDataGrid<string>>(0);
            __builder.AddComponentParameter(1, "AriaLabel", "Trails");
            __builder.AddComponentParameter(2, "PrerenderKey", "trails");
            {{json}}
            __builder.CloseComponent();
            """, """
            private System.Text.Json.Serialization.Metadata.JsonTypeInfo<string> Json { get; } = null!;
            private Dictionary<string, object> Attributes { get; } = new();
            """, trims: trims);

        Assert.Empty(ids);
    }

    [Fact]
    public void ComponentAnalyzer_ShouldLinkEachRuleToItsRowInTheGuide_WhenItsRulesAreRead()
    {
        var rules = new ComponentAnalyzer().SupportedDiagnostics;

        Assert.All(rules, rule => Assert.Equal(
            $"https://trailblazor.dev/guides/analyzers#{rule.Id.ToLowerInvariant()}", rule.HelpLinkUri));
    }

    [Fact]
    public void ComponentAnalyzer_ShouldNameOnlyComponentsAndParametersThatExist_WhenItsTableIsRead()
    {
        var library = typeof(TbButton).Assembly;
        var tables = ComponentAnalyzer.Named.Concat(ComponentAnalyzer.OtherFields);

        var missing = tables.SelectMany(entry => library.GetType(entry.Type) is { } type
            ? entry.Names.Where(name => char.IsUpper(name[0]) && type.GetProperty(name) is null)
                .Select(name => $"{entry.Type}.{name}")
            : [entry.Type]);

        Assert.Empty(missing);
    }
}
