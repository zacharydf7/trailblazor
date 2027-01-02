using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor.Tests.Components;

public class TbAccordionTests : BunitContext
{
    public TbAccordionTests() => this.AddTrailblazor();

    [Fact]
    public void Render_ShouldLinkEachHeaderButtonToItsHiddenRegion_WhenCollapsed()
    {
        var cut = RenderAccordion();

        var heading = cut.FindAll("[data-part=heading]")[0];
        Assert.Equal("h3", heading.LocalName);
        var trigger = heading.QuerySelector("button")!;
        Assert.Equal("Shipping options", trigger.TextContent.Trim());
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        var panel = cut.Find($"#{trigger.GetAttribute("aria-controls")}");
        Assert.Equal("region", panel.GetAttribute("role"));
        Assert.Equal(trigger.Id, panel.GetAttribute("aria-labelledby"));
        Assert.True(panel.HasAttribute("inert"));
        Assert.Equal("Shipping content", panel.TextContent.Trim());
    }

    [Fact]
    public async Task Error_ShouldDescribeTheItemWithoutRenamingIt_WhenAnItemHasOne()
    {
        var cut = Render<TbAccordionItem>(parameters => parameters.Add(item => item.Title, "Shipping")
            .Add(item => item.Error, "2 fields need attention")
            .Add(item => item.ChildContent, (RenderFragment)(panel => panel.AddContent(0, "Address"))));

        var trigger = cut.Find("[data-part=trigger]");
        Assert.Contains("tb-accordion__item--error", cut.Find("[data-part=item]").ClassList);
        Assert.NotNull(trigger.QuerySelector("[data-part=error-icon][aria-hidden=true]"));
        Assert.Equal("2 fields need attention", cut.Find($"#{trigger.GetAttribute("aria-describedby")}").TextContent);
        var tooltip = trigger.QuerySelector("[data-holder-focus] > [data-part=tooltip][aria-hidden=true]")!;
        Assert.Equal("2 fields need attention", tooltip.TextContent);
        Assert.Equal("false", tooltip.GetAttribute("data-describes"));
        Assert.Equal("Shipping", Choices.NameOf(trigger));
        Assert.Equal("2 fields need attention", cut.Tb().AccordionItem("Shipping").Error);
        await cut.Tb().AccordionItem("Shipping").ExpandAsync();
    }

    [Fact]
    public void Error_ShouldFollowTheItem_WhenItIsSetInvalidOrCleared()
    {
        var cut = Render<TbAccordionItem>(parameters => parameters.Add(item => item.Title, "Shipping"));
        Assert.Null(cut.Tb().AccordionItem("Shipping").Error);

        cut.Render(parameters => parameters.Add(item => item.Invalid, true));
        Assert.Equal("Has errors", cut.Tb().AccordionItem("Shipping").Error);
        Assert.Equal(["Shipping: Has errors"], Services.GetRequiredService<FakeAnnouncer>().Polite);

        cut.Render(parameters => parameters.Add(item => item.Invalid, false));
        var trigger = cut.Find("[data-part=trigger]");
        Assert.Null(cut.Tb().AccordionItem("Shipping").Error);
        Assert.Null(trigger.GetAttribute("aria-describedby"));
        Assert.Null(trigger.QuerySelector("[data-part=error-icon]"));
        Assert.DoesNotContain("tb-accordion__item--error", cut.Find("[data-part=item]").ClassList);
    }

    [Fact]
    public void Click_ShouldOpenTheItemAndCloseTheOpenOne_WhenOnlyOneMayBeOpen()
    {
        var changes = new List<string>();
        var cut = RenderAccordion(onChanged: (title, expanded) => changes.Add($"{title} {expanded}"),
            firstExpanded: true);

        cut.FindAll("[data-part=trigger]")[1].Click();

        Assert.Equal(["Return policy True", "Shipping options False"], changes);
        Assert.Equal(["false", "true"], cut.FindAll("[data-part=trigger]").Select(t => t.GetAttribute("aria-expanded")));
        Assert.True(cut.FindAll("[data-part=panel]")[0].HasAttribute("inert"));
        Assert.Equal([false, true], cut.FindAll("[data-part=item]")
            .Select(item => item.ClassList.Contains("tb-accordion__item--expanded")));
    }

