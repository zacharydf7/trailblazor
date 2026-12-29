using System.Diagnostics.Metrics;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor.Tests.Components;

public class TbAppShellTests : BunitContext
{
    public TbAppShellTests()
    {
        this.AddTrailblazor();
    }

    private static readonly RenderFragment Bar = builder =>
    {
        builder.OpenComponent<TbAppBar>(0);
        builder.AddComponentParameter(1, nameof(TbAppBar.ChildContent), (RenderFragment)(title => title.AddContent(0,
            "Trail log")));
        builder.CloseComponent();
    };

    private static readonly RenderFragment Menu = builder =>
    {
        builder.OpenComponent<TbNavMenu>(0);
        builder.AddComponentParameter(1, nameof(TbNavMenu.ChildContent), (RenderFragment)(links =>
        {
            links.OpenComponent<TbNavLink>(0);
            links.AddComponentParameter(1, nameof(TbNavLink.Href), "trails");
            links.AddComponentParameter(2, nameof(TbNavLink.ChildContent), (RenderFragment)(text => text.AddContent(0,
                "Trails")));
            links.CloseComponent();
        }));
        builder.CloseComponent();
    };

    private FakeBrowserService Browser => Services.GetRequiredService<FakeBrowserService>();

    private IRenderedComponent<TbAppShell> RenderShell(Action<ComponentParameterCollectionBuilder<TbAppShell>>?
        configure = null) => Render<TbAppShell>(parameters =>
    {
        parameters.Add(shell => shell.Header, Bar).Add(shell => shell.Navigation, Menu)
            .Add(shell => shell.Footer, "Made on the trail").AddChildContent("Today's hikes");
        configure?.Invoke(parameters);
    });

    [Fact]
    public void Render_ShouldLayOutTheLandmarksAndASkipLink_WhenGivenEachPart()
    {
        var cut = RenderShell();

        var main = cut.Find("main");
        var nav = cut.Find("nav[data-part=navigation]");

        Assert.Equal("Main", nav.GetAttribute("aria-label"));
        Assert.Equal(("-1", "Today's hikes"), (main.GetAttribute("tabindex"), main.TextContent));
        Assert.EndsWith($"#{main.Id}", cut.Find("[data-part=skip-link]").GetAttribute("href"));
        Assert.Equal("Skip to content", cut.Find("[data-part=skip-link]").TextContent);
        Assert.Equal("Trail log", cut.Find("header[data-part=app-bar] [data-part=title]").TextContent);
        Assert.Equal("Made on the trail", cut.Find("footer").TextContent);
    }

    [Fact]
    public void MenuButton_ShouldOpenTheNavigationInADrawer_WhenPressed()
    {
        var changes = new List<bool>();
        var cut = RenderShell(parameters => parameters.Add(shell => shell.NavigationOpenChanged,
            (bool open) => changes.Add(open)));
        var button = cut.Find("[data-part=menu-button]");
        Assert.Equal(("Navigation", "false", "dialog"), (button.GetAttribute("aria-label"),
            button.GetAttribute("aria-expanded"), button.GetAttribute("aria-haspopup")));

        button.Click();

        var drawer = cut.Find("dialog");
        Assert.Equal("Navigation", drawer.QuerySelector("h2")!.TextContent);
        Assert.Equal("Main", drawer.QuerySelector("nav")!.GetAttribute("aria-label"));
        Assert.Equal("true", cut.Find("[data-part=menu-button]").GetAttribute("aria-expanded"));
        Assert.Equal([true], changes);
    }

    [Fact]
    public void Drawer_ShouldKeepItsCloseButton_WhenTheAppTurnsItOffForItsDialogs()
    {
        Services.Configure<TrailblazorOptions>(options => options.Dialogs.CloseButton = false);

        var cut = RenderShell(parameters => parameters.Add(shell => shell.NavigationOpen, true));

        Assert.Single(cut.FindAll("dialog [data-part=close]"));
    }

