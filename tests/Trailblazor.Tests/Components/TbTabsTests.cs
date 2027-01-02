using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Trailblazor.Tests.Components;

public class TbTabsTests : BunitContext
{
    public TbTabsTests()
    {
        this.AddTrailblazor();
    }

    [Fact]
    public void Render_ShouldLinkEachTabToItsPanel_WhenCalled()
    {
        var cut = RenderTabs(active: 1);

        var list = cut.Find("[role=tablist]");
        Assert.Equal("Product", list.GetAttribute("aria-label"));
        var tabs = cut.FindAll("[role=tab]");
        Assert.Equal(["Overview", "Specs", "Reviews"], tabs.Select(tab => tab.TextContent));
        Assert.Equal(["false", "true", "false"], tabs.Select(tab => tab.GetAttribute("aria-selected")));
        Assert.Equal(["-1", "0", "-1"], tabs.Select(tab => tab.GetAttribute("tabindex")));
        var panel = cut.Find("[role=tabpanel]");
        Assert.Equal("Specs panel", panel.TextContent.Trim());
        Assert.Equal(panel.Id, tabs[1].GetAttribute("aria-controls"));
        Assert.Equal(tabs[1].Id, panel.GetAttribute("aria-labelledby"));
        Assert.Null(tabs[0].GetAttribute("aria-controls"));
    }

    [Fact]
    public void Render_ShouldListTheTabs_WhenRenderedStatically()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderTabs();