    [Fact]
    public void Render_ShouldLeaveItemsAsTheParentSetsThem_WhenOnlyOneMayBeOpenFromItsHeader()
    {
        var cut = RenderAccordion(firstExpanded: true, secondExpanded: true);

        Assert.Equal(["true", "true"], cut.FindAll("[data-part=trigger]").Select(t => t.GetAttribute("aria-expanded")));
    }

    [Fact]
    public async Task ExpandAllAsync_ShouldOpenEveryItemAndRaiseEachChange_WhenMultipleIsSet()
    {
        var changes = new List<(string, bool)>();
        var cut = RenderAccordion((title, expanded) => changes.Add((title, expanded)), multiple: true,
            firstExpanded: true);

        await cut.Instance.ExpandAllAsync();

        Assert.Equal(["true", "true"], cut.FindAll("[data-part=trigger]").Select(t => t.GetAttribute("aria-expanded")));
        Assert.Equal([("Return policy", true)], changes);
    }

    [Fact]
    public async Task ExpandAllAsync_ShouldDoNothing_WhenOnlyOneItemMayBeOpen()
    {
        var changes = new List<(string, bool)>();
        var cut = RenderAccordion((title, expanded) => changes.Add((title, expanded)));

        await cut.Instance.ExpandAllAsync();

        Assert.Equal(["false", "false"], cut.FindAll("[data-part=trigger]").Select(t => t.GetAttribute("aria-expanded")));
        Assert.Empty(changes);
    }

    [Fact]
    public async Task CollapseAllAsync_ShouldCloseEveryOpenItemAndRaiseEachChange_WhenCalled()
    {
        var changes = new List<(string, bool)>();
        var cut = RenderAccordion((title, expanded) => changes.Add((title, expanded)), multiple: true,
            firstExpanded: true, secondExpanded: true);

        await cut.Instance.CollapseAllAsync();

        Assert.Equal(["false", "false"], cut.FindAll("[data-part=trigger]").Select(t => t.GetAttribute("aria-expanded")));
        Assert.Equal([("Shipping options", false), ("Return policy", false)], changes);
    }