    [Fact]
    public void Navigation_ShouldCloseTheDrawer_WhenTheAddressChanges()
    {
        var cut = RenderShell(parameters => parameters.Add(shell => shell.NavigationOpen, true));
        Assert.Single(cut.FindAll("dialog"));

        Services.GetRequiredService<NavigationManager>().NavigateTo("trails");

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("dialog")));
    }

    [Fact]
    public async Task TelemetryName_ShouldCountOpeningClosingAndCollapsingTheNavigation_WhenGiven()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var cut = RenderShell(parameters => parameters.Add(shell => shell.TelemetryName, "main-shell"));

        cut.Find("[data-part=menu-button]").Click();
        // A slow first click lets its busy timer post to the renderer, which would queue a click that isn't awaited.
        await cut.Find("[data-part=collapse-button]").ClickAsync(new());

        Assert.Equal(["open", "collapse"],
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.action"]));
    }

    [Fact]
    public void CollapseButton_ShouldNarrowTheNavigationToARail_WhenPressed()
    {
        var changes = new List<bool>();
        var cut = RenderShell(parameters => parameters.Add(shell => shell.NavigationCollapsedChanged,
            (bool collapsed) => changes.Add(collapsed)));
        var button = cut.Find("[data-part=collapse-button]");
        Assert.Equal(("true", cut.Find("nav[data-part=navigation]").Id), (button.GetAttribute("aria-expanded"),
            button.GetAttribute("aria-controls")));

        button.Click();

        Assert.Contains("tb-app-shell--collapsed", cut.Find("[data-part=app-shell]").ClassList);
        Assert.Equal("false", cut.Find("[data-part=collapse-button]").GetAttribute("aria-expanded"));
        Assert.Equal([true], changes);
    }

    [Fact]
    public void Render_ShouldLeaveOutTheMenuButtons_WhenThereIsNoNavigation()
    {
        var cut = Render<TbAppShell>(parameters => parameters.Add(shell => shell.Header, Bar));

        Assert.Empty(cut.FindAll("[data-part=menu-button], [data-part=collapse-button], nav, dialog"));
        Assert.Contains("tb-app-shell--no-navigation", cut.Find("[data-part=app-shell]").ClassList);
    }

    [Fact]
    public void Render_ShouldUseTheGivenLabels_WhenTheyAreSet()
    {
        var cut = RenderShell(parameters => parameters.Add(shell => shell.Labels,
            new() { Navigation = "Trail log", Menu = "Menu", SkipLink = "Skip to the hikes" }));

        Assert.Equal("Trail log", cut.Find("nav").GetAttribute("aria-label"));
        Assert.Equal("Menu", cut.Find("[data-part=menu-button]").GetAttribute("aria-label"));
        Assert.Equal("Skip to the hikes", cut.Find("[data-part=skip-link]").TextContent);
    }

    private IRenderedComponent<TbAppShell> RenderWithAside(bool open, List<bool> changes) => RenderShell(parameters =>
        parameters.Add(shell => shell.Aside, "Saddle loop, 12 km").Add(shell => shell.AsideOpen, open)
            .Add(shell => shell.AsideOpenChanged, (bool opened) => changes.Add(opened))
            .Add(shell => shell.Labels, new() { Aside = "Trip details" }));

    [Fact]
    public void Aside_ShouldSitBesideThePageAsANamedLandmark_WhenOpenOnAWideWindow()
    {
        var cut = RenderWithAside(open: true, []);

        var aside = cut.Find("aside[data-part=aside]");
        Assert.Equal(("Trip details", "Saddle loop, 12 km"), (aside.GetAttribute("aria-label"), aside.TextContent));
        Assert.Equal("main", aside.PreviousElementSibling!.LocalName);
        Assert.Contains("tb-app-shell--aside", cut.Find("[data-part=app-shell]").ClassList);
        Assert.Empty(cut.FindAll("dialog"));
    }

    [Fact]
    public void Aside_ShouldBeLeftOut_WhenClosed()
    {
        var cut = RenderWithAside(open: false, []);

        Assert.Empty(cut.FindAll("aside, dialog"));
        Assert.DoesNotContain("tb-app-shell--aside", cut.Find("[data-part=app-shell]").ClassList);
    }

    [Fact]
    public void Aside_ShouldUseTheAppsTextForItsName_WhenNoLabelIsSet()
    {
        var cut = RenderShell(parameters => parameters.Add(shell => shell.Aside, "Saddle loop")
            .Add(shell => shell.AsideOpen, true));

        Assert.Equal("Side panel", cut.Find("aside").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Aside_ShouldOpenInADrawerFromTheEnd_WhenOpenedOnANarrowWindow()
    {
        await Browser.ResizeAsync(600, 800);
        var cut = RenderWithAside(open: false, []);

        cut.Render(parameters => parameters.Add(shell => shell.AsideOpen, true));

        var drawer = cut.Find("dialog");
        Assert.Contains("tb-drawer--end", drawer.ClassList);
        Assert.Equal("Trip details", drawer.QuerySelector("h2")!.TextContent);
        Assert.Equal("Trip details", drawer.QuerySelector("aside")!.GetAttribute("aria-label"));
        Assert.Empty(cut.FindAll("aside[data-part=aside]"));
        Assert.DoesNotContain("tb-app-shell--aside", cut.Find("[data-part=app-shell]").ClassList);
    }

    [Fact]
    public async Task Aside_ShouldCloseAndSaySo_WhenItsDrawerIsDismissed()
    {
        var changes = new List<bool>();
        await Browser.ResizeAsync(600, 800);
        var cut = RenderWithAside(open: false, changes);
        cut.Render(parameters => parameters.Add(shell => shell.AsideOpen, true));

        await cut.Find("[data-part=close]").ClickAsync(new());

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("dialog")));
        Assert.Equal([false], changes);
    }

    [Fact]
    public async Task Aside_ShouldCloseAndSaySo_WhenTheWindowNarrows()
    {
        var changes = new List<bool>();
        var cut = RenderWithAside(open: true, changes);

        await cut.InvokeAsync(() => Browser.ResizeAsync(600, 800));

        Assert.Empty(cut.FindAll("aside, dialog"));
        Assert.Equal([false], changes);
    }

    [Fact]
    public async Task Aside_ShouldClose_WhenThePageOpensOnANarrowWindow()
    {
        var changes = new List<bool>();
        await Browser.ResizeAsync(600, 800);

        var cut = RenderWithAside(open: true, changes);

        Assert.Empty(cut.FindAll("aside, dialog"));
        Assert.Equal([false], changes);
    }

    [Fact]
    public async Task Aside_ShouldMoveFromItsDrawerToBesideThePage_WhenTheWindowWidens()
    {
        var changes = new List<bool>();
        await Browser.ResizeAsync(600, 800);
        var cut = RenderWithAside(open: false, changes);
        cut.Render(parameters => parameters.Add(shell => shell.AsideOpen, true));

        await cut.InvokeAsync(() => Browser.ResizeAsync(1024, 800));

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("dialog")));
        Assert.Single(cut.FindAll("aside[data-part=aside]"));
        Assert.Empty(changes);
    }

    [Fact]
    public async Task Aside_ShouldStayInItsDrawer_WhenTheWindowChangesBreakpointButStaysNarrow()
    {
        var changes = new List<bool>();
        await Browser.ResizeAsync(600, 800);
        var cut = RenderWithAside(open: false, changes);
        cut.Render(parameters => parameters.Add(shell => shell.AsideOpen, true));

        await cut.InvokeAsync(() => Browser.ResizeAsync(700, 800));

        Assert.Single(cut.FindAll("dialog"));
        Assert.Empty(changes);
    }

    [Theory]
    [InlineData(null, "tb-app-shell--drawer-below-md")]
    [InlineData(Breakpoint.Xs, "tb-app-shell--drawer-below-xs")]
    [InlineData(Breakpoint.Sm, "tb-app-shell--drawer-below-sm")]
    [InlineData(Breakpoint.Lg, "tb-app-shell--drawer-below-lg")]
    [InlineData(Breakpoint.Xl, "tb-app-shell--drawer-below-xl")]
    public void DrawerBelow_ShouldChooseTheStylesheetsRules_WhenGiven(Breakpoint? breakpoint, string modifier)
    {
        var cut = RenderShell(parameters =>
        {
            if (breakpoint is { } given)
            {
                parameters.Add(shell => shell.DrawerBelow, given);
            }
        });

        var classes = cut.Find("[data-part=app-shell]").ClassList;
        Assert.Equal(modifier, Assert.Single(classes, name => name.StartsWith("tb-app-shell--drawer-below")));
    }

    [Fact]
    public async Task DrawerBelow_ShouldOpenTheAsideInADrawer_WhenTheWindowIsNarrowerThanIt()
    {
        await Browser.ResizeAsync(1000, 800);
        var cut = RenderWithAside(open: false, []);

        cut.Render(parameters => parameters.Add(shell => shell.DrawerBelow, Breakpoint.Lg)
            .Add(shell => shell.AsideOpen, true));

        Assert.Single(cut.FindAll("dialog"));
        Assert.Empty(cut.FindAll("aside[data-part=aside]"));
    }

    [Fact]
    public async Task DrawerBelow_ShouldKeepTheAsideBesideThePage_WhenItIsXsOnAPhone()
    {
        var changes = new List<bool>();
        await Browser.ResizeAsync(390, 800);

        var cut = RenderShell(parameters => parameters.Add(shell => shell.Aside, "Saddle loop")
            .Add(shell => shell.AsideOpen, true).Add(shell => shell.DrawerBelow, Breakpoint.Xs)
            .Add(shell => shell.AsideOpenChanged, (bool opened) => changes.Add(opened)));

        Assert.Single(cut.FindAll("aside[data-part=aside]"));
        Assert.Empty(cut.FindAll("dialog"));
        Assert.Empty(changes);
    }

    [Fact]
    public async Task DrawerBelow_ShouldCloseTheAsideRatherThanOpenItsDrawer_WhenItRisesPastTheWindow()
    {
        var changes = new List<bool>();
        await Browser.ResizeAsync(1000, 800);
        var cut = RenderWithAside(open: true, changes);

        cut.Render(parameters => parameters.Add(shell => shell.DrawerBelow, Breakpoint.Lg));

        Assert.Empty(cut.FindAll("aside, dialog"));
        Assert.Equal([false], changes);
    }

    [Fact]
    public async Task Aside_ShouldCloseRatherThanReopenItsDrawer_WhenItsContentComesBack()
    {
        var changes = new List<bool>();
        await Browser.ResizeAsync(600, 800);
        var cut = RenderWithAside(open: false, changes);
        cut.Render(parameters => parameters.Add(shell => shell.AsideOpen, true));
        cut.Render(parameters => parameters.Add(shell => shell.Aside, (RenderFragment?)null));

        cut.Render(parameters => parameters.Add(shell => shell.Aside, "Saddle loop, 12 km"));

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("aside, dialog")));
        Assert.Equal([false], changes);
    }

    [Fact]
    public void BottomNavigation_ShouldBeANavigationLandmarkNamedLikeTheNavigation_WhenGiven()
    {
        var cut = RenderShell(parameters => parameters.Add(shell => shell.BottomNavigation, Menu)
            .Add(shell => shell.Labels, new() { Navigation = "Trail log" }));

        var bar = cut.Find("nav[data-part=bottom-navigation]");
        Assert.Equal("Trail log", bar.GetAttribute("aria-label"));
        Assert.Equal("Trails", bar.QuerySelector("a[data-part=link]")!.TextContent);
        Assert.Contains("tb-app-shell--bottom-navigation", cut.Find("[data-part=app-shell]").ClassList);
    }

    [Fact]
    public async Task DrawerBelow_ShouldKeepTheDrawerShutAndFocusTheContent_WhenTheFocusCheckAnswersLater()
    {
        var check = JSInterop.SetupModule("./_content/Trailblazor/app-shell.js")
            .Setup<bool>("heldOrDroppedFocus", _ => true);
        var changes = new List<bool>();
        await Browser.ResizeAsync(1000, 800);
        var cut = RenderWithAside(open: true, changes);

        cut.Render(parameters => parameters.Add(shell => shell.DrawerBelow, Breakpoint.Lg));
        Assert.Empty(cut.FindAll("dialog"));
        check.SetResult(true);

        cut.WaitForAssertion(() => JSInterop.VerifyFocusAsyncInvoke());
        Assert.Empty(cut.FindAll("aside, dialog"));
        Assert.Equal([false], changes);
    }

    [Fact]
    public void BottomNavigation_ShouldHide_WhileTheNavigationDrawerIsOpen()
    {
        var cut = RenderShell(parameters => parameters.Add(shell => shell.BottomNavigation, Menu));
        Assert.False(cut.Find("[data-part=bottom-navigation]").HasAttribute("hidden"));

        cut.Find("[data-part=menu-button]").Click();

        Assert.True(cut.Find("[data-part=bottom-navigation]").HasAttribute("hidden"));
    }

    [Fact]
    public void BottomNavigation_ShouldBeLeftOut_WhenNotGiven()
    {
        var cut = RenderShell();

        Assert.Empty(cut.FindAll("[data-part=bottom-navigation]"));
        Assert.DoesNotContain("tb-app-shell--bottom-navigation", cut.Find("[data-part=app-shell]").ClassList);
    }

    [Fact]
    public void AppBar_ShouldShowNoMenuButton_WhenItIsOutsideAShell()
    {
        var cut = Render<TbAppBar>(parameters => parameters.Add(bar => bar.Start, "logo")
            .Add(bar => bar.End, "account").AddChildContent("Trail log"));

        Assert.Empty(cut.FindAll("button"));
        Assert.Equal(["logo", "Trail log", "account"], new[] { "start", "title", "end" }
            .Select(part => cut.Find($"[data-part={part}]").TextContent));
    }

    [Fact]
    public void NavigationPosition_ShouldPutTheNavigationInARowInTheAppBar_WhenTop()
    {
        var cut = RenderShell(parameters => parameters.Add(shell => shell.NavigationPosition, NavigationPosition.Top)
            .Add(shell => shell.NavigationCollapsed, true));

        var navigation = cut.Find("header[data-part=app-bar] nav[data-part=navigation]");

        Assert.Equal("Main", navigation.GetAttribute("aria-label"));
        Assert.Equal("navigation", cut.Find("[data-part=title]").NextElementSibling!.GetAttribute("data-part"));
        Assert.Contains("tb-nav-menu--row", navigation.QuerySelector("ul")!.ClassList);
        Assert.Empty(cut.FindAll(".tb-app-shell__navigation, [data-part=collapse-button]"));
        Assert.Single(cut.FindAll("[data-part=menu-button]"));
        Assert.Contains("tb-app-shell--navigation-top", cut.Find("[data-part=app-shell]").ClassList);
        Assert.DoesNotContain("tb-app-shell--collapsed", cut.Find("[data-part=app-shell]").ClassList);
    }

    [Fact]
    public void NavigationPosition_ShouldOpenTheDrawerWithTheMenuInAColumn_WhenTop()
    {
        var cut = RenderShell(parameters => parameters.Add(shell => shell.NavigationPosition, NavigationPosition.Top));
        var bar = cut.Tb().NavMenu("Main").Element;

        cut.Find("[data-part=menu-button]").Click();

        var drawn = cut.Tb().NavMenu("Main").Element;
        Assert.NotNull(bar.Closest("header"));
        Assert.NotNull(drawn.Closest("dialog"));
        Assert.DoesNotContain("tb-nav-menu--row", drawn.ClassList);
    }
}
