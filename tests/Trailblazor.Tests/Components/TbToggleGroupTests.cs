using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor.Tests.Components;

public class TbToggleGroupTests : BunitContext
{
    private static readonly Icon Square = new("<path d=\"M4 4h16v16H4z\" />");

    private string? View { get; set; }

    private IReadOnlyList<string> Layers { get; set; } = [];

    public TbToggleGroupTests()
    {
        this.AddTrailblazor();
    }

    [Fact]
    public void HelperContent_ShouldShowInPlaceOfTheHelperTextAndDescribeTheGroup_WhenSet()
    {
        var cut = Render<TbToggleGroup<string>>(parameters => parameters.Add(group => group.AriaLabel, "View")
            .Add(group => group.HelperText, "Used on the map")
            .Add(group => group.HelperContent, "Used on the <b>trail map</b>."));

        var helper = cut.Find("[data-part=helper]");
        Assert.Equal("Used on the trail map.", helper.TextContent.Trim());
        Assert.Equal(helper.Id, cut.Find("[role=group]").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Render_ShouldBeANamedGroupOfToggleButtons_WhenCalled()
    {
        var cut = RenderGroup("Satellite");

        var group = cut.Find("[role=group]");
        Assert.Equal("Map view", group.GetAttribute("aria-label"));
        var items = cut.FindAll("[data-part=item]");
        Assert.Equal(["false", "true", "false"], items.Select(item => item.GetAttribute("aria-pressed")));
        Assert.True(items[2].HasAttribute("disabled"));
    }

    [Theory]
    [InlineData(Variant.Text, true)]
    [InlineData(Variant.Outlined, false)]
    public void Items_ShouldTakeTheQuietPressedLook_WhenTheGroupIsText(Variant variant, bool quiet)
    {
        var cut = Render<TbToggleGroup<string>>(parameters => parameters.Add(group => group.AriaLabel, "Style")
            .Add(group => group.Variant, variant)
            .AddChildContent<TbToggleItem<string>>(item => item.Add(i => i.Value, "Bold").Add(i => i.Text, "Bold"))
            .AddChildContent<TbToggleItem<string>>(item => item.Add(i => i.Value, "Pin").Add(i => i.Icon, Square)
                .Add(i => i.AriaLabel, "Pin")));

        Assert.All(cut.FindAll("[data-part=item]"), item => Assert.Equal(quiet,
            item.ClassList.Contains("tb-button--quiet")));
    }

    [Fact]
    public async Task Render_ShouldNameTheGroupByItsLabelAndDescribeItByItsHelperText_WhenGivenBoth()
    {
        var cut = Render<TbToggleGroup<string>>(parameters => parameters.Add(group => group.Label, "Map view")
            .Add(group => group.HelperText, "Changes the base layer.").Add(group => group.Value, "Trails")
            .AddChildContent<TbToggleItem<string>>(item => item.Add(view => view.Value, "Trails")
                .Add(view => view.Text, "Trails"))
            .AddChildContent<TbToggleItem<string>>(item => item.Add(view => view.Value, "Satellite")
                .Add(view => view.Text, "Satellite")));

        var group = cut.Find("[role=group]");
        Assert.Null(group.GetAttribute("aria-label"));
        Assert.Equal("Map view", cut.Find($"[id='{group.GetAttribute("aria-labelledby")}']").TextContent);
        Assert.Equal("Changes the base layer.", cut.Find($"[id='{group.GetAttribute("aria-describedby")}']")
            .TextContent.Trim());
        await cut.Tb().ToggleGroup("Map view").ChooseAsync("Satellite");
        Assert.Equal(["Satellite"], cut.Tb().ToggleGroup("Map view").Pressed);
    }

    [Fact]
    public void Render_ShouldPutItsAttributesOnTheWrapperAndKeepTheGroupToItsItems_WhenGivenALabel()
    {
        var cut = Render<TbToggleGroup<string>>(parameters => parameters.Add(group => group.Label, "Map view")
            .Add(group => group.Class, "map-views").AddUnmatched("data-testid", "views")
            .AddChildContent<TbToggleItem<string>>(item => item.Add(view => view.Value, "Trails")
                .Add(view => view.Text, "Trails")));

        var wrapper = cut.Find("[data-testid=views]");
        Assert.Equal(["tb-toggle-group-field", "map-views"], wrapper.ClassList);
        Assert.Equal(["tb-toggle-group"], cut.Find("[role=group]").ClassList);
        Assert.All(cut.Find("[role=group]").Children, item => Assert.Equal("item", item.GetAttribute("data-part")));
    }

    [Fact]
    public void Render_ShouldNameTheGroupByItsAriaLabel_WhenTheLabelIsBlank()
    {
        var cut = Render<TbToggleGroup<string>>(parameters => parameters.Add(group => group.Label, " ")
            .Add(group => group.AriaLabel, "Map view")
            .AddChildContent<TbToggleItem<string>>(item => item.Add(view => view.Value, "Trails")
                .Add(view => view.Text, "Trails")));

        var group = cut.Find("[role=group]");
        Assert.Equal(("Map view", null), (group.GetAttribute("aria-label"), group.GetAttribute("aria-labelledby")));
        Assert.Empty(cut.FindAll(".tb-toggle-group-field"));
    }

    [Fact]
    public void Render_ShouldAttachTheKeysToTheNewGroup_WhenHelperTextComesAndGoes()
    {
        var cut = Render<TbToggleGroup<string>>(parameters => parameters.Add(group => group.AriaLabel, "Map view")
            .AddChildContent<TbToggleItem<string>>(item => item.Add(view => view.Value, "Trails")
                .Add(view => view.Text, "Trails")));

        cut.Render(parameters => parameters.Add(group => group.HelperText, "Uses more data."));
        cut.Render(parameters => parameters.Add(group => group.HelperText, "Uses less data."));
        cut.Render(parameters => parameters.Add(group => group.HelperText, null));

        // One attach on first render, then one each time adding or removing the helper text rebuilds the group;
        // changing the text alone keeps it.
        Assert.Equal(3, JSInterop.Invocations["attachToggleGroup"].Count);
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheGroupHasNeitherALabelNorAnAriaLabel()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => Render<TbToggleGroup<string>>());

        Assert.Equal("TbToggleGroup needs a Label or an AriaLabel.", failure.Message);
    }

    [Fact]
    public void Click_ShouldPressOnlyTheClickedItem_WhenAnotherItemIsClicked()
    {
        var cut = RenderGroup("Trails");

        cut.FindAll("[data-part=item]")[1].Click();

        Assert.Equal("Satellite", View);
        Assert.Equal(["false", "true", "false"],
            cut.FindAll("[data-part=item]").Select(item => item.GetAttribute("aria-pressed")));
    }

    [Fact]
    public void Click_ShouldKeepTheItemPressedWithoutRaisingValueChanged_WhenThePressedItemIsClickedAgain()
    {
        var cut = RenderGroup("Trails");
        View = "unchanged";

        cut.FindAll("[data-part=item]")[0].Click();

        Assert.Equal("unchanged", View);
        Assert.Equal("true", cut.FindAll("[data-part=item]")[0].GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Click_ShouldClearTheGroup_WhenThePressedItemIsClickedInAClearableGroup()
    {
        var cut = RenderGroup("Trails", clearable: true);

        cut.FindAll("[data-part=item]")[0].Click();

        Assert.Null(View);
        Assert.Equal("false", cut.FindAll("[data-part=item]")[0].GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Render_ShouldTurnEveryItemOff_WhenTheGroupIsDisabled()
    {
        var cut = RenderGroup("Trails", disabled: true);

        Assert.All(cut.FindAll("[data-part=item]"), item => Assert.True(item.HasAttribute("disabled")));
    }

    [Fact]
    public void Click_ShouldLeaveTheItemsFocusableButUnchanged_WhenTheGroupIsReadOnly()
    {
        var cut = RenderGroup("Trails", readOnly: true);

        cut.FindAll("[data-part=item]")[1].Click();

        Assert.Equal("Trails", View);
        // Terrain is disabled on its own, so it stays out of the tab order.
        Assert.Equal([("true", false), ("true", false), (null, true)], cut.FindAll("[data-part=item]")
            .Select(item => (item.GetAttribute("aria-disabled"), item.HasAttribute("disabled"))));
    }

    [Theory]
    [InlineData("Satellite", "This toggle group is read-only, so its choices can't be changed.")]
    [InlineData("Terrain", "\"Terrain\" is disabled.")]
    public async Task ChooseAsync_ShouldSayWhyTheItemCantBePressed_WhenTheGroupIsReadOnlyOrTheItemDisabled(string item,
        string message)
    {
        var cut = RenderGroup("Trails", readOnly: true);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cut.Tb().ToggleGroup("Map view").ChooseAsync(item));

        Assert.Equal(message, error.Message);
        Assert.Equal("Trails", View);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Click_ShouldLeaveTheItemFocusableAndDescribedButUnpressed_WhenDisabledWithAReason(bool iconOnly)
    {
        var cut = Render<TbToggleGroup<string>>(parameters => parameters.Add(group => group.AriaLabel, "Map view")
            .Add(group => group.ValueChanged, (string next) => View = next)
            .AddChildContent<TbToggleItem<string>>(item => item.Add(item => item.Value, "Trails")
                .Add(item => item.Text, "Trails").Add(item => item.DisabledReason, "Not shown while it's on"))
            .AddChildContent<TbToggleItem<string>>(item => item.Add(item => item.Value, "Relief")
                .Add(item => item.Text, iconOnly ? null : "Relief").Add(item => item.Icon, Square)
                .Add(item => item.AriaLabel, iconOnly ? "Relief" : null).Add(item => item.Disabled, true)
                .Add(item => item.DisabledReason, "Zoom in first")));
        var relief = cut.FindAll("[data-part=item]")[1];

        relief.Click();

        Assert.Null(View);
        Assert.Equal((false, "true"), (relief.HasAttribute("disabled"), relief.GetAttribute("aria-disabled")));
        Assert.Equal("Zoom in first", cut.Find($"#{relief.GetAttribute("aria-describedby")}").TextContent);
        var group = cut.Tb().ToggleGroup("Map view");
        Assert.Equal((null, "Zoom in first"), (group.DisabledReason("Trails"), group.DisabledReason("Relief")));
    }

    [Fact]
    public void Click_ShouldAddAndRemoveItems_WhenAMultipleGroupsItemsAreClicked()
    {
        Layers = ["Water"];
        var cut = Render<TbMultiToggleGroup<string>>(parameters => parameters
            .Add(group => group.AriaLabel, "Show on map")
            .Add(group => group.Value, Layers)
            .Add(group => group.ValueChanged, (IReadOnlyList<string> next) => Layers = next)
            .Add(group => group.ChildContent, (RenderFragment)(builder =>
            {
                AddItem(builder, 0, "Campsites");
                AddItem(builder, 10, "Water");
            })));

        cut.FindAll("[data-part=item]")[0].Click();
        cut.FindAll("[data-part=item]")[1].Click();

        Assert.Equal(["Campsites"], Layers);
    }

    [Fact]
    public void Render_ShouldNameAnIconItemByItsAriaLabelAndPassItsAttributesOn_WhenGivenThem()
    {
        var cut = Render<TbToggleGroup<string>>(parameters => parameters
            .Add(group => group.AriaLabel, "Map view")
            .Add(group => group.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbToggleItem<string>>(0);
                builder.AddAttribute(1, nameof(TbToggleItem<string>.Value), "Alerts");
                builder.AddAttribute(2, nameof(TbToggleItem<string>.Icon), (Icon?)Square);
                builder.AddAttribute(3, nameof(TbToggleItem<string>.AriaLabel), "Alerts");
                builder.AddAttribute(4, nameof(TbComponentBase.Class), "my-item");
                builder.AddAttribute(5, "data-testid", "alerts");
                builder.CloseComponent();
            })));

        var item = cut.Find("[data-part=item]");
        Assert.Equal("Alerts", item.GetAttribute("aria-label"));
        Assert.Contains("my-item", item.ClassList);
        Assert.Equal("alerts", item.GetAttribute("data-testid"));
    }

    [Fact]
    public void Render_ShouldShowATooltipOnlyOnTheIconOnlyItem_WhenGivenBothKinds()
    {
        var cut = Render<TbToggleGroup<string>>(parameters => parameters
            .Add(group => group.AriaLabel, "Map view")
            .Add(group => group.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbToggleItem<string>>(0);
                builder.AddAttribute(1, nameof(TbToggleItem<string>.Value), "Alerts");
                builder.AddAttribute(2, nameof(TbToggleItem<string>.Icon), (Icon?)Square);
                builder.AddAttribute(3, nameof(TbToggleItem<string>.AriaLabel), "Alerts");
                builder.CloseComponent();
                builder.OpenComponent<TbToggleItem<string>>(4);
                builder.AddAttribute(5, nameof(TbToggleItem<string>.Value), "Map");
                builder.AddAttribute(6, nameof(TbToggleItem<string>.Icon), (Icon?)Square);
                builder.AddAttribute(7, nameof(TbToggleItem<string>.ChildContent), (RenderFragment)(text => text.AddContent(0, "Map")));
                builder.CloseComponent();
            })));

        Assert.Equal("Alerts", Assert.Single(cut.FindAll("[role=tooltip]")).TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldShowAnItemsTextBesideItsIcon_WhenGivenText()
    {
        var cut = Render<TbToggleGroup<string>>(parameters => parameters
            .Add(group => group.AriaLabel, "Map view")
            .Add(group => group.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbToggleItem<string>>(0);
                builder.AddAttribute(1, nameof(TbToggleItem<string>.Value), "Trails");
                builder.AddAttribute(2, nameof(TbToggleItem<string>.Text), "Trails");
                builder.AddAttribute(3, nameof(TbToggleItem<string>.Icon), (Icon?)Square);
                builder.CloseComponent();
            })));

        var item = cut.Find("[data-part=item]");
        Assert.Equal("Trails", item.QuerySelector("[data-part=label]")!.TextContent);
        Assert.NotNull(item.QuerySelector("svg"));
        Assert.Empty(cut.FindAll("[role=tooltip]"));
    }

    [Fact]
    public void Render_ShouldShowAnIconOnlyItem_WhenTextIsEmpty()
    {
        var cut = Render<TbToggleGroup<string>>(parameters => parameters
            .Add(group => group.AriaLabel, "Map view")
            .Add(group => group.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbToggleItem<string>>(0);
                builder.AddAttribute(1, nameof(TbToggleItem<string>.Value), "Alerts");
                builder.AddAttribute(2, nameof(TbToggleItem<string>.Text), "");
                builder.AddAttribute(3, nameof(TbToggleItem<string>.Icon), (Icon?)Square);
                builder.AddAttribute(4, nameof(TbToggleItem<string>.AriaLabel), "Alerts");
                builder.CloseComponent();
            })));