    [Fact]
    public async Task ExpandAllAsync_ShouldLeaveADisabledItemAsItIs_WhenMultipleIsSet()
    {
        var cut = Render<TbAccordion>(parameters => parameters.Add(accordion => accordion.Multiple, true)
            .Add(accordion => accordion.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbAccordionItem>(0);
                builder.AddAttribute(1, nameof(TbAccordionItem.Title), "Locked");
                builder.AddAttribute(2, nameof(TbAccordionItem.Disabled), true);
                builder.CloseComponent();
            })));

        await cut.Instance.ExpandAllAsync();

        Assert.Equal("false", cut.Find("[data-part=trigger]").GetAttribute("aria-expanded"));
    }

    [Theory]
    [InlineData(AccordionVariant.Plain, "tb-accordion tb-accordion--plain")]
    [InlineData(AccordionVariant.Outlined, "tb-accordion tb-accordion--outlined")]
    [InlineData(AccordionVariant.Separated, "tb-accordion tb-accordion--separated")]
    public void Variant_ShouldAddItsModifierClass_WhenSet(AccordionVariant variant, string classes)
    {
        var cut = Render<TbAccordion>(parameters => parameters.Add(accordion => accordion.Variant, variant));

        Assert.Equal(classes, cut.Find("[data-part=accordion]").ClassName);
    }

    [Fact]
    public void Click_ShouldLeaveOtherItemsOpen_WhenMultipleIsSet()
    {
        var cut = RenderAccordion(multiple: true, firstExpanded: true);

        cut.FindAll("[data-part=trigger]")[1].Click();

        Assert.Equal(["true", "true"], cut.FindAll("[data-part=trigger]").Select(t => t.GetAttribute("aria-expanded")));
    }

    [Fact]
    public void Click_ShouldCloseTheItem_WhenItIsOpen()
    {
        bool? expanded = null;
        var cut = Render<TbAccordionItem>(parameters => parameters
            .Add(item => item.Title, "Warranty")
            .Add(item => item.Expanded, true)
            .Add(item => item.ExpandedChanged, (bool value) => expanded = value));

        cut.Find("[data-part=trigger]").Click();

        Assert.False(expanded);
        Assert.True(cut.Find("[data-part=panel]").HasAttribute("inert"));
        Assert.DoesNotContain("tb-accordion__item--expanded", cut.Find("[data-part=item]").ClassList);
    }

    [Fact]
    public async Task Click_ShouldCountTheOpeningOnceTheOtherItemHasClosed_WhenItsHandlerIsSlow()
    {
        var closed = new TaskCompletionSource();
        var cut = Render<TbAccordion>(parameters => parameters
            .AddChildContent<TbAccordionItem>(item => item.Add(i => i.Title, "Warranty").Add(i => i.Expanded, true)
                .Add(i => i.ExpandedChanged, (bool _) => closed.Task))
            .AddChildContent<TbAccordionItem>(item => item.Add(i => i.Title, "Returns")));
        string? Commits() => cut.FindAll("[data-part=trigger]")[1].GetAttribute("data-commits");

        cut.FindAll("[data-part=trigger]")[1].Click();
        var pending = Commits();
        await cut.InvokeAsync(closed.SetResult);

        Assert.Equal(("0", "1"), (pending, Commits()));
    }

    [Fact]
    public async Task Click_ShouldCountTheToggleOnceExpandedChangedHasFinished_WhenTheHandlerIsSlow()
    {
        var changed = new TaskCompletionSource();
        var cut = Render<TbAccordionItem>(parameters => parameters.Add(item => item.Title, "Warranty")
            .Add(item => item.ExpandedChanged, (bool _) => changed.Task));

        cut.Find("[data-part=trigger]").Click();
        var pending = cut.Find("[data-part=trigger]").GetAttribute("data-commits");
        await cut.InvokeAsync(changed.SetResult);

        Assert.Equal(("0", "1"), (pending, cut.Find("[data-part=trigger]").GetAttribute("data-commits")));
    }

    [Fact]
    public void Render_ShouldMarkTheItemOpeningOrClosing_WhenItsHeaderOrItsParentMovesIt()
    {
        var cut = Render<TbAccordionItem>(parameters => parameters.Add(item => item.Title, "Warranty")
            .Add(item => item.Expanded, true));
        var item = cut.Find("[data-part=item]");
        Assert.Equal("open", item.GetAttribute("data-state"));

        cut.Find("[data-part=trigger]").Click();
        Assert.Equal("closing", item.GetAttribute("data-state"));
        cut.Render(parameters => parameters.Add(state => state.Expanded, false));
        Assert.Equal("closing", item.GetAttribute("data-state"));
        cut.Render(parameters => parameters.Add(state => state.Expanded, true));

        // accordion.js marks it open or closed once the panel stops, which bUnit has no browser to do.
        Assert.Equal("opening", item.GetAttribute("data-state"));
    }

    [Fact]
    public void Render_ShouldKeepAClickedItemOpen_WhenTheParentRendersAgainWithTheOldValue()
    {
        var cut = Render<TbAccordionItem>(parameters => parameters.Add(item => item.Title, "Warranty"));
        cut.Find("[data-part=trigger]").Click();

        cut.Render(parameters => parameters.Add(item => item.Expanded, false).Add(item => item.Disabled, false));

        Assert.Equal("true", cut.Find("[data-part=trigger]").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Render_ShouldHideAClosedPanelUntilFound_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbAccordion>(parameters => parameters.Add(accordion => accordion.Multiple, true)
            .Add(accordion => accordion.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbAccordionItem>(0);
                builder.AddAttribute(1, nameof(TbAccordionItem.Title), "Sizing");
                builder.AddAttribute(2, nameof(TbAccordionItem.Expanded), true);
                builder.CloseComponent();
                builder.OpenComponent<TbAccordionItem>(3);
                builder.AddAttribute(4, nameof(TbAccordionItem.Title), "Care");
                builder.CloseComponent();
            })));

        var panels = cut.FindAll("[data-part=panel]");
        Assert.Equal([null, "until-found"], panels.Select(panel => panel.GetAttribute("hidden")));
        Assert.All(panels, panel => Assert.False(panel.HasAttribute("inert")));
        Assert.All(cut.FindAll("[data-part=trigger]"), trigger => Assert.False(trigger.HasAttribute("data-ready")));
        Assert.True(cut.Find("[data-part=accordion]").HasAttribute("data-multiple"));
    }

    [Fact]
    public void Render_ShouldKeepADisabledItemsPanelOutOfFind_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbAccordionItem>(parameters => parameters.Add(item => item.Title, "Care")
            .Add(item => item.Disabled, true));

        var panel = cut.Find("[data-part=panel]");
        Assert.False(panel.HasAttribute("hidden"));
        Assert.True(panel.HasAttribute("inert"));
    }

    [Fact]
    public void Render_ShouldUseTheHeadingLevelAndTitleContent_WhenGiven()
    {
        var cut = Render<TbAccordion>(parameters => parameters
            .Add(accordion => accordion.HeadingLevel, 2)
            .Add(accordion => accordion.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbAccordionItem>(0);
                builder.AddAttribute(1, nameof(TbAccordionItem.Title), "Ignored");
                builder.AddAttribute(2, nameof(TbAccordionItem.TitleContent),
                    (RenderFragment)(title => title.AddMarkupContent(0, "<strong>Sizes</strong>")));
                builder.CloseComponent();
            })));

        Assert.Equal("h2", cut.Find("[data-part=heading]").LocalName);
        Assert.Equal("Sizes", cut.Find("[data-part=trigger] strong").TextContent);
        Assert.DoesNotContain("Ignored", cut.Markup);
    }

    [Fact]
    public void Render_ShouldThrow_WhenGivenAHeadingLevelOutsideOneToSix()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Render<TbAccordion>(parameters => parameters.Add(accordion => accordion.HeadingLevel, 7)));
    }

    [Fact]
    public void Render_ShouldDisableTheTrigger_WhenDisabledIsSet()
    {
        var cut = Render<TbAccordionItem>(parameters => parameters
            .Add(item => item.Title, "Warranty")
            .Add(item => item.Disabled, true));

        Assert.True(cut.Find("[data-part=trigger]").HasAttribute("disabled"));
    }

    [Fact]
    public void Render_ShouldNotRenderAgain_WhenItsScriptAttaches()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/accordion.js");
        module.SetupModule("attachAccordion", _ => true);

        var cut = RenderAccordion();

        cut.WaitForAssertion(() => module.VerifyInvoke("attachAccordion"));
        Assert.Equal(1, cut.RenderCount);
    }

    [Fact]
    public async Task Dispose_ShouldDetachTheKeyboardScript_WhenTheAccordionGoesAway()
    {
        var handle = JSInterop.SetupModule("./_content/Trailblazor/accordion.js")
            .SetupModule("attachAccordion", _ => true);
        handle.SetupVoid("dispose").SetVoidResult();
        RenderAccordion();

        await DisposeComponentsAsync();

        handle.VerifyInvoke("dispose");
    }

    [Fact]
    public void Render_ShouldPutTheHeaderActionsBesideTheHeadingAndOutOfItsButton_WhenGivenThem()
    {
        var cut = Render<TbAccordionItem>(parameters => parameters.Add(item => item.Title, "Day one")
            .Add(item => item.HeaderActions, (RenderFragment)(actions => actions.AddMarkupContent(0,
                "<button type=\"button\">Delete day one</button>"))));

        var header = cut.Find("[data-part=header]");
        Assert.Equal(["heading", "actions"], header.Children.Select(child => child.GetAttribute("data-part")));
        Assert.Equal("Delete day one", header.QuerySelector("[data-part=actions] button")!.TextContent);
        Assert.Equal("Day one", cut.Find("[data-part=trigger]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldLeaveTheHeadingOnItsOwn_WhenNoHeaderActionsAreGiven()
    {
        var cut = Render<TbAccordionItem>(parameters => parameters.Add(item => item.Title, "Day one"));

        Assert.Empty(cut.FindAll("[data-part=header]"));
        Assert.Equal("item", cut.Find("[data-part=heading]").ParentElement!.GetAttribute("data-part"));
    }

    [Fact]
    public void Click_ShouldOpenAndCloseTheItemUnderAnH3_WhenItIsOutsideAnAccordion()
    {
        var cut = Render<TbAccordionItem>(parameters => parameters.Add(item => item.Title, "Notes")
            .AddChildContent("Notes content"));

        Assert.Equal("h3", cut.Find("[data-part=heading]").LocalName);
        cut.Find("[data-part=trigger]").Click();
        Assert.Equal("true", cut.Find("[data-part=trigger]").GetAttribute("aria-expanded"));
        cut.Find("[data-part=trigger]").Click();
        Assert.Equal("false", cut.Find("[data-part=trigger]").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Render_ShouldUseTheItemsOwnHeadingLevel_WhenItGivesOneInsideAnAccordionOrOnItsOwn()
    {
        var cut = Render<TbAccordion>(parameters => parameters.Add(accordion => accordion.HeadingLevel, 2)
            .Add(accordion => accordion.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbAccordionItem>(0);
                builder.AddAttribute(1, nameof(TbAccordionItem.Title), "Day one");
                builder.AddAttribute(2, nameof(TbAccordionItem.ChildContent), (RenderFragment)(panel =>
                {
                    panel.OpenComponent<TbAccordionItem>(0);
                    panel.AddAttribute(1, nameof(TbAccordionItem.Title), "Gear list");
                    panel.AddAttribute(2, nameof(TbAccordionItem.HeadingLevel), 5);
                    panel.CloseComponent();
                }));
                builder.CloseComponent();
                builder.OpenComponent<TbAccordionItem>(10);
                builder.AddAttribute(11, nameof(TbAccordionItem.Title), "Day two");
                builder.AddAttribute(12, nameof(TbAccordionItem.HeadingLevel), 4);
                builder.CloseComponent();
            })));

        Assert.Equal(["h2", "h5", "h4"], cut.FindAll("[data-part=heading]").Select(heading => heading.LocalName));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void Render_ShouldThrow_WhenGivenAnItemHeadingLevelOutsideOneToSix(int level) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Render<TbAccordionItem>(parameters => parameters
            .Add(item => item.Title, "Day one").Add(item => item.HeadingLevel, level)));

    [Fact]
    public void Click_ShouldLeaveTheItemAroundItOpen_WhenAnItemInItsPanelOpens()
    {
        var cut = Render<TbAccordion>(parameters => parameters.Add(accordion => accordion.ChildContent,
            (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbAccordionItem>(0);
                builder.AddAttribute(1, nameof(TbAccordionItem.Title), "Day one");
                builder.AddAttribute(2, nameof(TbAccordionItem.Expanded), true);
                builder.AddAttribute(3, nameof(TbAccordionItem.ChildContent), (RenderFragment)(panel =>
                {
                    panel.OpenComponent<TbAccordionItem>(0);
                    panel.AddAttribute(1, nameof(TbAccordionItem.Title), "Gear list");
                    panel.CloseComponent();
                }));
                builder.CloseComponent();
            })));

        cut.FindAll("[data-part=trigger]")[1].Click();

        Assert.Equal(["true", "true"],
            cut.FindAll("[data-part=trigger]").Select(trigger => trigger.GetAttribute("aria-expanded")));
    }

    private IRenderedComponent<TbAccordion> RenderAccordion(Action<string, bool>? onChanged = null,
        bool multiple = false, bool firstExpanded = false, bool secondExpanded = false) =>
        Render<TbAccordion>(parameters => parameters
            .Add(accordion => accordion.Multiple, multiple)
            .Add(accordion => accordion.ChildContent, (RenderFragment)(builder =>
            {
                AddItem(builder, 0, "Shipping options", "Shipping content", firstExpanded, onChanged);
                AddItem(builder, 10, "Return policy", "Returns content", secondExpanded, onChanged);
            })));

    private void AddItem(RenderTreeBuilder builder, int sequence, string title, string content, bool expanded,
        Action<string, bool>? onChanged)
    {
        builder.OpenComponent<TbAccordionItem>(sequence);
        builder.AddAttribute(sequence + 1, nameof(TbAccordionItem.Title), title);
        builder.AddAttribute(sequence + 2, nameof(TbAccordionItem.Expanded), expanded);
        builder.AddAttribute(sequence + 3, nameof(TbAccordionItem.ExpandedChanged),
            EventCallback.Factory.Create<bool>(this, value => onChanged?.Invoke(title, value)));
        builder.AddAttribute(sequence + 4, nameof(TbAccordionItem.ChildContent),
            (RenderFragment)(panel => panel.AddContent(0, content)));
        builder.CloseComponent();
    }
}