        Assert.Equal(3, cut.FindAll("[role=tab]").Count);
        Assert.Equal("Overview panel", cut.Find("[role=tabpanel]").TextContent.Trim());
    }

    [Fact]
    public void Click_ShouldSelectTheTabAndRaiseActiveIndexChanged_WhenAnotherTabIsClicked()
    {
        int? selected = null;
        var cut = RenderTabs(changed: index => selected = index);

        cut.FindAll("[role=tab]")[2].Click();

        Assert.Equal(2, selected);
        Assert.Equal("Reviews panel", cut.Find("[role=tabpanel]").TextContent.Trim());
        Assert.Single(cut.FindAll("[role=tabpanel]"));
    }

    [Fact]
    public void Render_ShouldKeepSelectionFromAClick_WhenTheParentRendersAgainWithTheSameIndex()
    {
        var cut = RenderTabs();
        cut.FindAll("[role=tab]")[1].Click();

        cut.Render(parameters => parameters.Add(tabs => tabs.ActiveIndex, 0).Add(tabs => tabs.Centered, true));
        Assert.Equal("Specs panel", cut.Find("[role=tabpanel]").TextContent.Trim());

        cut.Render(parameters => parameters.Add(tabs => tabs.ActiveIndex, 2));
        Assert.Equal("Reviews panel", cut.Find("[role=tabpanel]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldKeepVisitedPanelsHidden_WhenKeepAliveIsSet()
    {
        var cut = RenderTabs(keepAlive: true);

        cut.FindAll("[role=tab]")[1].Click();
        cut.FindAll("[role=tab]")[0].Click();

        var panels = cut.FindAll("[role=tabpanel]");
        Assert.Equal(["Overview panel", "Specs panel"], panels.Select(panel => panel.TextContent.Trim()));
        Assert.False(panels[0].HasAttribute("hidden"));
        Assert.True(panels[1].HasAttribute("hidden"));
        Assert.Equal(panels[1].Id, cut.FindAll("[role=tab]")[1].GetAttribute("aria-controls"));
    }

    [Fact]
    public void Render_ShouldRenderEveryPanelHiddenUnlessItsTabIsSelected_WhenRenderAllPanelsIsSet()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.RenderAllPanels, true)
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
            {
                AddTab(builder, 0, "Overview", "Overview panel");
                AddTab(builder, 10, "Specs", "Specs panel");
            })));

        var panels = cut.FindAll("[role=tabpanel]");
        Assert.Equal(["Overview panel", "Specs panel"], panels.Select(panel => panel.TextContent.Trim()));
        Assert.Equal([false, true], panels.Select(panel => panel.HasAttribute("hidden")));
        Assert.Equal(panels.Select(panel => panel.Id),
            cut.FindAll("[role=tab]").Select(tab => tab.GetAttribute("aria-controls")));
    }

    [Fact]
    public void Render_ShouldRenderEveryPanelHiddenUntilFound_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            AddTab(builder, 0, "Overview", "Overview panel");
            AddTab(builder, 10, "Specs", "Specs panel");
            AddTab(builder, 20, "Pricing", "Pricing panel", disabled: true);
        })));

        var panels = cut.FindAll("[role=tabpanel]");
        Assert.Equal(["Overview panel", "Specs panel", "Pricing panel"], panels.Select(panel => panel.TextContent.Trim()));
        Assert.Equal([null, "until-found", ""], panels.Select(panel => panel.GetAttribute("hidden")));
        Assert.Equal(["0", null, null], panels.Select(panel => panel.GetAttribute("tabindex")));
        Assert.Equal(panels.Select(panel => panel.Id),
            cut.FindAll("[role=tab]").Select(tab => tab.GetAttribute("aria-controls")));
        Assert.All(cut.FindAll("[role=tab]"), tab => Assert.False(tab.HasAttribute("data-ready")));
    }

    [Fact]
    public void Render_ShouldPutTheHeaderAttributesOnTheTabUnderItsOwnAndFollowThem_WhenATabHasSome()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, HeaderAttributesTab("first")));
        Assert.Equal("first", cut.Find("[role=tab]").GetAttribute("data-tour"));
        Assert.False(cut.Find("[role=tabpanel]").HasAttribute("data-tour"));

        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, HeaderAttributesTab("second")));

        Assert.Equal("second", cut.Find("[role=tab]").GetAttribute("data-tour"));
    }

    [Fact]
    public void Render_ShouldPutTheHeaderClassOnTheTabAndFollowIt_WhenATabHasOne()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, HeaderClassTab("attention")));
        Assert.Equal(["tb-tabs__tab", "attention"], cut.Find("[role=tab]").ClassList);
        Assert.DoesNotContain("attention", cut.Find("[role=tabpanel]").ClassList);

        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, HeaderClassTab(null)));

        Assert.Equal(["tb-tabs__tab"], cut.Find("[role=tab]").ClassList);
    }

    [Fact]
    public async Task Error_ShouldDescribeTheTabWithoutRenamingIt_WhenATabHasOne()
    {
        var cut = Render<TbTabs>(parameters =>
            parameters.Add(tabs => tabs.ChildContent, ErrorTab("2 fields need attention")));

        var tab = cut.FindAll("[role=tab]")[1];
        Assert.Contains("tb-tabs__tab--error", tab.ClassList);
        Assert.NotNull(tab.QuerySelector("[data-part=error-icon][aria-hidden=true]"));
        Assert.Equal("2 fields need attention", cut.Find($"#{tab.GetAttribute("aria-describedby")}").TextContent);
        var tooltip = tab.QuerySelector("[data-holder-focus] > [data-part=tooltip][aria-hidden=true]")!;
        Assert.Equal("2 fields need attention", tooltip.TextContent);
        Assert.Equal("false", tooltip.GetAttribute("data-describes"));
        Assert.Equal("Labels", Choices.NameOf(tab));
        Assert.Equal("2 fields need attention", cut.Tb().Tabs().ErrorOf("Labels"));
        await cut.Tb().Tabs().SelectAsync("Labels");
    }

    [Fact]
    public void Error_ShouldFollowTheTab_WhenItIsSetInvalidOrCleared()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, ErrorTab(null)));
        Assert.Null(cut.Tb().Tabs().ErrorOf("Labels"));

        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, ErrorTab(null, invalid: true)));
        Assert.Equal("Has errors", cut.Tb().Tabs().ErrorOf("Labels"));
        Assert.Contains("tb-tabs__tab--error", cut.FindAll("[role=tab]")[1].ClassList);

        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, ErrorTab(null)));
        var tab = cut.FindAll("[role=tab]")[1];
        Assert.Null(cut.Tb().Tabs().ErrorOf("Labels"));
        Assert.Null(tab.GetAttribute("aria-describedby"));
        Assert.Null(tab.QuerySelector("[data-part=error-icon]"));
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public void Error_ShouldBeReadOutWithTheTabsText_WhenItAppearsOrChanges()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, ErrorTab("1 field is empty")));
        foreach (var (error, invalid) in new[]
            { ("1 field is empty", false), ("2 fields are empty", false), (null, false), (null, true) })
        {
            cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, ErrorTab(error, invalid: invalid)));
        }

        // What's there from the start isn't read out, nor is a render that changes nothing.
        Assert.Equal(["Labels: 2 fields are empty", "Labels: Has errors"],
            Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public void Error_ShouldComeBeforeTheCloseHint_WhenAClosableTabHasOne()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbTab>(0);
            builder.AddAttribute(1, nameof(TbTab.Text), "Labels");
            builder.AddAttribute(2, nameof(TbTab.Error), "Name is required");
            builder.AddAttribute(3, nameof(TbTab.OnClose), EventCallback.Factory.Create(this, () => { }));
            builder.CloseComponent();
        })));

        var ids = cut.Find("[role=tab]").GetAttribute("aria-describedby")!.Split(' ');
        Assert.Equal(["Name is required", "Press Delete to close"], ids.Select(id => cut.Find($"#{id}").TextContent));
    }

    [Fact]
    public void Click_ShouldRaiseTheTabsOnClickOnceItIsSelected_WhenItsHeaderIsClickedSelectedOrNot()
    {
        var events = new List<string>();
        var cut = Render<TbTabs>(parameters => parameters
            .Add(tabs => tabs.ActiveIndexChanged, (int index) => events.Add($"selected {index}"))
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
            {
                AddTab(builder, 0, "Overview", "Overview panel");
                builder.OpenComponent<TbTab>(10);
                builder.AddAttribute(11, nameof(TbTab.Text), "Map");
                builder.AddAttribute(12, nameof(TbTab.OnClick),
                    EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this,
                        () => events.Add("clicked")));
                builder.CloseComponent();
            })));

        cut.FindAll("[role=tab]")[1].Click();
        cut.FindAll("[role=tab]")[1].Click();

        Assert.Equal(["selected 1", "clicked", "clicked"], events);
    }

    [Fact]
    public void Click_ShouldCountTheClickOnceTheTabsOnClickHasFinished_WhenItsHandlerIsSlow()
    {
        var clicked = new TaskCompletionSource();
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            AddTab(builder, 0, "Overview", "Overview panel");
            builder.OpenComponent<TbTab>(10);
            builder.AddAttribute(11, nameof(TbTab.Text), "Map");
            builder.AddAttribute(12, nameof(TbTab.OnClick),
                EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this,
                    () => clicked.Task));
            builder.CloseComponent();
        })));

        cut.FindAll("[role=tab]")[1].Click();
        var pending = cut.Find("[role=tablist]").GetAttribute("data-commits");
        clicked.SetResult();

        cut.WaitForAssertion(() =>
            Assert.Equal(("0", "1"), (pending, cut.Find("[role=tablist]").GetAttribute("data-commits"))));
    }

    [Fact]
    public async Task Select_ShouldSelectTheTabWithoutRaisingItsOnClick_WhenTheArrowKeysReachIt()
    {
        var order = SetUpOrder();
        var events = new List<string>();
        var cut = Render<TbTabs>(parameters => parameters
            .Add(tabs => tabs.ActiveIndexChanged, (int index) => events.Add($"selected {index}"))
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
            {
                AddTab(builder, 0, "Overview", "Overview panel");
                builder.OpenComponent<TbTab>(10);
                builder.AddAttribute(11, nameof(TbTab.Text), "Map");
                builder.AddAttribute(12, nameof(TbTab.ChildContent),
                    (RenderFragment)(panel => panel.AddContent(0, "Map panel")));
                builder.AddAttribute(13, nameof(TbTab.OnClick),
                    EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this,
                        () => events.Add("clicked")));
                builder.CloseComponent();
            })));

        await cut.InvokeAsync(() => order().Value.OnSelect(cut.FindAll("[role=tab]")[1].Id!));

        Assert.Equal(["selected 1"], events);
        Assert.Equal("Map panel", cut.Find("[role=tabpanel]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldMakeTheFirstEnabledTabReachable_WhenTheSelectedTabIsDisabled()
    {
        var cut = RenderTabs(active: 0, disabledIndex: 0);

        var tabs = cut.FindAll("[role=tab]");
        Assert.True(tabs[0].HasAttribute("disabled"));
        Assert.Equal(["-1", "0", "-1"], tabs.Select(tab => tab.GetAttribute("tabindex")));
    }

    [Fact]
    public async Task DisabledReason_ShouldDescribeTheTabAndLetItTakeFocusButNotBeSelected_WhenDisabled()
    {
        var raised = new List<string>();
        var cut = RenderReasoned([true, false], raised);
        var tabs = cut.Tb().Tabs();

        var history = cut.FindAll("[role=tab]")[0];
        Assert.Equal((false, "true", "-1"), (history.HasAttribute("disabled"), history.GetAttribute("aria-disabled"),
            history.GetAttribute("tabindex")));
        Assert.Equal("Publish the trail first.",
            cut.Find($"[id='{history.GetAttribute("aria-describedby")}']").TextContent);
        Assert.Equal(["History", "Photos"], tabs.Tabs);
        Assert.True(tabs.IsDisabled("History"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => tabs.SelectAsync("History"));
        Assert.Empty(raised);
        Assert.Equal("Photos", tabs.Selected);
    }

    [Fact]
    public async Task DisabledReason_ShouldNotShow_WhenTheTabTurnsOn()
    {
        var raised = new List<string>();
        var cut = RenderReasoned([true, false], raised);

        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, Reasoned([false, false], raised)));

        Assert.Empty(cut.FindAll("[data-part=reason]"));
        await cut.Tb().Tabs().SelectAsync("History");
        Assert.Equal(["selected 0", "clicked"], raised);
    }

    [Fact]
    public void Render_ShouldMakeATabWithAReasonReachable_WhenEveryTabIsDisabled()
    {
        var cut = RenderReasoned([true, true], []);

        Assert.Equal(["0", "-1"], cut.FindAll("[role=tab]").Select(tab => tab.GetAttribute("tabindex")));
    }

    // The first tab gives a reason, and the second, which starts out selected, doesn't.
    private IRenderedComponent<TbTabs> RenderReasoned(bool[] disabled, List<string> raised) =>
        Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ActiveIndex, 1)
            .Add(tabs => tabs.ActiveIndexChanged, (int index) => raised.Add($"selected {index}"))
            .Add(tabs => tabs.ChildContent, Reasoned(disabled, raised)));

    private static RenderFragment Reasoned(bool[] disabled, List<string> raised) => builder =>
    {
        builder.OpenComponent<TbTab>(0);
        builder.AddAttribute(1, nameof(TbTab.Text), "History");
        builder.AddAttribute(2, nameof(TbTab.Disabled), disabled[0]);
        builder.AddAttribute(3, nameof(TbTab.DisabledReason), "Publish the trail first.");
        builder.AddAttribute(4, nameof(TbTab.OnClick),
            EventCallback.Factory.Create<MouseEventArgs>(raised, () => raised.Add("clicked")));
        builder.CloseComponent();
        AddTab(builder, 10, "Photos", "Photos panel", disabled[1]);
    };

    [Fact]
    public void Render_ShouldRenderNoPanel_WhenATabHasNoContent()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbTab>(0);
            builder.AddAttribute(1, nameof(TbTab.Text), "Compare");
            builder.CloseComponent();
        })));

        Assert.Empty(cut.FindAll("[role=tabpanel]"));
        Assert.Null(cut.Find("[role=tab]").GetAttribute("aria-controls"));
    }

    [Fact]
    public void Render_ShouldUpdateAHeader_WhenItsTabChangesItsText()
    {
        var cut = RenderTabs();

        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            AddTab(builder, 0, "Summary", "Overview panel");
            AddTab(builder, 10, "Specs", "Specs panel");
            AddTab(builder, 20, "Reviews", "Reviews panel", disabled: true);
        })));

        Assert.Equal(["Summary", "Specs", "Reviews"], cut.FindAll("[role=tab]").Select(tab => tab.TextContent));
        Assert.True(cut.FindAll("[role=tab]")[2].HasAttribute("disabled"));
    }

    [Fact]
    public void Render_ShouldRemoveAHeader_WhenItsTabGoesAway()
    {
        var cut = RenderTabs();

        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            AddTab(builder, 0, "Overview", "Overview panel");
            AddTab(builder, 10, "Specs", "Specs panel");
        })));

        Assert.Equal(["Overview", "Specs"], cut.FindAll("[role=tab]").Select(tab => tab.TextContent));
    }

    [Fact]
    public void Remove_ShouldKeepTheSameTabSelected_WhenATabBeforeItGoesAway()
    {
        int? selected = null;
        var cut = RenderTabs(active: 1, changed: index => selected = index);

        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            AddTab(builder, 10, "Specs", "Specs panel");
            AddTab(builder, 20, "Reviews", "Reviews panel");
        })));

        cut.WaitForAssertion(() => Assert.Equal(0, selected));
        Assert.Equal("Specs panel", cut.Find("[role=tabpanel]").TextContent.Trim());
    }

    [Fact]
    public void Remove_ShouldSelectThePreviousTab_WhenTheSelectedLastTabGoesAway()
    {
        int? selected = null;
        var cut = RenderTabs(active: 2, changed: index => selected = index);

        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            AddTab(builder, 0, "Overview", "Overview panel");
            AddTab(builder, 10, "Specs", "Specs panel");
        })));

        cut.WaitForAssertion(() => Assert.Equal(1, selected));
        Assert.Equal("Specs panel", cut.Find("[role=tabpanel]").TextContent.Trim());
    }

    [Fact]
    public void Remove_ShouldKeepTheParentsIndex_WhenTheParentAdjustsItInTheSameRender()
    {
        int? selected = null;
        var cut = RenderTabs(active: 2, changed: index => selected = index);

        cut.Render(parameters => parameters.Add(tabs => tabs.ActiveIndex, 1).Add(tabs => tabs.ChildContent,
            (RenderFragment)(builder =>
            {
                AddTab(builder, 10, "Specs", "Specs panel");
                AddTab(builder, 20, "Reviews", "Reviews panel");
            })));

        Assert.Equal("Reviews panel", cut.Find("[role=tabpanel]").TextContent.Trim());
        Assert.Null(selected);
    }

    [Fact]
    public void Remove_ShouldKeepTheClickedTabSelected_WhenTheParentEchoesItsIndexAndRemovesAnEarlierTab()
    {
        int? selected = null;
        var cut = RenderTabs(changed: index => selected = index);
        cut.FindAll("[role=tab]")[1].Click();

        cut.Render(parameters => parameters.Add(tabs => tabs.ActiveIndex, 1).Add(tabs => tabs.ChildContent,
            (RenderFragment)(builder =>
            {
                AddTab(builder, 10, "Specs", "Specs panel");
                AddTab(builder, 20, "Reviews", "Reviews panel");
            })));

        cut.WaitForAssertion(() => Assert.Equal(0, selected));
        Assert.Equal("Specs panel", cut.Find("[role=tabpanel]").TextContent.Trim());
    }

    [Fact]
    public async Task Remove_ShouldSelectTheTabBesideItAndNotAnEarlierOne_WhenTheSelectedTabOfPlainTabsGoesAway()
    {
        var reported = new List<int>();
        var cut = RenderTabs(changed: reported.Add);
        await cut.Tb().Tabs().SelectAsync("Reviews");

        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            AddTab(builder, 0, "Overview", "Overview panel");
            AddTab(builder, 10, "Specs", "Specs panel");
        })));

        // Overview was selected before Reviews, but only a ribbon goes back to it.
        cut.WaitForAssertion(() => Assert.Equal("Specs", cut.Tb().Tabs().Selected));
        Assert.Equal(1, reported[^1]);
    }

    [Fact]
    public void Remove_ShouldReportAFailingCallbackToTheRenderer_WhenTheSelectionMoves()
    {
        var cut = RenderTabs(active: 1, changed: _ => throw new InvalidOperationException("Saving failed."));

        var exception = Assert.Throws<InvalidOperationException>(() => cut.Render(parameters => parameters.Add(
            tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 10, "Specs", "Specs panel")))));

        Assert.Equal("Saving failed.", exception.Message);
    }

    [Fact]
    public async Task Dispose_ShouldNotChangeTheSelection_WhenTheWholeListGoesAway()
    {
        int? selected = null;
        RenderTabs(active: 2, changed: index => selected = index);

        await DisposeComponentsAsync();

        Assert.Null(selected);
    }

    [Fact]
    public void Render_ShouldThrow_WhenATabIsOutsideTabs()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => Render<TbTab>(parameters => parameters.Add(tab => tab.Text, "Overview")));

        Assert.Contains(nameof(TbTabs), exception.Message);
    }

    [Fact]
    public async Task Dispose_ShouldDetachTheKeyboardScript_WhenTheTabsGoAway()
    {
        var handle = await AttachTabsAsync(JSInterop.SetupModule("./_content/Trailblazor/tabs.js"));
        handle.SetupVoid("dispose").SetVoidResult();
        RenderTabs();

        await DisposeComponentsAsync();

        handle.VerifyInvoke("dispose");
    }

    [Fact]
    public async Task Reorder_ShouldMoveTheHeadersAndKeepTheSelectedTab_WhenTheBrowserReportsTheMarkupOrder()
    {
        var order = SetUpOrder();
        int? selected = null;
        var cut = RenderTabs(active: 1, changed: index => selected = index);
        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, WithIntroAfterOverview));
        var ids = cut.FindAll("[role=tab]").Select(tab => tab.Id!).ToArray();

        await cut.InvokeAsync(() => order().Value.OnReorder([ids[0], ids[3], ids[1], ids[2]]));

        Assert.Equal(["Overview", "Intro", "Specs", "Reviews"],
            cut.FindAll("[role=tab]").Select(tab => tab.TextContent));
        Assert.Equal(2, selected);
        Assert.Equal("Specs panel", cut.Find("[role=tabpanel]").TextContent.Trim());
    }

    [Fact]
    public async Task Reorder_ShouldKeepTheParentsIndex_WhenTheParentSetsItAlongWithTheNewTab()
    {
        var order = SetUpOrder();
        int? selected = null;
        var cut = RenderTabs(active: 2, changed: index => selected = index);
        cut.Render(parameters => parameters.Add(tabs => tabs.ActiveIndex, 1)
            .Add(tabs => tabs.ChildContent, WithIntroAfterOverview));
        var ids = cut.FindAll("[role=tab]").Select(tab => tab.Id!).ToArray();

        await cut.InvokeAsync(() => order().Value.OnReorder([ids[0], ids[3], ids[1], ids[2]]));

        Assert.Equal("Intro panel", cut.Find("[role=tabpanel]").TextContent.Trim());
        Assert.Null(selected);
    }

    [Fact]
    public async Task Reorder_ShouldKeepTheSelectedTab_WhenTheParentsNewTabWasAlreadyReportedInPlace()
    {
        var order = SetUpOrder();
        int? selected = null;
        var cut = RenderTabs(changed: index => selected = index);
        cut.Render(parameters => parameters.Add(tabs => tabs.ActiveIndex, 3).Add(tabs => tabs.ChildContent,
            (RenderFragment)(builder =>
            {
                AddTab(builder, 0, "Overview", "Overview panel");
                AddTab(builder, 10, "Specs", "Specs panel");
                AddTab(builder, 20, "Reviews", "Reviews panel");
                AddTab(builder, 30, "Intro", "Intro panel");
            })));
        var ids = cut.FindAll("[role=tab]").Select(tab => tab.Id!).ToArray();
        await cut.InvokeAsync(() => order().Value.OnReorder(ids));

        await cut.InvokeAsync(() => order().Value.OnReorder([ids[3], ids[0], ids[1], ids[2]]));

        Assert.Equal(0, selected);
        Assert.Equal("Intro panel", cut.Find("[role=tabpanel]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldLeaveATabToFocus_WhenTheParentRemovesTheSelectedTabAndSetsTheIndexAlongWithANewTab()
    {
        SetUpOrder();
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ActiveIndex, 2)
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
            {
                AddTab(builder, 10, "Overview", "Overview panel");
                AddTab(builder, 20, "Specs", "Specs panel");
                AddTab(builder, 30, "Reviews", "Reviews panel");
            })));

        cut.Render(parameters => parameters.Add(tabs => tabs.ActiveIndex, 0).Add(tabs => tabs.ChildContent,
            (RenderFragment)(builder =>
            {
                AddTab(builder, 5, "Intro", "Intro panel");
                AddTab(builder, 10, "Overview", "Overview panel");
                AddTab(builder, 20, "Specs", "Specs panel");
            })));

        // The order report is still on its way, so nothing is selected yet, but Tab must still reach a tab.
        Assert.Single(cut.FindAll("[role=tab][tabindex='0']"));
        Assert.Empty(cut.FindAll("[role=tab][aria-selected='true']"));
    }

    [Fact]
    public void Render_ShouldApplyTheParentsIndex_WhenTheTabsScriptIsUnavailableAndATabRendersAfterOthers()
    {
        var cut = RenderTabs();

        cut.Render(parameters => parameters.Add(tabs => tabs.ActiveIndex, 1)
            .Add(tabs => tabs.ChildContent, WithIntroAfterOverview));

        Assert.Equal("Specs panel", cut.Find("[role=tabpanel]").TextContent.Trim());
    }

    [Fact]
    public async Task Reorder_ShouldKeepTheHeaders_WhenATabRegisteredAfterTheReportWasSent()
    {
        var order = SetUpOrder();
        var cut = RenderTabs();
        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, WithIntroAfterOverview));
        var ids = cut.FindAll("[role=tab]").Select(tab => tab.Id!).ToArray();

        await cut.InvokeAsync(() => order().Value.OnReorder([ids[2], ids[1], ids[0]]));

        Assert.Equal(["Overview", "Specs", "Reviews", "Intro"],
            cut.FindAll("[role=tab]").Select(tab => tab.TextContent));
    }

    [Fact]
    public void Render_ShouldSelectTheTabWithTheKey_WhenGivenAnActiveKey()
    {
        var cut = RenderKeyedTabs("specs", includeIntro: false);

        Assert.Equal(["false", "true", "false"], cut.FindAll("[role=tab]").Select(tab =>
            tab.GetAttribute("aria-selected")));
        Assert.Equal("Specs panel", cut.Find("[role=tabpanel]").TextContent.Trim());
    }

    [Fact]
    public void Click_ShouldReportTheTabsKeyButNotItsIndex_WhenSelectingByKey()
    {
        string? key = null;
        var indexReported = false;
        var cut = RenderKeyedTabs("overview", includeIntro: false, value => key = value, () => indexReported = true);

        cut.FindAll("[role=tab]")[2].Click();

        Assert.Equal("reviews", key);
        Assert.False(indexReported);
        Assert.Equal("Reviews panel", cut.Find("[role=tabpanel]").TextContent.Trim());
    }

    [Fact]
    public async Task Reorder_ShouldKeepTheKeyedTabSelected_WhenATabAppearsBeforeIt()
    {
        var order = SetUpOrder();
        string? reported = null;
        var cut = RenderKeyedTabs("specs", includeIntro: false, value => reported = value);
        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, KeyedTabs(includeIntro: true)));
        var ids = cut.FindAll("[role=tab]").Select(tab => tab.Id!).ToArray();

        await cut.InvokeAsync(() => order().Value.OnReorder([ids[0], ids[3], ids[1], ids[2]]));

        Assert.Equal(["Overview", "Intro", "Specs", "Reviews"],
            cut.FindAll("[role=tab]").Select(tab => tab.TextContent));
        Assert.Equal("true", cut.FindAll("[role=tab]")[2].GetAttribute("aria-selected"));
        Assert.Equal("Specs panel", cut.Find("[role=tabpanel]").TextContent.Trim());
        Assert.Null(reported);
    }

    [Fact]
    public void Render_ShouldSelectNoTab_WhenTheKeyIsGivenAsNull()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ActiveKey, null)
            .Add(tabs => tabs.ChildContent, KeyedTabs(includeIntro: false)));

        Assert.All(cut.FindAll("[role=tab]"), tab => Assert.Equal("false", tab.GetAttribute("aria-selected")));
    }

    [Fact]
    public void Render_ShouldUpdateAHeader_WhenItsContentChangesWithoutAnythingElse()
    {
        var count = 1;
        RenderFragment tabs = builder =>
        {
            var shown = count;
            builder.OpenComponent<TbTab>(0);
            builder.AddAttribute(1, nameof(TbTab.TextContent),
                (RenderFragment)(header => header.AddContent(0, $"Inbox {shown}")));
            builder.CloseComponent();
        };
        var cut = Render<TbTabs>(parameters => parameters.Add(t => t.ChildContent, tabs));

        count = 2;
        cut.Render(parameters => parameters.Add(t => t.ChildContent, tabs));

        Assert.Equal("Inbox 2", cut.Find("[role=tab]").TextContent);
    }

    [Fact]
    public void Render_ShouldSelectNoTab_WhenNoTabHasTheKey()
    {
        var cut = RenderKeyedTabs("pricing", includeIntro: false);

        Assert.All(cut.FindAll("[role=tab]"), tab => Assert.Equal("false", tab.GetAttribute("aria-selected")));
        Assert.Empty(cut.FindAll("[role=tabpanel]"));
        Assert.Equal("0", cut.FindAll("[role=tab]")[0].GetAttribute("tabindex"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenATabHasNoKeyAndTheTabsSelectByKey()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => Render<TbTabs>(parameters => parameters
            .Add(tabs => tabs.ActiveKey, "overview")
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel")))));

        Assert.Equal("Every TbTab needs a Key when its TbTabs has an ActiveKey.", failure.Message);
    }

    [Fact]
    public void Render_ShouldThrow_WhenATabHasNoTextOrTextContent()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => Render<TbTabs>(parameters => parameters
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTab>(0);
                builder.CloseComponent();
            }))));

        Assert.Equal("TbTab needs a Text or a TextContent.", failure.Message);
    }

    [Fact]
    public void Render_ShouldShowTheIconAndHeaderInTheTab_WhenGivenThem()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbTab>(0);
            builder.AddAttribute(1, nameof(TbTab.Icon), new Icon("<path d=\"M4 4h16v16H4z\" />"));
            builder.AddAttribute(2, nameof(TbTab.TextContent), (RenderFragment)(header =>
            {
                header.AddContent(0, "Comments ");
                header.OpenElement(1, "strong");
                header.AddContent(2, "3");
                header.CloseElement();
            }));
            builder.CloseComponent();
        })));

        var tab = cut.Find("[role=tab]");
        Assert.NotNull(tab.QuerySelector("[data-part=icon]"));
        Assert.Equal("3", tab.QuerySelector("strong")!.TextContent);
        Assert.Equal("Comments 3", tab.TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldShowTheFontIconInTheTab_WhenGivenALigatureIcon()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbTab>(0);
            builder.AddAttribute(1, nameof(TbTab.Icon), Icon.FromLigature("forum", "material-symbols-outlined"));
            builder.AddAttribute(2, nameof(TbTab.Text), "Comments");
            builder.CloseComponent();
        })));

        var glyph = cut.Find("[role=tab] [data-part=icon] > [data-part=glyph]");
        Assert.Equal("forum", glyph.GetAttribute("data-ligature"));
        Assert.Equal("Comments", cut.Find("[role=tab]").TextContent.Trim());
        Assert.Contains("material-symbols-outlined", glyph.ClassList);
    }

    [Theory]
    [InlineData(false, "horizontal")]
    [InlineData(true, "vertical")]
    public void Render_ShouldMarkTheListVertical_WhenVertical(bool vertical, string orientation)
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.Vertical, vertical)
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel"))));

        Assert.Equal(orientation, cut.Find("[role=tablist]").GetAttribute("aria-orientation"));
        Assert.Equal(vertical, cut.Find(".tb-tabs").ClassList.Contains("tb-tabs--vertical"));
    }

    [Theory]
    [InlineData(Placement.Top, false, "horizontal", null)]
    [InlineData(Placement.Bottom, false, "horizontal", "tb-tabs--placement-bottom")]
    [InlineData(Placement.Start, false, "vertical", "tb-tabs--placement-start")]
    [InlineData(Placement.End, false, "vertical", "tb-tabs--placement-end")]
    [InlineData(Placement.Top, true, "vertical", "tb-tabs--placement-start")]
    [InlineData(Placement.Bottom, true, "horizontal", "tb-tabs--placement-bottom")]
    [InlineData(Placement.End, true, "vertical", "tb-tabs--placement-end")]
    public void Render_ShouldMarkTheListsSideAndAxis_WhenGivenAPlacement(Placement placement, bool vertical,
        string orientation, string? modifier)
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.Placement, placement)
            .Add(tabs => tabs.Vertical, vertical)
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel"))));

        var classes = cut.Find(".tb-tabs").ClassList;
        Assert.Equal(orientation, cut.Find("[role=tablist]").GetAttribute("aria-orientation"));
        Assert.Equal(orientation == "vertical", classes.Contains("tb-tabs--vertical"));
        Assert.Equal(modifier, classes.SingleOrDefault(name => name.StartsWith("tb-tabs--placement-",
            StringComparison.Ordinal)));
        // The list stays before the panel in the markup, wherever it shows.
        var roles = cut.Find(".tb-tabs").Children.Select(child => child.GetAttribute("role")).ToList();
        Assert.True(roles.IndexOf("tablist") < roles.IndexOf("tabpanel"));
    }

    [Theory]
    [InlineData(Variant.Text, "tb-tabs--text")]
    [InlineData(Variant.Soft, "tb-tabs--soft")]
    [InlineData(Variant.Filled, "tb-tabs--filled")]
    [InlineData(Variant.Outlined, "tb-tabs--outlined")]
    public void Render_ShouldMarkTheTabsWithTheirVariant_WhenGivenOne(Variant variant, string modifier)
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.Variant, variant)
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel"))));

        Assert.Contains(modifier, cut.Find(".tb-tabs").ClassList);
    }

    [Fact]
    public void Render_ShouldMarkTheTabsAsText_WhenNoVariantIsGiven()
    {
        var cut = Render<TbTabs>(parameters => parameters
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel"))));

        Assert.Contains("tb-tabs--text", cut.Find(".tb-tabs").ClassList);
    }

    [Theory]
    [InlineData(Size.Small, "tb-tabs--small")]
    [InlineData(Size.Large, "tb-tabs--large")]
    public void Render_ShouldMarkTheSize_WhenGivenASize(Size size, string modifier)
    {
        var cut = RenderTabs();

        cut.Render(parameters => parameters.Add(tabs => tabs.Size, size));

        Assert.Contains(modifier, cut.Find(".tb-tabs").ClassList);
    }

    [Theory]
    [InlineData(TabPanelFocus.Auto, "0", null)]
    [InlineData(TabPanelFocus.Always, "0", "always")]
    [InlineData(TabPanelFocus.Never, null, "never")]
    public void FocusablePanels_ShouldSetTheShownPanelsStopAndMarkTheList_WhenGivenEachChoice(TabPanelFocus stops,
        string? tabIndex, string? mark)
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.FocusablePanels, stops)
            .Add(tabs => tabs.RenderAllPanels, true)
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
            {
                AddTab(builder, 0, "Overview", "Overview panel");
                AddTab(builder, 10, "Specs", "Specs panel");
            })));

        Assert.Equal([tabIndex, null], cut.FindAll("[role=tabpanel]").Select(panel => panel.GetAttribute("tabindex")));
        // The mark tells the script whether the stops are its to decide, on a static page too.
        Assert.Equal(mark, cut.Find("[role=tablist]").GetAttribute("data-focusable-panels"));
    }

    private IRenderedComponent<TbTabs> RenderKeyedTabs(string active, bool includeIntro,
        Action<string?>? keyChanged = null, Action? indexChanged = null) =>
        Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ActiveKey, active)
            .Add(tabs => tabs.ActiveKeyChanged, (string? key) => keyChanged?.Invoke(key))
            .Add(tabs => tabs.ActiveIndexChanged, (int _) => indexChanged?.Invoke())
            .Add(tabs => tabs.ChildContent, KeyedTabs(includeIntro)));

    private static RenderFragment KeyedTabs(bool includeIntro) => builder =>
    {
        AddTab(builder, 0, "Overview", "Overview panel", key: "overview");
        if (includeIntro)
        {
            AddTab(builder, 10, "Intro", "Intro panel", key: "intro");
        }

        AddTab(builder, 20, "Specs", "Specs panel", key: "specs");
        AddTab(builder, 30, "Reviews", "Reviews panel", key: "reviews");
    };

    [Fact]
    public void CanChange_ShouldKeepTheTab_WhenItRefusesAClick()
    {
        var asked = new List<TabChange>();
        var changes = new List<int>();
        var cut = RenderTabs(changed: changes.Add, canChange: change =>
        {
            asked.Add(change);
            return Task.FromResult(false);
        });

        cut.FindAll("[role=tab]")[1].Click();

        Assert.Equal([new TabChange(0, 1, null, null)], asked);
        Assert.Empty(changes);
        Assert.Equal("Overview panel", cut.Find("[role=tabpanel]").TextContent.Trim());
    }

    [Fact]
    public async Task CanChange_ShouldKeepTheTabAndItsFocus_WhenItRefusesAnArrowKey()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/tabs.js");
        var handle = await AttachTabsAsync(module);
        var cut = RenderTabs(canChange: _ => Task.FromResult(false));
        var order = (DotNetObjectReference<TabOrder>)module.Invocations["attachTabs"].Single().Arguments[1]!;

        await cut.InvokeAsync(() => order.Value.OnSelect(cut.FindAll("[role=tab]")[2].Id!));

        Assert.Equal("Overview panel", cut.Find("[role=tabpanel]").TextContent.Trim());
        Assert.Single(handle.Invocations["focusSelected"]);
    }

    [Fact]
    public void CanChange_ShouldNameTheSelectedTabByPositionAndKey_WhenTheTabsSelectByKey()
    {
        var asked = new List<TabChange>();
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ActiveKey, "specs")
            .Add(tabs => tabs.ActiveKeyChanged, (string? _) => { })
            .Add(tabs => tabs.CanChange, change =>
            {
                asked.Add(change);
                return Task.FromResult(false);
            })
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
            {
                AddTab(builder, 0, "Overview", "Overview panel", key: "overview");
                AddTab(builder, 10, "Specs", "Specs panel", key: "specs");
                AddTab(builder, 20, "Reviews", "Reviews panel", key: "reviews");
            })));

        cut.FindAll("[role=tab]")[2].Click();

        Assert.Equal([new TabChange(1, 2, "specs", "reviews")], asked);
    }

    [Fact]
    public async Task CanChange_ShouldPutFocusBackOnTheSelectedTab_WhenAKeyCameWhileItWasDeciding()
    {
        // A new selection also scrolls its tab into the row, which this test leaves to the script.
        JSInterop.Mode = JSRuntimeMode.Loose;
        var module = JSInterop.SetupModule("./_content/Trailblazor/tabs.js");
        var handle = await AttachTabsAsync(module);
        var answer = new TaskCompletionSource<bool>();
        var cut = RenderTabs(canChange: _ => answer.Task);
        var order = (DotNetObjectReference<TabOrder>)module.Invocations["attachTabs"].Single().Arguments[1]!;
        var tabs = cut.FindAll("[role=tab]");

        var first = cut.InvokeAsync(() => order.Value.OnSelect(tabs[1].Id!));
        await cut.InvokeAsync(() => order.Value.OnSelect(tabs[2].Id!));
        answer.SetResult(true);
        await first;
        // The parent takes the new index, as @bind-ActiveIndex would.
        cut.Render(parameters => parameters.Add(tabs => tabs.ActiveIndex, 1));

        // The second key moved focus to a tab it never selected.
        cut.WaitForAssertion(() => Assert.Single(handle.Invocations["focusSelected"]));
    }

    [Fact]
    public void CanChange_ShouldLetTheChangeThrough_WhenItAllowsIt()
    {
        var changes = new List<int>();
        var cut = RenderTabs(changed: changes.Add, canChange: _ => Task.FromResult(true));

        cut.FindAll("[role=tab]")[2].Click();

        Assert.Equal([2], changes);
    }

    [Fact]
    public async Task CanChange_ShouldLetNoSecondChangeThrough_WhenTheFirstIsStillBeingAsked()
    {
        var answer = new TaskCompletionSource<bool>();
        var asked = 0;
        var changes = new List<int>();
        var cut = RenderTabs(changed: changes.Add, canChange: _ =>
        {
            asked++;
            return answer.Task;
        });

        var first = cut.InvokeAsync(() => cut.FindAll("[role=tab]")[1].ClickAsync(new()));
        await cut.InvokeAsync(() => cut.FindAll("[role=tab]")[2].ClickAsync(new()));
        answer.SetResult(true);
        await first;

        Assert.Equal(1, asked);
        Assert.Equal([1], changes);
    }

    [Fact]
    public void Render_ShouldMarkTheListAndNameEachMovableTabsKeysAndHint_WhenReorderable()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.Reorderable, true)
            .Add(tabs => tabs.OnReorder, (TabMove _) => { }).Add(tabs => tabs.ChildContent, ClosableTabs(() => { })));

        Assert.True(cut.Find("[role=tablist]").HasAttribute("data-reorderable"));
        var tabs = cut.FindAll("[role=tab]");
        Assert.Equal("Alt+Shift+ArrowLeft Alt+Shift+ArrowRight Alt+Shift+Home Alt+Shift+End",
            tabs[0].GetAttribute("aria-keyshortcuts"));
        Assert.Equal("Alt+Shift and the arrow keys move this tab.",
            cut.Find($"[id='{tabs[0].GetAttribute("aria-describedby")}']").TextContent);
        // A closable tab names its close keys and hint first, and a disabled tab can't be moved.
        Assert.StartsWith("Delete Backspace Alt+Shift+ArrowLeft", tabs[1].GetAttribute("aria-keyshortcuts"));
        Assert.Equal(["Press Delete to close", "Alt+Shift and the arrow keys move this tab."],
            tabs[1].GetAttribute("aria-describedby")!.Split(' ').Select(id => cut.Find($"[id='{id}']").TextContent));
        Assert.Null(tabs[2].GetAttribute("aria-keyshortcuts"));
        Assert.Null(tabs[2].GetAttribute("aria-describedby"));
        cut.Render(parameters => parameters.Add(tabs => tabs.Placement, Placement.End));
        Assert.Equal("Alt+Shift+ArrowUp Alt+Shift+ArrowDown Alt+Shift+Home Alt+Shift+End",
            cut.FindAll("[role=tab]")[0].GetAttribute("aria-keyshortcuts"));
    }

    [Fact]
    public void Render_ShouldLeaveTheTabsUnmovable_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.Reorderable, true)
            .Add(tabs => tabs.OnReorder, (TabMove _) => { }).Add(tabs => tabs.ChildContent, WithIntroAfterOverview));

        Assert.False(cut.Find("[role=tablist]").HasAttribute("data-reorderable"));
        Assert.All(cut.FindAll("[role=tab]"), tab => Assert.Null(tab.GetAttribute("aria-keyshortcuts")));
        Assert.Empty(cut.FindAll("[id$=move-hint]"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenReorderableHasNoOnReorder()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Render<TbTabs>(parameters =>
            parameters.Add(tabs => tabs.Reorderable, true).Add(tabs => tabs.ChildContent, WithIntroAfterOverview)));

        Assert.Contains(nameof(TbTabs.OnReorder), exception.Message);
    }

    [Fact]
    public async Task Move_ShouldRaiseOnReorderAndReadTheMoveOut_WhenTheKeysMoveATab()
    {
        var order = SetUpOrder();
        var cut = Render<ReorderHost>();
        var falls = cut.FindAll("[role=tab]")[1].Id!;

        await cut.InvokeAsync(() => order().Value.OnMove(falls, "ArrowDown", "Falls", "keyboard"));
        await ReportMarkupOrderAsync(cut, order());
        await cut.InvokeAsync(() => order().Value.OnMove(falls, "Home", "Falls", "keyboard"));
        await ReportMarkupOrderAsync(cut, order());
        await cut.InvokeAsync(() => order().Value.OnMove(falls, "End", "Falls", "keyboard"));
        await ReportMarkupOrderAsync(cut, order());

        Assert.Equal([new TabMove(1, 2, null), new TabMove(2, 0, null), new TabMove(0, 2, null)],
            cut.Instance.Moves);
        Assert.Equal(["Trailhead", "Lake", "Falls"], cut.Instance.Stops);
        Assert.Equal(["Falls moved to position 3 of 3.", "Falls moved to position 1 of 3.",
            "Falls moved to position 3 of 3."], Services.GetRequiredService<FakeAnnouncer>().Polite);
        Assert.Equal("3", cut.Find("[role=tablist]").GetAttribute("data-commits"));
    }

    [Fact]
    public async Task Move_ShouldPutTheTabBeforeOrAfterTheTarget_WhenItIsDroppedThere()
    {
        var order = SetUpOrder();
        var cut = Render<ReorderHost>();
        var ids = cut.FindAll("[role=tab]").Select(tab => tab.Id!).ToArray();

        await cut.InvokeAsync(() => order().Value.OnDrop(ids[0], ids[2], false, "Trailhead"));
        await ReportMarkupOrderAsync(cut, order());
        await cut.InvokeAsync(() => order().Value.OnDrop(ids[0], ids[1], true, "Trailhead"));

        Assert.Equal([new TabMove(0, 2, null), new TabMove(2, 0, null)], cut.Instance.Moves);
        Assert.Equal(["Trailhead", "Falls", "Lake"], cut.Instance.Stops);
    }

    [Fact]
    public async Task Move_ShouldKeepTheSelectedTabAndAskNoCanChange_WhenTheAppMovesTheSelectedTab()
    {
        var order = SetUpOrder();
        var cut = Render<ReorderHost>(parameters => parameters.Add(host => host.Index, 1));
        var falls = cut.FindAll("[role=tab]")[1].Id!;

        await cut.InvokeAsync(() => order().Value.OnMove(falls, "ArrowDown", "Falls", "keyboard"));
        await ReportMarkupOrderAsync(cut, order());

        Assert.Equal(["Trailhead", "Lake", "Falls"], cut.FindAll("[role=tab]").Select(tab => tab.TextContent));
        Assert.Equal("Falls", cut.Find("[role=tab][aria-selected=true]").TextContent);
        Assert.Equal("Falls panel", cut.Find("[role=tabpanel]").TextContent.Trim());
        Assert.Equal(2, cut.Instance.Index);
        Assert.Equal(0, cut.Instance.Asked);
    }

    [Fact]
    public async Task Move_ShouldRaiseNothing_WhenTheTabIsDisabledOrWouldStayOrTheTabsAreNotReorderable()
    {
        var order = SetUpOrder();
        var moves = new List<TabMove>();
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.Reorderable, true)
            .Add(tabs => tabs.OnReorder, (TabMove move) => moves.Add(move))
            .Add(tabs => tabs.ChildContent, ClosableTabs(() => { })));
        var ids = cut.FindAll("[role=tab]").Select(tab => tab.Id!).ToArray();

        await cut.InvokeAsync(() => order().Value.OnMove(ids[2], "ArrowUp", "Reviews", "keyboard"));
        await cut.InvokeAsync(() => order().Value.OnMove(ids[0], "ArrowUp", "Overview", "keyboard"));
        await cut.InvokeAsync(() => order().Value.OnDrop(ids[0], ids[1], true, "Overview"));
        cut.Render(parameters => parameters.Add(tabs => tabs.Reorderable, false));
        await cut.InvokeAsync(() => order().Value.OnMove(ids[0], "ArrowDown", "Overview", "keyboard"));

        Assert.Empty(moves);
        Assert.Empty(Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task Move_ShouldReadNothingOut_WhenTheAppDoesNotMakeTheMove()
    {
        var order = SetUpOrder();
        var moves = new List<TabMove>();
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.Reorderable, true)
            .Add(tabs => tabs.OnReorder, (TabMove move) => moves.Add(move))
            .Add(tabs => tabs.ChildContent, WithIntroAfterOverview));
        var ids = cut.FindAll("[role=tab]").Select(tab => tab.Id!).ToArray();

        await cut.InvokeAsync(() => order().Value.OnMove(ids[1], "Home", "Intro", "keyboard"));
        // A report of another order, such as one a tab the app adds brings, isn't the move.
        await cut.InvokeAsync(() => order().Value.OnReorder([ids[0], ids[2], ids[1], ids[3]]));

        Assert.Equal([new TabMove(1, 0, null)], moves);
        Assert.Empty(Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task Labels_ShouldWordTheMoveHintAndWhatIsReadOutAfterAMove_WhenGiven()
    {
        var order = SetUpOrder();
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.Reorderable, true)
            .Add(tabs => tabs.OnReorder, (TabMove _) => { })
            .Add(tabs => tabs.Labels, new TabsLabels { MoveHint = "Move with Alt+Shift.", Moved = "{0}: {1}/{2}" })
            .Add(tabs => tabs.ChildContent, WithIntroAfterOverview));
        var ids = cut.FindAll("[role=tab]").Select(tab => tab.Id!).ToArray();
        var intro = cut.FindAll("[role=tab]")[1];

        await cut.InvokeAsync(() => order().Value.OnMove(intro.Id!, "Home", "Intro", "keyboard"));
        // The browser reports the order the app moved its tabs to.
        await cut.InvokeAsync(() => order().Value.OnReorder([ids[1], ids[0], ids[2], ids[3]]));

        Assert.Equal("Move with Alt+Shift.", cut.Find($"[id='{intro.GetAttribute("aria-describedby")}']").TextContent);
        Assert.Equal(["Intro: 1/4"], Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task TabMenu_ShouldMoveItsTabAndReadTheMoveOut_WhenAnItemIsChosen()
    {
        var cut = Render<ReorderHost>();
        var tabs = cut.Tb().Tabs();

        await tabs.ChooseFromTabMenuAsync("Falls", "Move tab forward");
        await tabs.ChooseFromTabMenuAsync("Falls", "Move to the start");
        await tabs.ChooseFromTabMenuAsync("Trailhead", "Move to the end");
        await tabs.ChooseFromTabMenuAsync("Lake", "Move tab back");

        Assert.Equal([new TabMove(1, 2, null), new TabMove(2, 0, null), new TabMove(1, 2, null),
            new TabMove(1, 0, null)], cut.Instance.Moves);
        Assert.Equal(["Lake", "Falls", "Trailhead"], tabs.Tabs);
        Assert.Equal(["Falls moved to position 3 of 3.", "Falls moved to position 1 of 3.",
            "Trailhead moved to position 3 of 3.", "Lake moved to position 1 of 3."],
            Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task TabMenu_ShouldAskTheScriptForTheMoveWithWhatChoseTheItem_WhenTheScriptIsAttached()
    {
        var handle = await AttachTabsAsync(JSInterop.SetupModule("./_content/Trailblazor/tabs.js"));
        handle.SetupVoid("move", _ => true).SetVoidResult();
        var cut = Render<ReorderHost>();
        var falls = cut.FindAll("[role=tab]")[1].Id;

        await cut.Tb().Tabs().ChooseFromTabMenuAsync("Falls", "Move to the end");
        await cut.Find("[role=menuitem][data-move=Home]").ClickAsync(new MouseEventArgs());

        Assert.Equal([falls, "End", "pointer"], handle.Invocations["move"][0].Arguments);
        // A key's click has no detail.
        Assert.Equal([falls, "Home", "keyboard"], handle.Invocations["move"][1].Arguments);
    }

    [Fact]
    public async Task TabMenu_ShouldTurnOffTheMovesThatWouldLeaveTheTabInPlace_WhenTheTabIsFirstOrLast()
    {
        var cut = Render<ReorderHost>();
        var tabs = cut.Tb().Tabs();

        foreach (var (tab, item) in new[] { ("Trailhead", "Move tab back"), ("Trailhead", "Move to the start"),
            ("Lake", "Move tab forward"), ("Lake", "Move to the end") })
        {
            var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                tabs.ChooseFromTabMenuAsync(tab, item));
            Assert.Contains("is disabled", refusal.Message);
        }

        Assert.Empty(cut.Instance.Moves);
    }

    [Fact]
    public void Render_ShouldGiveOnlyTheTabsThatMoveAMenu_WhenReorderableOrNot()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.Reorderable, true)
            .Add(tabs => tabs.OnReorder, (TabMove _) => { })
            .Add(tabs => tabs.Labels, new TabsLabels { TabMenu = "Move a stop" })
            .Add(tabs => tabs.ChildContent, ClosableTabs(() => { })));

        Assert.Equal("Move a stop", cut.Find(".tb-tabs > [role=menu]").GetAttribute("aria-label"));
        // The disabled tab can't be moved, so the browser's own menu opens on it.
        Assert.Equal([true, true, false],
            cut.FindAll("[role=tab]").Select(tab => tab.GetAttribute("data-context-key") == tab.Id));
        cut.Render(parameters => parameters.Add(tabs => tabs.Reorderable, false));
        Assert.Empty(cut.FindAll("[role=menu], [data-context-key], .tb-context-menu"));
    }

    [Fact]
    public async Task Render_ShouldLeaveTheTabsToTheAppsContextMenu_WhenTheyHaveContextKeysOfTheirOwn()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.Reorderable, true)
            .Add(tabs => tabs.OnReorder, (TabMove _) => { })
            .AddChildContent<TbTab>(tab => tab.Add(falls => falls.Text, "Falls").Add(falls => falls.HeaderAttributes,
                new Dictionary<string, object> { ["data-context-key"] = "falls" }))
            .AddChildContent<TbTab>(tab => tab.Add(lake => lake.Text, "Lake")));

        Assert.Empty(cut.FindAll("[role=menu], .tb-context-menu"));
        Assert.Equal(["falls", null],
            cut.FindAll("[role=tab]").Select(tab => tab.GetAttribute("data-context-key")));
        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cut.Tb().Tabs().ChooseFromTabMenuAsync("Falls", "Move to the end"));
        Assert.Contains("ContextMenu()", refusal.Message);
    }

    [Fact]
    public async Task Labels_ShouldNameTheTabMenusItems_WhenGiven()
    {
        var moves = new List<TabMove>();
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.Reorderable, true)
            .Add(tabs => tabs.OnReorder, (TabMove move) => moves.Add(move))
            .Add(tabs => tabs.Labels, new TabsLabels
            {
                MoveBack = "Earlier", MoveForward = "Later", MoveToStart = "First", MoveToEnd = "Last",
            })
            .Add(tabs => tabs.ChildContent, WithIntroAfterOverview));

        foreach (var item in new[] { "Earlier", "Later", "First", "Last" })
        {
            await cut.Tb().Tabs().ChooseFromTabMenuAsync("Intro", item);
        }

        Assert.Equal([0, 2, 0, 3], moves.Select(move => move.To));
    }

    // The tabs script reports the order the tabs render in, as it does once the app has moved one.
    private static Task ReportMarkupOrderAsync(IRenderedComponent<ReorderHost> cut,
        DotNetObjectReference<TabOrder> order)
    {
        var ids = cut.FindAll("[data-part=tab-anchor]").Select(anchor => anchor.GetAttribute("data-tab")!).ToArray();
        return cut.InvokeAsync(() => order.Value.OnReorder(ids));
    }

    // Keyed tabs the user can move, made by OnReorder; the selection is bound by index and CanChange counts its asks.
    private sealed class ReorderHost : ComponentBase
    {
        public List<string> Stops { get; } = ["Trailhead", "Falls", "Lake"];

        public List<TabMove> Moves { get; } = [];

        public int Asked { get; private set; }

        [Parameter]
        public int Index { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbTabs>(0);
            builder.AddAttribute(1, nameof(TbTabs.Reorderable), true);
            builder.AddAttribute(2, nameof(TbTabs.OnReorder), EventCallback.Factory.Create<TabMove>(this, move =>
            {
                Moves.Add(move);
                move.ApplyTo(Stops);
            }));
            builder.AddAttribute(3, nameof(TbTabs.ActiveIndex), Index);
            builder.AddAttribute(4, nameof(TbTabs.ActiveIndexChanged),
                EventCallback.Factory.Create<int>(this, index => Index = index));
            builder.AddAttribute(5, nameof(TbTabs.CanChange), (Func<TabChange, Task<bool>>)(_ =>
            {
                Asked++;
                return Task.FromResult(true);
            }));
            builder.AddAttribute(6, nameof(TbTabs.ChildContent), (RenderFragment)(content =>
            {
                foreach (var stop in Stops)
                {
                    content.OpenComponent<TbTab>(7);
                    content.SetKey(stop);
                    content.AddAttribute(8, nameof(TbTab.Text), stop);
                    content.AddAttribute(9, nameof(TbTab.ChildContent),
                        (RenderFragment)(panel => panel.AddContent(0, $"{stop} panel")));
                    content.CloseComponent();
                }
            }));
            builder.CloseComponent();
        }
    }

    // The tabs script's callback, once the tabs have attached it.
    private Func<DotNetObjectReference<TabOrder>> SetUpOrder()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/tabs.js");
        AttachTabsAsync(module).GetAwaiter().GetResult();
        return () => (DotNetObjectReference<TabOrder>)module.Invocations["attachTabs"].Single().Arguments[1]!;
    }

    // The script hands back its handle inside an object; here a module of its own stands in for the handle.
    private async Task<BunitJSModuleInterop> AttachTabsAsync(BunitJSModuleInterop module)
    {
        var handle = JSInterop.SetupModule("tabs-handle");
        var reference = await JSInterop.JSRuntime.InvokeAsync<IJSObjectReference>("import", "tabs-handle");
        module.Setup<TabsAttachment?>("attachTabs", _ => true).SetResult(new TabsAttachment(reference));
        return handle;
    }

    private static void WithIntroAfterOverview(RenderTreeBuilder builder)
    {
        AddTab(builder, 0, "Overview", "Overview panel");
        AddTab(builder, 5, "Intro", "Intro panel");
        AddTab(builder, 10, "Specs", "Specs panel");
        AddTab(builder, 20, "Reviews", "Reviews panel");
    }

    [Fact]
    public void Render_ShouldPutAGivenIdOnTheTabAndNameItsPanelByIt_WhenTheTabHasOne()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.AriaLabel, "Product")
            .Add(tabs => tabs.ChildContent, SpecsTab("specs")));

        Assert.Equal("tab", Assert.Single(cut.FindAll("#specs")).GetAttribute("role"));
        Assert.Equal("specs", cut.Find("[role=tabpanel]").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Render_ShouldMoveTheTabsIdAndItsPanelsName_WhenTheGivenIdChanges()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.AriaLabel, "Product")
            .Add(tabs => tabs.ChildContent, SpecsTab("specs")));

        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, SpecsTab("details")));

        Assert.Equal("details", cut.Find("[role=tab]").Id);
        Assert.Equal("details", cut.Find("[role=tabpanel]").GetAttribute("aria-labelledby"));
    }

    // The dictionary is a new one each time the tabs render, as one written in the markup is.
    private static RenderFragment HeaderAttributesTab(string tour) => builder =>
    {
        builder.OpenComponent<TbTab>(0);
        builder.AddAttribute(1, nameof(TbTab.Text), "Leader");
        builder.AddAttribute(2, nameof(TbTab.HeaderAttributes),
            new Dictionary<string, object> { ["data-tour"] = tour, ["role"] = "button" });
        builder.AddAttribute(3, nameof(TbTab.ChildContent), (RenderFragment)(panel => panel.AddContent(0, "Name")));
        builder.CloseComponent();
    };

    private static RenderFragment HeaderClassTab(string? headerClass) => builder =>
    {
        builder.OpenComponent<TbTab>(0);
        builder.AddAttribute(1, nameof(TbTab.Text), "Leader");
        builder.AddAttribute(2, nameof(TbTab.HeaderClass), headerClass);
        builder.AddAttribute(3, nameof(TbTab.ChildContent), (RenderFragment)(panel => panel.AddContent(0, "Name")));
        builder.CloseComponent();
    };

    private static RenderFragment ErrorTab(string? error, bool invalid = false) => builder =>
    {
        AddTab(builder, 0, "Overview", "Overview panel");
        builder.OpenComponent<TbTab>(10);
        builder.AddAttribute(11, nameof(TbTab.Text), "Labels");
        builder.AddAttribute(12, nameof(TbTab.Error), error);
        builder.AddAttribute(13, nameof(TbTab.Invalid), invalid);
        builder.AddAttribute(14, nameof(TbTab.ChildContent),
            (RenderFragment)(panel => panel.AddContent(0, "Label fields")));
        builder.CloseComponent();
    };

    private static RenderFragment SpecsTab(string id) => builder =>
    {
        builder.OpenComponent<TbTab>(0);
        builder.AddAttribute(1, nameof(TbTab.Text), "Specs");
        builder.AddAttribute(2, "id", id);
        builder.AddAttribute(3, nameof(TbTab.ChildContent),
            (RenderFragment)(panel => panel.AddContent(0, "Specs panel")));
        builder.CloseComponent();
    };

    private IRenderedComponent<TbTabs> RenderTabs(int active = 0, Action<int>? changed = null, bool keepAlive = false,
        int disabledIndex = -1, Func<TabChange, Task<bool>>? canChange = null) =>
        Render<TbTabs>(parameters => parameters
            .Add(tabs => tabs.ActiveIndex, active)
            .Add(tabs => tabs.ActiveIndexChanged, (int index) => changed?.Invoke(index))
            .Add(tabs => tabs.CanChange, canChange)
            .Add(tabs => tabs.KeepAlive, keepAlive)
            .Add(tabs => tabs.AriaLabel, "Product")
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
            {
                AddTab(builder, 0, "Overview", "Overview panel", disabledIndex == 0);
                AddTab(builder, 10, "Specs", "Specs panel", disabledIndex == 1);
                AddTab(builder, 20, "Reviews", "Reviews panel", disabledIndex == 2);
            })));

    [Fact]
    public void Render_ShouldShowACloseMarkAndNameItsKeys_WhenATabCanClose()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, ClosableTabs(() => { })));

        var tabs = cut.FindAll("[role=tab]");
        Assert.Equal(["Overview", "Specs", "Reviews"], tabs.Select(tab => tab.TextContent));
        Assert.Equal([null, "Delete Backspace", null], tabs.Select(tab => tab.GetAttribute("aria-keyshortcuts")));
        var mark = Assert.Single(cut.FindAll("[data-part=close]"));
        Assert.Equal("true", mark.GetAttribute("aria-hidden"));
        Assert.Same(tabs[1], mark.Closest("[role=tab]"));
    }

    [Fact]
    public void Render_ShouldDescribeAClosableTabByHowToCloseIt_WhenATabCanClose()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, ClosableTabs(() => { })));

        var tabs = cut.FindAll("[role=tab]");
        Assert.Null(tabs[0].GetAttribute("aria-describedby"));
        var hint = cut.Find($"#{tabs[1].GetAttribute("aria-describedby")}");
        Assert.Equal("Press Delete to close", hint.TextContent);
        Assert.Null(hint.Closest("[role=tablist]"));
    }

    [Fact]
    public void Render_ShouldKeepAHeadersOwnDescriptionAndShortcuts_WhenItsTabCanCloseOrNot()
    {
        RenderFragment Tab(string text, bool closable) => builder =>
        {
            builder.OpenComponent<TbTab>(0);
            builder.SetKey(text);
            builder.AddAttribute(1, nameof(TbTab.Text), text);
            builder.AddAttribute(2, nameof(TbTab.HeaderAttributes), new Dictionary<string, object>
            {
                ["aria-describedby"] = "note",
                ["aria-keyshortcuts"] = "Control+W",
            });
            if (closable)
            {
                builder.AddAttribute(3, nameof(TbTab.OnClose), EventCallback.Factory.Create(this, () => { }));
            }

            builder.CloseComponent();
        };

        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, builder =>
        {
            Tab("Kept", false)(builder);
            Tab("Closable", true)(builder);
        }));

        var tabs = cut.FindAll("[role=tab]");
        Assert.Equal(("note", "Control+W"),
            (tabs[0].GetAttribute("aria-describedby"), tabs[0].GetAttribute("aria-keyshortcuts")));
        // A closable tab adds its own to both lists.
        var described = tabs[1].GetAttribute("aria-describedby")!.Split(' ');
        Assert.Equal("note", described[0]);
        Assert.Equal("Press Delete to close", cut.Find($"#{described[1]}").TextContent);
        Assert.Equal("Control+W Delete Backspace", tabs[1].GetAttribute("aria-keyshortcuts"));
    }

    [Fact]
    public void Labels_ShouldWordTheCloseHint_WhenGiven()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, ClosableTabs(() => { }))
            .Add(tabs => tabs.Labels, new TabsLabels { CloseHint = "Delete closes this tab" }));

        Assert.Equal("Delete closes this tab",
            cut.Find($"#{cut.FindAll("[role=tab]")[1].GetAttribute("aria-describedby")}").TextContent);
    }

    [Fact]
    public void Labels_ShouldWordTheErrorOfAnInvalidTab_WhenGiven()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, ErrorTab(null, invalid: true))
            .Add(tabs => tabs.Labels, new TabsLabels { HasErrors = "Fix this tab" }));

        Assert.Equal("Fix this tab", cut.Tb().Tabs().ErrorOf("Labels"));
    }

    [Fact]
    public void Render_ShouldShowNoCloseMark_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, ClosableTabs(() => { })));

        Assert.Empty(cut.FindAll("[data-part=close], [data-part=close-selected]"));
        Assert.Null(cut.FindAll("[role=tab]")[1].GetAttribute("aria-keyshortcuts"));
    }

    [Fact]
    public void Render_ShouldPutAButtonThatClosesTheSelectedTabAfterTheList_WhenThatTabCanClose()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, ClosableTabs(() => { })));
        Assert.Empty(cut.FindAll("[data-part=close-selected]"));

        cut.FindAll("[role=tab]")[1].Click();

        var button = cut.Find("[role=tablist] + [data-part=close-selected]");
        Assert.Equal("-1", button.GetAttribute("tabindex"));
        Assert.Equal("Close Specs", Choices.NameOf(button));
    }

    [Theory]
    [InlineData("Remove {0} from the row", "Remove Specs from the row")]
    [InlineData("{0} schließen", "Specs schließen")]
    public void Labels_ShouldNameTheButtonThatClosesTheSelectedTab_WhenGiven(string label, string name)
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, ClosableTabs(() => { }))
            .Add(tabs => tabs.Labels, new TabsLabels { CloseTab = label }));

        cut.FindAll("[role=tab]")[1].Click();

        Assert.Equal(name, Choices.NameOf(cut.Find("[data-part=close-selected]")));
    }

    [Fact]
    public void Close_ShouldRaiseOnCloseWithoutSelectingTheTab_WhenItsMarkIsClicked()
    {
        var events = new List<string>();
        var cut = Render<TbTabs>(parameters => parameters
            .Add(tabs => tabs.ActiveIndexChanged, (int index) => events.Add($"selected {index}"))
            .Add(tabs => tabs.ChildContent, ClosableTabs(() => events.Add("closed"))));

        cut.Find("[data-part=close]").Click();

        Assert.Equal(["closed"], events);
        Assert.Equal("Overview panel", cut.Find("[role=tabpanel]").TextContent.Trim());
    }

    [Fact]
    public async Task Close_ShouldAskOnce_WhenTheMarkIsClickedAgainWhileOnCloseRuns()
    {
        var closes = 0;
        var held = new TaskCompletionSource();
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            AddTab(builder, 0, "Overview", "Overview panel");
            builder.OpenComponent<TbTab>(10);
            builder.AddAttribute(11, nameof(TbTab.Text), "Specs");
            builder.AddAttribute(12, nameof(TbTab.OnClose), EventCallback.Factory.Create(this, () =>
            {
                closes++;
                return held.Task;
            }));
            builder.CloseComponent();
        })));

        cut.Find("[data-part=close]").Click();
        cut.Find("[data-part=close]").Click();
        Assert.Equal(1, closes);
        // Once the first close ends, the tab can be asked again.
        await cut.InvokeAsync(held.SetResult);
        cut.Find("[data-part=close]").Click();

        Assert.Equal(2, closes);
    }

    [Fact]
    public async Task Delete_ShouldRaiseOnCloseOnlyForAClosableTab_WhenTheScriptReportsIt()
    {
        var order = SetUpOrder();
        var closed = 0;
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, ClosableTabs(() => closed++)));
        var tabs = cut.FindAll("[role=tab]");

        foreach (var tab in tabs)
        {
            await cut.InvokeAsync(() => order().Value.OnClose(tab.Id!));
        }

        Assert.Equal(1, closed);
    }

    [Fact]
    public void Close_ShouldLeaveFocusAlone_WhenTheParentKeepsTheTabAndRemovesItLater()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, ClosableTabs(() => { })));

        cut.Find("[data-part=close]").Click();
        cut.Render(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            AddTab(builder, 0, "Overview", "Overview panel");
            AddTab(builder, 20, "Reviews", "Reviews panel");
        })));

        Assert.Equal(2, cut.FindAll("[role=tab]").Count);
        Assert.Empty(JSInterop.Invocations["Blazor._internal.domWrapper.focus"]);
    }

    [Fact]
    public void Render_ShouldEndTheRowWithAnAddButtonThatRaisesOnAdd_WhenGivenOnAdd()
    {
        var added = 0;
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.OnAdd, () => added++)
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel"))));

        var actions = cut.Find("[role=tablist]").NextElementSibling!;
        Assert.Contains("tb-tabs__actions", actions.ClassList);
        Assert.Contains("tb-tabs--actions", cut.Find(".tb-tabs").ClassList);
        var add = actions.QuerySelector("[data-part=add]")!;
        Assert.Equal("Add tab", add.GetAttribute("aria-label"));
        add.Click();
        Assert.Equal(1, added);
    }

    [Fact]
    public void Render_ShouldPutAHiddenScrollButtonAtEachEndOfTheRow_WhenScrollButtonsIsSet()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ScrollButtons, true)
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel"))));

        var list = cut.Find("[role=tablist]");
        var start = list.PreviousElementSibling!;
        var end = list.NextElementSibling!;
        Assert.Contains("tb-tabs--scrolls", cut.Find(".tb-tabs").ClassList);
        Assert.True(start.HasAttribute("hidden") && end.HasAttribute("hidden"));
        Assert.Equal(("Scroll to earlier tabs", "-1"), (start.QuerySelector("[data-part=scroll-start]")!
            .GetAttribute("aria-label"), start.QuerySelector("button")!.GetAttribute("tabindex")));
        Assert.Equal("Scroll to later tabs", end.QuerySelector("[data-part=scroll-end]")!.GetAttribute("aria-label"));
    }

    [Fact]
    public void Render_ShouldNameTheScrollButtonsByTheLabels_WhenGivenThem()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ScrollButtons, true)
            .Add(tabs => tabs.Labels, new() { ScrollStart = "Earlier reports", ScrollEnd = "Later reports" })
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel"))));

        Assert.Equal(("Earlier reports", "Later reports"),
            (cut.Find("[data-part=scroll-start]").GetAttribute("aria-label"),
                cut.Find("[data-part=scroll-end]").GetAttribute("aria-label")));
    }

    [Fact]
    public void Render_ShouldPutNoScrollButtons_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ScrollButtons, true)
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel"))));

        Assert.Empty(cut.FindAll(".tb-tabs__scroll"));
    }

    [Theory]
    [InlineData(Placement.Start), InlineData(Placement.End)]
    public void Render_ShouldPointTheScrollButtonsUpAndDown_WhenTheTabsStandInAColumn(Placement placement)
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ScrollButtons, true)
            .Add(tabs => tabs.Placement, placement)
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel"))));

        var list = cut.Find("[role=tablist]");
        Assert.Contains($"d=\"{list.PreviousElementSibling!.QuerySelector("path")!.GetAttribute("d")}\"",
            BuiltInIcons.ChevronUp.Svg);
        Assert.Contains($"d=\"{list.NextElementSibling!.QuerySelector("path")!.GetAttribute("d")}\"",
            BuiltInIcons.ChevronDown.Svg);
        Assert.Equal(("Scroll to earlier tabs", "Scroll to later tabs"),
            (cut.Find("[data-part=scroll-start]").GetAttribute("aria-label"),
                cut.Find("[data-part=scroll-end]").GetAttribute("aria-label")));
    }

    [Fact]
    public void Render_ShouldAddPartClasses_WhenClassesAreSet()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.OnAdd, () => { })
            .Add(tabs => tabs.ScrollButtons, true)
            .Add(tabs => tabs.Classes, new TabsClasses
            {
                List = "my-list", Tab = "my-tab", Icon = "my-icon", Close = "my-close", Panel = "my-panel",
                Add = "my-add", ScrollButton = "my-scroll",
            })
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTab>(0);
                builder.AddAttribute(1, nameof(TbTab.Text), "Overview");
                builder.AddAttribute(2, nameof(TbTab.Icon), BuiltInIcons.Plus);
                builder.AddAttribute(3, nameof(TbTab.OnClose), EventCallback.Factory.Create(this, () => { }));
                builder.AddAttribute(4, nameof(TbTab.ChildContent),
                    (RenderFragment)(panel => panel.AddContent(0, "Panel")));
                builder.CloseComponent();
            })));

        Assert.Contains("my-list", cut.Find("[data-part=list]").ClassList);
        Assert.Contains("my-tab", cut.Find("[data-part=tab]").ClassList);
        Assert.Contains("my-icon", cut.Find("[data-part=tab] [data-part=icon]").ClassList);
        Assert.Contains("my-close", cut.Find("[data-part=close]").ClassList);
        Assert.Contains("my-panel", cut.Find("[data-part=panel]").ClassList);
        Assert.Contains("my-add", cut.Find("[data-part=add]").ClassList);
        var scrolls = cut.FindAll("[data-part^=scroll-]");
        Assert.Equal(2, scrolls.Count);
        Assert.All(scrolls, button => Assert.Contains("my-scroll", button.ClassList));
    }

    [Fact]
    public void Render_ShouldNameTheAddButtonByTheLabels_WhenGivenOne()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.OnAdd, () => { })
            .Add(tabs => tabs.Labels, new() { Add = "New report" })
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel"))));

        Assert.Equal("New report", cut.Find("[data-part=add]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Start_ShouldComeBeforeTheTabListInACellOfItsOwn_WhenGiven()
    {
        var plain = RenderTabs();
        var cut = Render<TbTabs>(parameters => parameters
            .Add(tabs => tabs.Start, "<button type=\"button\">Reports</button>")
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel"))));

        Assert.Empty(plain.FindAll(".tb-tabs__start"));
        Assert.DoesNotContain("tb-tabs--start", plain.Find(".tb-tabs").ClassList);
        var start = cut.Find("[role=tablist]").PreviousElementSibling!;
        Assert.Contains("tb-tabs__start", start.ClassList);
        Assert.Equal("Reports", start.TextContent);
        Assert.Contains("tb-tabs--start", cut.Find(".tb-tabs").ClassList);
    }

    [Fact]
    public void End_ShouldFollowTheAddButtonAfterTheTabList_WhenGiven()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.OnAdd, () => { })
            .Add(tabs => tabs.End, "<button type=\"button\">Share</button>")
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel"))));

        var actions = cut.Find("[role=tablist]").NextElementSibling!;
        Assert.Contains("tb-tabs__actions", actions.ClassList);
        Assert.Equal("add", actions.FirstElementChild!.GetAttribute("data-part"));
        Assert.Equal("Share", actions.LastElementChild!.TextContent);
    }

    [Fact]
    public void End_ShouldEndTheRow_WhenThePageIsStaticAndHasNoAddButton()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.OnAdd, () => { })
            .Add(tabs => tabs.End, "<button type=\"button\">Share</button>")
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel"))));

        Assert.Contains("tb-tabs--actions", cut.Find(".tb-tabs").ClassList);
        Assert.Equal("Share", cut.Find(".tb-tabs__actions").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-part=add]"));
    }

    [Fact]
    public void Render_ShouldShowNoAddButton_WhenNoOnAddIsGivenOrThePageIsStatic()
    {
        var plain = RenderTabs();
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var @static = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.OnAdd, () => { })
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder => AddTab(builder, 0, "Overview", "Panel"))));

        Assert.Empty(plain.FindAll("[data-part=add]"));
        Assert.Empty(@static.FindAll("[data-part=add]"));
        Assert.DoesNotContain("tb-tabs--actions", @static.Find(".tb-tabs").ClassList);
    }

    [Fact]
    public void Close_ShouldFocusTheEnabledTabBefore_WhenTheNextTabIsDisabled()
    {
        var cut = Render<ClosingHost>(parameters => parameters.Add(host => host.DisabledText, "Reviews"));

        cut.FindAll("[data-part=close]")[1].Click();

        Assert.Equal(["Overview", "Reviews"], cut.FindAll("[role=tab]").Select(tab => tab.TextContent));
        Assert.Equal(Header(cut, "Overview").Id, FocusedReference().Id);
    }

    [Fact]
    public async Task Close_ShouldFocusTheNextTab_WhenOnCloseRemovesTheTabAfterAwaiting()
    {
        var answer = new TaskCompletionSource();
        var cut = Render<ClosingHost>(parameters => parameters.Add(host => host.Answer, answer.Task));
        cut.FindAll("[data-part=close]")[1].Click();
        Assert.Equal(3, cut.FindAll("[role=tab]").Count);

        await cut.InvokeAsync(answer.SetResult);

        Assert.Equal(["Overview", "Reviews"], cut.FindAll("[role=tab]").Select(tab => tab.TextContent));
        Assert.Equal(Header(cut, "Reviews").Id, FocusedReference().Id);
    }

    [Theory, InlineData("key"), InlineData("index")]
    public void Close_ShouldFocusTheTabTheAppSelects_WhenTheClosedTabWasTheSelectedOne(string bound)
    {
        var cut = Render<ClosingHost>(parameters => parameters.Add(host => host.Selects, bound));
        cut.FindAll("[role=tab]")[1].Click();

        cut.FindAll("[data-part=close]")[1].Click();

        // Reviews is the tab beside Specs, and Overview the one the host selects as it removes Specs.
        Assert.Equal(["Overview", "Reviews"], cut.FindAll("[role=tab]").Select(tab => tab.TextContent));
        Assert.Equal("true", cut.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
        Assert.Equal(Header(cut, "Overview").Id, FocusedReference().Id);
    }

    [Fact]
    public void Close_ShouldFocusTheTabTheAppSelects_WhenTheSelectedTabsButtonIsPressed()
    {
        var cut = Render<ClosingHost>(parameters => parameters.Add(host => host.Selects, "key"));
        cut.FindAll("[role=tab]")[1].Click();

        cut.Find("[data-part=close-selected]").Click();

        Assert.Equal(["Overview", "Reviews"], cut.FindAll("[role=tab]").Select(tab => tab.TextContent));
        Assert.Equal(Header(cut, "Overview").Id, FocusedReference().Id);
    }

    [Fact]
    public void Close_ShouldFocusTheTabBesideIt_WhenTheClosedTabWasSelectedAndTheAppSelectsNone()
    {
        var cut = Render<ClosingHost>(parameters => parameters.Add(host => host.Selects, "no key"));
        cut.FindAll("[role=tab]")[1].Click();

        cut.FindAll("[data-part=close]")[1].Click();

        Assert.DoesNotContain(cut.FindAll("[role=tab]"), tab => tab.GetAttribute("aria-selected") == "true");
        Assert.Equal(Header(cut, "Reviews").Id, FocusedReference().Id);
    }

    [Fact]
    public void Close_ShouldFocusTheTabBesideIt_WhenTheClosedTabWasSelectedAndTheAppSelectsADisabledTab()
    {
        var cut = Render<ClosingHost>(parameters => parameters.Add(host => host.Selects, "key")
            .Add(host => host.DisabledText, "Overview"));
        cut.FindAll("[role=tab]")[1].Click();

        cut.FindAll("[data-part=close]")[0].Click();

        // Overview, which the host selects, is disabled, so focus goes to Reviews, beside Specs.
        Assert.Equal("true", cut.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
        Assert.Equal(Header(cut, "Reviews").Id, FocusedReference().Id);
    }

    [Fact]
    public async Task Close_ShouldFocusTheTabBesideIt_WhenTheAppHadSelectedNoneSinceTheClosedTabWasSelected()
    {
        var cut = Render<ClosingHost>(parameters => parameters.Add(host => host.Selects, "key"));
        cut.FindAll("[role=tab]")[1].Click();
        await cut.InvokeAsync(() => cut.Instance.Select("none"));

        cut.FindAll("[data-part=close]")[1].Click();

        // Specs was the last tab to be selected, but no tab was selected when it was closed.
        Assert.Equal("true", cut.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
        Assert.Equal(Header(cut, "Reviews").Id, FocusedReference().Id);
    }

    [Fact]
    public void Close_ShouldFocusTheTabBesideIt_WhenTheClosedTabWasNotSelectedAndTheAppSelectsAnother()
    {
        var cut = Render<ClosingHost>(parameters => parameters.Add(host => host.Selects, "key"));
        cut.FindAll("[role=tab]")[2].Click();

        cut.FindAll("[data-part=close]")[1].Click();

        Assert.Equal("true", cut.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
        Assert.Equal(Header(cut, "Reviews").Id, FocusedReference().Id);
    }

    // bUnit's markup loses a re-rendered header's reference id, so the tab's own reference is compared instead.
    private static ElementReference Header(IRenderedComponent<ClosingHost> cut, string text) =>
        cut.FindComponents<TbTab>().Single(tab => tab.Instance.Text == text).Instance.Header;

    private ElementReference FocusedReference() => (ElementReference)JSInterop.VerifyFocusAsyncInvoke().Arguments[0]!;

    // Every tab can be closed, and is removed once Answer completes, when one is given. With Selects, the host binds
    // the selection by "key" or by "index", and selects Overview as it removes a tab; with "no key" it binds by key
    // and selects a key no tab has.
    private sealed class ClosingHost : ComponentBase
    {
        private readonly List<string> _tabs = ["Overview", "Specs", "Reviews"];
        private string? _key = "Overview";
        private int _index;

        [Parameter]
        public string? DisabledText { get; set; }

        [Parameter]
        public Task? Answer { get; set; }

        [Parameter]
        public string? Selects { get; set; }

        public void Select(string? key)
        {
            _key = key;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbTabs>(0);
            if (Selects is "key" or "no key")
            {
                builder.AddAttribute(7, nameof(TbTabs.ActiveKey), _key);
                builder.AddAttribute(8, nameof(TbTabs.ActiveKeyChanged),
                    EventCallback.Factory.Create<string?>(this, key => _key = key));
            }
            else if (Selects == "index")
            {
                builder.AddAttribute(9, nameof(TbTabs.ActiveIndex), _index);
                builder.AddAttribute(10, nameof(TbTabs.ActiveIndexChanged),
                    EventCallback.Factory.Create<int>(this, index => _index = index));
            }

            builder.AddAttribute(1, nameof(TbTabs.ChildContent), (RenderFragment)(content =>
            {
                foreach (var text in _tabs)
                {
                    content.OpenComponent<TbTab>(2);
                    content.SetKey(text);
                    content.AddAttribute(3, nameof(TbTab.Text), text);
                    content.AddAttribute(11, nameof(TbTab.Key), Selects is "key" or "no key" ? text : null);
                    content.AddAttribute(4, nameof(TbTab.Disabled), text == DisabledText);
                    content.AddAttribute(5, nameof(TbTab.OnClose), EventCallback.Factory.Create(this, async () =>
                    {
                        await (Answer ?? Task.CompletedTask);
                        _tabs.Remove(text);
                        (_key, _index) = (Selects == "no key" ? "none" : "Overview", 0);
                    }));
                    content.AddAttribute(6, nameof(TbTab.ChildContent),
                        (RenderFragment)(panel => panel.AddContent(0, $"{text} panel")));
                    content.CloseComponent();
                }
            }));
            builder.CloseComponent();
        }
    }

    // Specs and Reviews hear OnClose, but only Specs can be closed, since Reviews is disabled.
    private RenderFragment ClosableTabs(Action onClose) => builder =>
    {
        AddTab(builder, 0, "Overview", "Overview panel");
        Add(10, "Specs", disabled: false);
        Add(20, "Reviews", disabled: true);

        void Add(int sequence, string text, bool disabled)
        {
            builder.OpenComponent<TbTab>(sequence);
            builder.AddAttribute(sequence + 1, nameof(TbTab.Text), text);
            builder.AddAttribute(sequence + 2, nameof(TbTab.Disabled), disabled);
            builder.AddAttribute(sequence + 3, nameof(TbTab.OnClose), EventCallback.Factory.Create(this, onClose));
            builder.AddAttribute(sequence + 4, nameof(TbTab.ChildContent),
                (RenderFragment)(panel => panel.AddContent(0, $"{text} panel")));
            builder.CloseComponent();
        }
    };

    private static void AddTab(RenderTreeBuilder builder, int sequence, string text, string content,
        bool disabled = false, string? key = null)
    {
        builder.OpenComponent<TbTab>(sequence);
        builder.AddAttribute(sequence + 1, nameof(TbTab.Text), text);
        builder.AddAttribute(sequence + 2, nameof(TbTab.Disabled), disabled);
        builder.AddAttribute(sequence + 3, nameof(TbTab.ChildContent),
            (RenderFragment)(panel => panel.AddContent(0, content)));
        builder.AddAttribute(sequence + 4, nameof(TbTab.Key), key);
        builder.CloseComponent();
    }
}
