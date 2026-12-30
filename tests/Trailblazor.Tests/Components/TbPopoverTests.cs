using Microsoft.JSInterop;
using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Primitives;

namespace Trailblazor.Tests.Components;

public class TbPopoverTests : BunitContext
{
    public TbPopoverTests()
    {
        this.AddTrailblazor();
    }

    [Fact]
    public void Render_ShouldShowTheIconBeforeTheLabel_WhenGivenBoth()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters")
            .Add(popover => popover.Icon, BuiltInIcons.Plus).AddChildContent("Pick the trails to show."));

        var trigger = cut.Find("[data-part=trigger]");
        Assert.Equal("Filters", trigger.TextContent.Trim());
        Assert.NotNull(trigger.QuerySelector("[data-part=start] svg"));
        Assert.Null(trigger.GetAttribute("aria-label"));
    }

    [Fact]
    public void Render_ShouldNameTheIconTriggerWithTheAriaLabel_WhenAnIconIsSet()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.AriaLabel, "Filters")
            .Add(popover => popover.Icon, new Icon("<path d=\"M4 4h16v16H4z\" />")).AddChildContent("Options"));

        Assert.Equal("Filters", cut.Find("[data-part=trigger]").GetAttribute("aria-label"));
    }

    [Fact]
    public void AttachOnFirstUse_ShouldStartTheScriptOnlyOnceTheTriggerTakesFocus_WhenSet()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters")
            .Add(popover => popover.AttachOnFirstUse, true).AddChildContent("Options"));
        Assert.Empty(JSInterop.Invocations["createPopover"]);
        var trigger = cut.Find("[data-part=trigger]");
        Assert.True(trigger.HasAttribute("data-attach-on-use"));
        Assert.Equal(2, trigger.Attributes.Count(attribute =>
            attribute.Name is "blazor:onfocus" or "blazor:onpointerenter"));
        Assert.Equal(cut.Find("[data-part=panel]").Id, trigger.GetAttribute("popovertarget"));

        trigger.Focus();

        Assert.Single(JSInterop.Invocations["createPopover"]);
        Assert.False(cut.Find("[data-part=trigger]").HasAttribute("data-attach-on-use"));
        // The trigger listened for its first use only, so later focus and hovers stay in the browser.
        Assert.DoesNotContain(cut.Find("[data-part=trigger]").Attributes, attribute =>
            attribute.Name is "blazor:onfocus" or "blazor:onpointerenter");
    }

    [Fact]
    public void Render_ShouldPassTheOffsetAndSetTheWidthAndHeight_WhenGivenThem()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters")
            .Add(popover => popover.Offset, 12).Add(popover => popover.MatchTriggerWidth, true)
            .Add(popover => popover.MaxHeight, "20rem").Add(popover => popover.Style, "color: red")
            .AddChildContent("Options"));

        var options = (AnchoredPositionOptions)JSInterop.Invocations["createPopover"].Single().Arguments[2]!;
        Assert.Equal(12, options.Offset);
        Assert.Contains("tb-popover__panel--match-width", cut.Find("[data-part=panel]").ClassList);
        Assert.Equal("--_tb-popover-max-height: 20rem; color: red", cut.Find(".tb-popover").GetAttribute("style"));
    }

    [Fact]
    public void Render_ShouldAttachTheScriptAgain_WhenTheOffsetChanges()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters")
            .AddChildContent("Options"));

        cut.Render(parameters => parameters.Add(popover => popover.Offset, 4));

        Assert.Equal([8d, 4d], JSInterop.Invocations["createPopover"]
            .Select(call => ((AnchoredPositionOptions)call.Arguments[2]!).Offset));
    }

    [Fact]
    public void AttachOnFirstUse_ShouldStartTheScript_WhenThePointerReachesTheTrigger()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters")
            .Add(popover => popover.AttachOnFirstUse, true).AddChildContent("Options"));

        cut.Find("[data-part=trigger]").PointerEnter();

        Assert.Single(JSInterop.Invocations["createPopover"]);
    }

    [Fact]
    public void AttachOnFirstUse_ShouldStartTheScript_WhenTheTriggerIsClickedWithoutFocus()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters")
            .Add(popover => popover.AttachOnFirstUse, true).AddChildContent("Options"));

        cut.Find("[data-part=trigger]").Click();

        Assert.Single(JSInterop.Invocations["createPopover"]);
    }

    [Fact]
    public void AttachOnFirstUse_ShouldStartTheScriptAndOpen_WhenTheParentOpensItBeforeUse()
    {
        var handle = JSInterop.SetupModule("./_content/Trailblazor/popover.js").SetupModule("createPopover", _ => true);
        handle.SetupVoid("setOpen", _ => true);
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters")
            .Add(popover => popover.AttachOnFirstUse, true).AddChildContent("Options"));

        cut.Render(parameters => parameters.Add(popover => popover.Open, true));

        Assert.Single(JSInterop.Invocations["createPopover"]);
        Assert.Equal([true], handle.Invocations["setOpen"].Select(call => call.Arguments[0]));
        Assert.False(cut.Find("[data-part=trigger]").HasAttribute("data-attach-on-use"));
    }

    [Fact]
    public void AttachOnFirstUse_ShouldStartTheScript_WhenTurnedOffBeforeUse()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters")
            .Add(popover => popover.AttachOnFirstUse, true).AddChildContent("Options"));

        cut.Render(parameters => parameters.Add(popover => popover.AttachOnFirstUse, false));

        Assert.Single(JSInterop.Invocations["createPopover"]);
    }

    [Fact]
    public void Render_ShouldThrow_WhenAnIconTriggerHasABlankLabelAndNoAriaLabel()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbPopover>(parameters => parameters
            .Add(popover => popover.Label, " ")
            .Add(popover => popover.Icon, new Icon("<path d=\"M4 4h16v16H4z\" />"))));

        Assert.Contains("AriaLabel", error.Message);
    }

    [Fact]
    public void Render_ShouldWireTheTriggerToANamedPanel_WhenGivenALabelAndTitle()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters")
            .Add(popover => popover.Title, "Filter the report").AddChildContent("Options"));

        var trigger = cut.Find("[data-part=trigger]");
        var panel = cut.Find("[data-part=panel]");
        Assert.Equal("Filters", trigger.TextContent.Trim());
        Assert.Equal(("dialog", panel.Id, panel.Id, "false"), (trigger.GetAttribute("aria-haspopup"),
            trigger.GetAttribute("popovertarget"), trigger.GetAttribute("aria-controls"),
            trigger.GetAttribute("aria-expanded")));
        Assert.Equal(("auto", "dialog"), (panel.GetAttribute("popover"), panel.GetAttribute("role")));
        Assert.Equal(cut.Find("[data-part=title]").Id, panel.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Render_ShouldNameThePanelByTheGivenElement_WhenPanelLabelledByIsSetWithoutATitle()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Shortcuts")
            .Add(popover => popover.PanelLabelledBy, "shortcuts-heading"));

        Assert.Equal("shortcuts-heading", cut.Find("[data-part=panel]").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Render_ShouldNameThePanelByItsTitle_WhenPanelLabelledByIsSetToo()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Shortcuts")
            .Add(popover => popover.Title, "Keyboard shortcuts").Add(popover => popover.PanelLabelledBy, "elsewhere"));

        Assert.Equal(cut.Find("[data-part=title]").Id, cut.Find("[data-part=panel]").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Render_ShouldNameThePanelAfterTheTrigger_WhenThereIsNoTitle()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Shortcuts"));

        Assert.Equal(cut.Find("[data-part=trigger]").Id, cut.Find("[data-part=panel]").GetAttribute("aria-labelledby"));
        Assert.Empty(cut.FindAll("[data-part=title]"));
    }

    [Fact]
    public void Render_ShouldHandTheTriggerAttributesToACustomTrigger_WhenTriggerIsSet()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Trigger,
            (RenderFragment<PopoverTrigger>)(trigger => builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddMultipleAttributes(1, trigger.Attributes);
                builder.AddContent(2, "Ada");
                builder.CloseElement();
            })));

        var button = cut.Find("button");
        Assert.Equal("Ada", button.TextContent);
        Assert.Equal(cut.Find("[data-part=panel]").Id, button.GetAttribute("aria-controls"));
        Assert.Equal("trigger", button.GetAttribute("data-part"));
    }

    [Fact]
    public void Render_ShouldPutAGivenIdOnTheTriggerAndNameThePanelByIt_WhenThePopoverHasOne()
    {
        var cut = Render<TbPopover>(parameters => parameters.AddUnmatched("id", "help").Add(popover => popover.Label,
            "Help"));

        Assert.Equal("trigger", Assert.Single(cut.FindAll("#help")).GetAttribute("data-part"));
        Assert.Equal("help", cut.Find("[data-part=panel]").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Render_ShouldDisableTheTrigger_WhenThePopoverIsDisabled()
    {
        var builtIn = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Help")
            .Add(popover => popover.Disabled, true));
        var custom = Render<TbPopover>(parameters => parameters.Add(popover => popover.Disabled, true)
            .Add(popover => popover.Trigger, (RenderFragment<PopoverTrigger>)(trigger => builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddMultipleAttributes(1, trigger.Attributes);
                builder.CloseElement();
            })));

        Assert.True(builtIn.Find("[data-part=trigger]").HasAttribute("disabled"));
        Assert.True(custom.Find("button").HasAttribute("disabled"));
    }

    [Theory]
    [InlineData("Help", null)]
    [InlineData(null, "Help")]
    public void Render_ShouldKeepTheTriggerATabStopAndSayWhy_WhenDisabledWithAReason(string? label, string? ariaLabel)
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, label)
            .Add(popover => popover.AriaLabel, ariaLabel).Add(popover => popover.Icon, new Icon("<path />"))
            .Add(popover => popover.Disabled, true).Add(popover => popover.DisabledReason, "Sign in first."));

        var trigger = cut.Find("[data-part=trigger]");
        Assert.Equal((false, "true"), (trigger.HasAttribute("disabled"), trigger.GetAttribute("aria-disabled")));
        Assert.False(trigger.HasAttribute("popovertarget"));
        Assert.Equal("Sign in first.", cut.Tb().Button("Help").DisabledReason);

        cut.Render(parameters => parameters.Add(popover => popover.Disabled, false));

        Assert.Equal(cut.Find("[data-part=panel]").Id, cut.Find("[data-part=trigger]").GetAttribute("popovertarget"));
        Assert.Null(cut.Tb().Button("Help").DisabledReason);
    }

    [Fact]
    public void Render_ShouldDisableATbButtonTrigger_WhenItTakesOnlyTheTriggerAttributes()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Disabled, true)
            .Add(popover => popover.Trigger, (RenderFragment<PopoverTrigger>)(trigger => builder =>
            {
                builder.OpenComponent<TbButton>(0);
                builder.AddMultipleAttributes(1, trigger.Attributes);
                builder.CloseComponent();
            })));

        Assert.True(cut.Find("[data-part=trigger]").HasAttribute("disabled"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenThereIsNoLabelOrTrigger()
    {
        Assert.Throws<InvalidOperationException>(() => Render<TbPopover>());
    }

    [Theory]
    [InlineData(Placement.Bottom, PlacementAlign.Start, "Bottom", "Start")]
    [InlineData(Placement.Top, PlacementAlign.Center, "Top", "Center")]
    [InlineData(Placement.Start, PlacementAlign.End, "Start", "End")]
    [InlineData(Placement.End, PlacementAlign.Start, "End", "Start")]
    public void Render_ShouldSetUpThePanelOnTheRequestedSide_WhenGivenAPlacementAndAlignment(Placement placement,
        PlacementAlign align, string side, string alignment)
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/popover.js");
        module.SetupModule("createPopover", _ => true);

        Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters")
            .Add(popover => popover.Placement, placement).Add(popover => popover.Align, align));

        var options = Assert.IsType<AnchoredPositionOptions>(module.VerifyInvoke("createPopover").Arguments[2]);
        Assert.Equal(side, options.Side.ToString());
        Assert.Equal(alignment, options.Align.ToString());
    }

    [Fact]
    public async Task Toggle_ShouldTellTheParent_WhenTheBrowserOpensOrClosesThePanel()
    {
        var states = new List<bool>();
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters")
            .Add(popover => popover.OpenChanged, (bool open) => states.Add(open)));

        await cut.InvokeAsync(() => cut.Instance.OnToggleAsync(true));
        await cut.InvokeAsync(() => cut.Instance.OnToggleAsync(true));
        await cut.InvokeAsync(() => cut.Instance.OnToggleAsync(false));

        Assert.Equal([true, false], states);
    }

    [Fact]
    public void Placement_ShouldAttachTheScriptAgainWithTheNewOptions_WhenPlacementAlignOrOpenOnHoverChanges()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/popover.js");
        module.SetupModule("createPopover", _ => true).Mode = JSRuntimeMode.Loose;
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters")
            .AddChildContent("Options"));

        cut.Render(parameters => parameters.Add(popover => popover.Placement, Placement.Top));
        cut.Render(parameters => parameters.Add(popover => popover.Placement, Placement.Top));
        cut.Render(parameters => parameters.Add(popover => popover.Align, PlacementAlign.End));
        cut.Render(parameters => parameters.Add(popover => popover.OpenOnHover, true));

        var calls = module.Invocations["createPopover"];
        Assert.Equal(4, calls.Count);
        Assert.Equal(AnchorSide.Top, ((AnchoredPositionOptions)calls[1].Arguments[2]!).Side);
        Assert.Equal(Anchors.Align(PlacementAlign.End), ((AnchoredPositionOptions)calls[2].Arguments[2]!).Align);
        Assert.Equal(true, calls[3].Arguments[3]);
    }

    [Fact]
    public void ShowArrow_ShouldMoveTheContentIntoABodyBesideAnArrow_WhenSet()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Elevation")
            .Add(popover => popover.Title, "Elevation gain").Add(popover => popover.ShowArrow, true)
            .AddChildContent("<p>About 800 m.</p>"));

        var panel = cut.Find("[data-part=panel]");
        Assert.Contains("tb-popover__panel--arrow", panel.ClassList);
        Assert.Equal(["body", "arrow"], panel.Children.Select(child => child.GetAttribute("data-part")));
        var body = panel.Children[0];
        Assert.Equal(("tb-popover__body", "-1"), (body.ClassName, body.GetAttribute("tabindex")));
        Assert.Equal(["title", null], body.Children.Select(child => child.GetAttribute("data-part")));
        Assert.Equal("tb-popover__arrow", panel.Children[1].ClassName);
    }

    [Fact]
    public void ShowArrow_ShouldLeaveTheContentInThePanel_WhenNotSet()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Elevation")
            .Add(popover => popover.Title, "Elevation gain").AddChildContent("<p>About 800 m.</p>"));

        var panel = cut.Find("[data-part=panel]");
        Assert.DoesNotContain("tb-popover__panel--arrow", panel.ClassList);
        Assert.Equal(["title", null], panel.Children.Select(child => child.GetAttribute("data-part")));
    }

    [Fact]
    public void ShowArrow_ShouldAttachTheScriptAgainWithRoomForTheArrow_WhenTurnedOn()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Elevation")
            .Add(popover => popover.Offset, 4).AddChildContent("About 800 m."));

        cut.Render(parameters => parameters.Add(popover => popover.ShowArrow, true));

        Assert.Equal([4d, 11d], JSInterop.Invocations["createPopover"]
            .Select(call => ((AnchoredPositionOptions)call.Arguments[2]!).Offset));
    }

    [Fact]
    public void Anchor_ShouldLeaveOutTheTriggerAndNameThePanelByItsTitle_WhenThePopoverHasNoTrigger()
    {
        var cut = Render<TbPopover>(parameters => parameters
            .Add(popover => popover.Anchor, new ElementReference("cell"))
            .Add(popover => popover.Title, "Closure details").Add(popover => popover.OpenChanged, (bool _) => { })
            .AddChildContent("Closed for repairs."));

        Assert.Empty(cut.FindAll("[data-part=trigger], button"));
        Assert.Contains("tb-popover--anchored", cut.Find(".tb-popover").ClassList);
        Assert.Equal(cut.Find("[data-part=title]").Id, cut.Find("[data-part=panel]").GetAttribute("aria-labelledby"));
        var anchor = Assert.IsType<PopoverAnchor>(JSInterop.Invocations["createPopover"].Single().Arguments[6]);
        Assert.Equal("cell", anchor.Element?.Id);
        Assert.Null(anchor.Point);
    }

    [Fact]
    public void Anchor_ShouldPutAGivenIdOnThePanelAndNameItByPanelLabelledBy_WhenThePopoverHasNoTrigger()
    {
        var cut = Render<TbPopover>(parameters => parameters.AddUnmatched("id", "closure")
            .Add(popover => popover.Anchor, new ElementReference("cell"))
            .Add(popover => popover.PanelLabelledBy, "closure-heading")
            .Add(popover => popover.OpenChanged, (bool _) => { }));

        var panel = cut.Find("[data-part=panel]");
        Assert.Equal(("closure", "closure-heading"), (panel.Id, panel.GetAttribute("aria-labelledby")));
    }

    [Fact]
    public void AnchorPoint_ShouldPassThePointWithTheElementAndKeepThePanelsOwnWidth_WhenBothAreSet()
    {
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.AnchorPoint, new(120, 340))
            .Add(popover => popover.Anchor, new ElementReference("map")).Add(popover => popover.Title, "Mark this spot")
            .Add(popover => popover.MatchTriggerWidth, true).Add(popover => popover.OpenChanged, (bool _) => { }));

        var anchor = Assert.IsType<PopoverAnchor>(JSInterop.Invocations["createPopover"].Single().Arguments[6]);
        Assert.Equal("map", anchor.Element?.Id);
        Assert.Equal(new ViewportPoint(120, 340), anchor.Point);
        Assert.DoesNotContain("tb-popover__panel--match-width", cut.Find("[data-part=panel]").ClassList);
    }

    [Fact]
    public void Anchor_ShouldMoveThePanelBeforeOpeningItWithoutAttachingAgain_WhenTheAppCapturesTheElementLater()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/popover.js");
        var handle = module.SetupModule("createPopover", _ => true);
        handle.Mode = JSRuntimeMode.Loose;
        // An element the app captures in the same render as the popover is still a reference without an id here.
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Anchor, default(ElementReference))
            .Add(popover => popover.Title, "Closure details").Add(popover => popover.OpenChanged, (bool _) => { }));

        cut.Render(parameters => parameters.Add(popover => popover.Anchor, new ElementReference("cell"))
            .Add(popover => popover.Open, true));

        var first = Assert.IsType<PopoverAnchor>(module.Invocations["createPopover"].Single().Arguments[6]);
        Assert.Null(first.Element);
        Assert.Equal(["setAnchor", "setOpen"], handle.Invocations.Select(call => call.Identifier));
        Assert.Equal("cell", ((PopoverAnchor)handle.Invocations["setAnchor"].Single().Arguments[0]!).Element?.Id);
    }

    [Fact]
    public void Render_ShouldThrow_WhenThePopoverHasNoTriggerAndNothingNamesItsPanel()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbPopover>(parameters => parameters
            .Add(popover => popover.AnchorPoint, new(10, 10))));

        Assert.Contains("PanelLabelledBy", error.Message);
    }

    [Fact]
    public void Render_ShouldThrow_WhenItOpensOnHoverWithoutATrigger()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbPopover>(parameters => parameters
            .Add(popover => popover.Anchor, new ElementReference("cell")).Add(popover => popover.Title, "Details")
            .Add(popover => popover.OpenOnHover, true)));

        Assert.Contains("OpenOnHover", error.Message);
    }

    [Fact]
    public void Render_ShouldThrow_WhenThePopoverHasNoTriggerAndNoOpenChanged()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbPopover>(parameters => parameters
            .Add(popover => popover.Anchor, new ElementReference("cell")).Add(popover => popover.Title, "Details")
            .Add(popover => popover.Open, true)));

        Assert.Contains("OpenChanged", error.Message);
    }

    [Fact]
    public void Placement_ShouldCloseThePanelFirst_WhenTheParentClosesItAlongWithAPlacementChange()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/popover.js");
        var handle = module.SetupModule("createPopover", _ => true);
        handle.Mode = JSRuntimeMode.Loose;
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters")
            .Add(popover => popover.Open, true).Add(popover => popover.OpenChanged, (bool _) => { })
            .AddChildContent("Options"));

        cut.Render(parameters => parameters.Add(popover => popover.Open, false)
            .Add(popover => popover.Placement, Placement.Top));

        var calls = handle.Invocations.Select(call => (call.Identifier, call.Arguments.FirstOrDefault())).ToList();
        var closed = calls.IndexOf(("setOpen", false));
        Assert.True(closed >= 0, "The parent's close didn't reach the script.");
        Assert.True(closed < calls.IndexOf(("dispose", null)), "The old script was disposed before it closed.");
    }
}