        Assert.Equal("Alerts", cut.Find("[data-part=item]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Render_ShouldShowChildContentInsteadOfText_WhenGivenBoth()
    {
        var cut = Render<TbToggleGroup<string>>(parameters => parameters
            .Add(group => group.AriaLabel, "Map view")
            .Add(group => group.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbToggleItem<string>>(0);
                builder.AddAttribute(1, nameof(TbToggleItem<string>.Value), "Trails");
                builder.AddAttribute(2, nameof(TbToggleItem<string>.Text), "Trails");
                builder.AddAttribute(3, nameof(TbToggleItem<string>.ChildContent),
                    (RenderFragment)(content => content.AddMarkupContent(0, "<strong>All trails</strong>")));
                builder.CloseComponent();
            })));

        Assert.Equal("<strong>All trails</strong>", cut.Find("[data-part=label]").InnerHtml.Trim());
    }

    [Fact]
    public void Render_ShouldThrow_WhenAClearableGroupsValueTypeIsNotNullable()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbToggleGroup<DayOfWeek>>(parameters =>
            parameters.Add(group => group.AriaLabel, "Day").Add(group => group.Clearable, true)));

        Assert.Equal("TbToggleGroup \"Day\" is Clearable, so it needs a nullable value type, such as DayOfWeek?.",
            error.Message);
    }

    [Fact]
    public void Click_ShouldClearToNull_WhenAClearableGroupHasANullableValueType()
    {
        DayOfWeek? day = DayOfWeek.Monday;
        var cut = Render<TbToggleGroup<DayOfWeek?>>(parameters => parameters
            .Add(group => group.AriaLabel, "Day").Add(group => group.Clearable, true).Add(group => group.Value, day)
            .Add(group => group.ValueChanged, (DayOfWeek? next) => day = next)
            .Add(group => group.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbToggleItem<DayOfWeek>>(0);
                builder.AddAttribute(1, nameof(TbToggleItem<DayOfWeek>.Value), DayOfWeek.Monday);
                builder.AddAttribute(2, nameof(TbToggleItem<DayOfWeek>.ChildContent),
                    (RenderFragment)(content => content.AddContent(0, "Monday")));
                builder.CloseComponent();
            })));

        cut.Find("[data-part=item]").Click();

        Assert.Null(day);
    }

    [Fact]
    public void Render_ShouldThrow_WhenAnItemIsOutsideAGroup()
    {
        Assert.Throws<InvalidOperationException>(() => Render<TbToggleItem<string>>(parameters => parameters
            .Add(item => item.Value, "Trails")));
    }

    [Fact]
    public void Render_ShouldThrow_WhenAnItemsValueIsNotTheGroupsType()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbToggleGroup<string>>(parameters =>
            parameters.Add(group => group.AriaLabel, "Map view")
            .Add(group => group.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbToggleItem<object>>(0);
                builder.AddAttribute(1, nameof(TbToggleItem<object>.Value), (object)3);
                builder.CloseComponent();
            }))));

        Assert.Equal("TbToggleGroup \"Map view\" holds String values, but its TbToggleItem \"3\" is of type Int32.",
            error.Message);
    }

    private IRenderedComponent<TbToggleGroup<string?>> RenderGroup(string? value, bool clearable = false,
        bool disabled = false, bool readOnly = false)
    {
        View = value;
        return Render<TbToggleGroup<string?>>(parameters => parameters
            .Add(group => group.AriaLabel, "Map view")
            .Add(group => group.Clearable, clearable)
            .Add(group => group.Disabled, disabled)
            .Add(group => group.ReadOnly, readOnly)
            .Add(group => group.Value, value)
            .Add(group => group.ValueChanged, (string? next) => View = next)
            .Add(group => group.ChildContent, (RenderFragment)(builder =>
            {
                AddItem(builder, 0, "Trails");
                AddItem(builder, 10, "Satellite");
                AddItem(builder, 20, "Terrain", disabled: true);
            })));
    }

    private static void AddItem(RenderTreeBuilder builder, int sequence, string value, bool disabled = false)
    {
        builder.OpenComponent<TbToggleItem<string>>(sequence);
        builder.AddAttribute(sequence + 1, nameof(TbToggleItem<string>.Value), value);
        builder.AddAttribute(sequence + 2, nameof(TbToggleItem<string>.Disabled), disabled);
        builder.AddAttribute(sequence + 3, nameof(TbToggleItem<string>.ChildContent),
            (RenderFragment)(content => content.AddContent(0, value)));
        builder.CloseComponent();
    }
}
