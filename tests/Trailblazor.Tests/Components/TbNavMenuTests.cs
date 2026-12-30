using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor.Tests.Components;

public class TbNavMenuTests : BunitContext
{
    public TbNavMenuTests()
    {
        this.AddTrailblazor();
    }

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    private IRenderedComponent<TbNavMenu> RenderMenu() => Render<TbNavMenu>(parameters => parameters
        .AddChildContent<TbNavLink>(link => link.Add(l => l.Href, "").Add(l => l.Match, NavLinkMatch.All)
            .AddChildContent("Home"))
        .AddChildContent<TbNavLink>(link => link.Add(l => l.Href, "trails").AddChildContent("Trails"))
        .AddChildContent<TbNavGroup>(group => group.Add(g => g.Text, "Settings")
            .AddChildContent<TbNavLink>(link => link.Add(l => l.Href, "settings/profile").AddChildContent("Profile"))));

    private string? CurrentLink(IRenderedComponent<TbNavMenu> cut) =>
        cut.FindAll("a[aria-current=page]").SingleOrDefault()?.TextContent.Trim();

    [Theory]
    [InlineData("http://localhost/trails", "http://localhost/trails", NavLinkMatch.All, true)]
    [InlineData("http://localhost/trails/", "http://localhost/trails", NavLinkMatch.All, true)]
    [InlineData("http://localhost/trails?sort=name#top", "http://localhost/trails", NavLinkMatch.All, true)]
    [InlineData("http://localhost/trails/ridge", "http://localhost/trails", NavLinkMatch.All, false)]
    [InlineData("http://localhost/trails/ridge", "http://localhost/trails", NavLinkMatch.Prefix, true)]
    [InlineData("http://localhost/TRAILS", "http://localhost/trails", NavLinkMatch.Prefix, true)]
    [InlineData("http://localhost/trailheads", "http://localhost/trails", NavLinkMatch.Prefix, false)]
    [InlineData("http://localhost/trails", "http://localhost/", NavLinkMatch.All, false)]
    [InlineData("http://localhost/trails", "http://localhost/", NavLinkMatch.Prefix, true)]
    public void IsCurrent_ShouldMatchAsBlazorsNavLinkDoes_WhenGivenAnAddress(string current, string href,
        NavLinkMatch match, bool expected) => Assert.Equal(expected, TbNavLink.IsCurrent(current, href, match));

    [Fact]
    public void Render_ShouldListItsLinksAndMarkTheCurrentPage_WhenCalled()
    {
        Navigation.NavigateTo("trails/ridge-loop");

        var cut = RenderMenu();

        Assert.Equal(("UL", "list"), (cut.Find("[data-part=nav-menu]").TagName,
            cut.Find("[data-part=nav-menu]").GetAttribute("role")));
        Assert.Equal(["", "trails", "settings/profile"], cut.FindAll("a[data-part=link]")
            .Select(link => link.GetAttribute("href")));
        Assert.Equal("Trails", CurrentLink(cut));
        Assert.Contains("tb-nav-menu__link--current", cut.Find("a[aria-current]").ClassList);
    }

    [Fact]
    public void Render_ShouldMoveTheCurrentMark_WhenTheAddressChanges()
    {
        var cut = RenderMenu();
        Assert.Equal("Home", CurrentLink(cut));

        Navigation.NavigateTo("trails");

        cut.WaitForAssertion(() => Assert.Equal("Trails", CurrentLink(cut)));
    }

    private IRenderedComponent<TbNavMenu> RenderViews(bool? list, bool? map) =>
        Render<TbNavMenu>(parameters => parameters.AddChildContent(Views(list, map)));

    // Views an app picks by query share one path, which matching alone would mark on every link.
    private static RenderFragment Views(bool? list, bool? map) => builder =>
    {
        AddView(builder, 0, "List", list);
        AddView(builder, 10, "Map", map);
    };

    private static void AddView(RenderTreeBuilder builder, int sequence, string view, bool? current)
    {
        builder.OpenComponent<TbNavLink>(sequence);
        builder.AddAttribute(sequence + 1, nameof(TbNavLink.Href), $"trails?view={view.ToLowerInvariant()}");
        builder.AddAttribute(sequence + 2, nameof(TbNavLink.Current), current);
        builder.AddAttribute(sequence + 3, nameof(TbNavLink.ChildContent),
            (RenderFragment)(text => text.AddContent(0, view)));
        builder.CloseComponent();
    }

    [Fact]
    public void Current_ShouldMarkTheLink_WhenTrueOnAnAddressItDoesNotMatch()
    {
        Navigation.NavigateTo("settings");

        var cut = RenderViews(list: false, map: true);

        Assert.Equal("Map", CurrentLink(cut));
    }

    [Fact]
    public void Current_ShouldLeaveTheLinkUnmarked_WhenFalseOnAnAddressItMatches()
    {
        Navigation.NavigateTo("trails?view=map");

        var cut = RenderViews(list: false, map: false);

        Assert.Null(CurrentLink(cut));
    }

    [Fact]
    public void Current_ShouldMatchTheAddress_WhenNull()
    {
        Navigation.NavigateTo("trails?view=map");

        var cut = RenderViews(list: false, map: null);

        Assert.Equal("Map", CurrentLink(cut));
    }

    [Fact]
    public void Current_ShouldMoveTheMark_WhenTheAppChangesIt()
    {
        var cut = RenderViews(list: true, map: false);

        cut.Render(parameters => parameters.AddChildContent(Views(list: false, map: true)));

        Assert.Equal("Map", CurrentLink(cut));
    }

    [Fact]
    public void Group_ShouldOpenItsLinks_WhenItsButtonIsPressed()
    {
        var changes = new List<bool>();
        var cut = Render<TbNavMenu>(parameters => parameters.AddChildContent<TbNavGroup>(group => group
            .Add(g => g.Text, "Settings").Add(g => g.ExpandedChanged, (bool expanded) => changes.Add(expanded))
            .AddChildContent<TbNavLink>(link => link.Add(l => l.Href, "settings/profile").AddChildContent("Profile"))));
        var toggle = cut.Find("[data-part=group-toggle]");

        Assert.Equal("false", toggle.GetAttribute("aria-expanded"));
        Assert.True(cut.Find("[data-part=group-items]").HasAttribute("hidden"));
        Assert.Equal(cut.Find("[data-part=group-items]").Id, toggle.GetAttribute("aria-controls"));
        toggle.Click();

        Assert.Equal("true", cut.Find("[data-part=group-toggle]").GetAttribute("aria-expanded"));
        Assert.False(cut.Find("[data-part=group-items]").HasAttribute("hidden"));
        Assert.Equal([true], changes);
    }

    [Fact]
    public async Task Group_ShouldCountTheToggleOnceExpandedChangedHasFinished_WhenTheHandlerIsSlow()
    {
        var changed = new TaskCompletionSource();
        var cut = Render<TbNavMenu>(parameters => parameters.AddChildContent<TbNavGroup>(group => group
            .Add(g => g.Text, "Settings").Add(g => g.ExpandedChanged, (bool _) => changed.Task)
            .AddChildContent<TbNavLink>(link => link.Add(l => l.Href, "settings/profile").AddChildContent("Profile"))));
        string? Commits() => cut.Find("[data-part=group-toggle]").GetAttribute("data-commits");

        cut.Find("[data-part=group-toggle]").Click();
        var pending = Commits();
        await cut.InvokeAsync(changed.SetResult);

        Assert.Equal(("0", "1"), (pending, Commits()));
    }

    [Fact]
    public void Group_ShouldOpenByItself_WhenItHoldsTheCurrentPage()
    {
        Navigation.NavigateTo("settings/profile");

        var cut = RenderMenu();

        Assert.Equal("true", cut.Find("[data-part=group-toggle]").GetAttribute("aria-expanded"));
        Assert.Equal("Profile", CurrentLink(cut));
    }

    [Fact]
    public void Group_ShouldNotReportExpanded_WhenTheParentSetsIt()
    {
        var changes = new List<bool>();
        var cut = Render<TbNavMenu>(parameters => parameters.AddChildContent(Group(true)));

        cut.Render(parameters => parameters.AddChildContent(Group(false)));

        Assert.Equal("false", cut.Find("[data-part=group-toggle]").GetAttribute("aria-expanded"));
        Assert.Empty(changes);

        RenderFragment Group(bool expanded) => builder =>
        {
            builder.OpenComponent<TbNavGroup>(0);
            builder.AddAttribute(1, nameof(TbNavGroup.Text), "Settings");
            builder.AddAttribute(2, nameof(TbNavGroup.Expanded), expanded);
            builder.AddAttribute(3, nameof(TbNavGroup.ExpandedChanged),
                EventCallback.Factory.Create<bool>(this, changes.Add));
            builder.CloseComponent();
        };
    }

    [Fact]
    public void Group_ShouldClose_WhenItsButtonIsPressedWhileItHoldsTheCurrentPage()
    {
        Navigation.NavigateTo("settings/profile");
        var changes = new List<bool>();
        var cut = Render<TbNavMenu>(parameters => parameters.AddChildContent<TbNavGroup>(group => group
            .Add(g => g.Text, "Settings").Add(g => g.ExpandedChanged, (bool expanded) => changes.Add(expanded))
            .AddChildContent<TbNavLink>(link => link.Add(l => l.Href, "settings/profile").AddChildContent("Profile"))));
        cut.WaitForAssertion(() => Assert.Equal([true], changes));

        cut.Find("[data-part=group-toggle]").Click();

        Assert.Equal("false", cut.Find("[data-part=group-toggle]").GetAttribute("aria-expanded"));
        Assert.True(cut.Find("[data-part=group-items]").HasAttribute("hidden"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Group_ShouldOpen_WhenItIsEnabledAgainWhileItHoldsTheCurrentPage()
    {
        Navigation.NavigateTo("admin/users");
        var cut = Render<TbNavMenu>(parameters => parameters.AddChildContent(Admin(disabled: true)));

        cut.Render(parameters => parameters.AddChildContent(Admin(disabled: false)));

        Assert.Equal("true", cut.Find("[data-part=group-toggle]").GetAttribute("aria-expanded"));

        static RenderFragment Admin(bool disabled) => builder =>
        {
            builder.OpenComponent<TbNavGroup>(0);
            builder.AddAttribute(1, nameof(TbNavGroup.Text), "Admin");
            builder.AddAttribute(2, nameof(TbNavGroup.Disabled), disabled);
            builder.AddAttribute(3, nameof(TbNavGroup.ChildContent), (RenderFragment)(items =>
            {
                items.OpenComponent<TbNavLink>(0);
                items.AddAttribute(1, nameof(TbNavLink.Href), "admin/users");
                items.AddAttribute(2, nameof(TbNavLink.ChildContent), (RenderFragment)(text => text.AddContent(0, "Users")));
                items.CloseComponent();
            }));
            builder.CloseComponent();
        };
    }

    [Fact]
    public void Group_ShouldPutItsClassStyleAndAttributesOnItsListItem_WhenTheyArePassed()
    {
        var cut = Render<TbNavMenu>(parameters => parameters.AddChildContent<TbNavGroup>(group => group
            .Add(g => g.Text, "Settings").Add(g => g.Class, "settings").Add(g => g.Style, "color: teal")
            .AddUnmatched("data-kind", "account")));

        var item = cut.Find("li[data-part=nav-group]");

        Assert.Contains("settings", item.ClassList);
        Assert.Equal(("color: teal", "account"), (item.GetAttribute("style"), item.GetAttribute("data-kind")));
    }

    [Fact]
    public void Render_ShouldThrow_WhenAGroupIsOutsideAMenu()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => Render<TbNavGroup>(parameters => parameters
            .Add(group => group.Text, "Settings")));

        Assert.Contains(nameof(TbNavMenu), thrown.Message);
    }

    [Fact]
    public void Render_ShouldPutClassAndStyleOnTheItemAndAttributesOnTheLink_WhenTheyArePassed()
    {
        var cut = Render<TbNavMenu>(parameters => parameters.AddChildContent<TbNavLink>(link => link
            .Add(l => l.Href, "trails").Add(l => l.Class, "trails").Add(l => l.Style, "color: teal")
            .AddUnmatched("data-kind", "main").AddUnmatched("target", "trail-window").AddChildContent("Trails")));

        var item = cut.Find("li");
        var anchor = cut.Find("a");

        Assert.Contains("trails", item.ClassList);
        Assert.Equal(("color: teal", null), (item.GetAttribute("style"), item.GetAttribute("data-kind")));
        Assert.Equal(("main", "trail-window"), (anchor.GetAttribute("data-kind"), anchor.GetAttribute("target")));
    }

    [Fact]
    public void NewTab_ShouldOpenANewTabAndSaySo_WhenSet()
    {
        var cut = Render<TbNavMenu>(parameters => parameters.AddChildContent<TbNavLink>(link => link
            .Add(l => l.Href, "https://example.com/help").Add(l => l.NewTab, true).AddUnmatched("rel", "help")
            .AddChildContent("Help")));

        var anchor = cut.Find("a");

        Assert.Equal(("_blank", "help noopener noreferrer"), (anchor.GetAttribute("target"), anchor.GetAttribute("rel")));
        Assert.Equal("Help (opens in a new tab)", anchor.TextContent.Trim());
    }

    [Fact]
    public async Task Disabled_ShouldKeepTheLinkFocusableButNeverFollowedOrCurrent_WhenSet()
    {
        Navigation.NavigateTo("reports");
        var clicks = 0;
        var cut = Render<TbNavMenu>(parameters => parameters.AddChildContent<TbNavLink>(link => link
            .Add(l => l.Href, "reports").Add(l => l.Disabled, true).Add(l => l.OnClick, () => clicks++)
            .AddChildContent("Reports")));

        var anchor = cut.Find("a");
        await anchor.ClickAsync(new());

        Assert.Equal((null, "0", "true", null), (anchor.GetAttribute("href"), anchor.GetAttribute("tabindex"),
            anchor.GetAttribute("aria-disabled"), anchor.GetAttribute("aria-current")));
        Assert.Equal(0, clicks);
        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().NavMenu().FollowAsync("Reports"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DisabledReason_ShouldDescribeALinkAndAGroup_WhenTheyAreDisabled(bool disabled)
    {
        const string reason = "Ask an admin for access.";
        var cut = Render<TbNavMenu>(parameters => parameters
            .AddChildContent<TbNavLink>(link => link.Add(l => l.Href, "reports").Add(l => l.Disabled, disabled)
                .Add(l => l.DisabledReason, reason).AddUnmatched("aria-describedby", "note").AddChildContent("Reports"))
            .AddChildContent<TbNavGroup>(group => group.Add(g => g.Text, "Admin").Add(g => g.Disabled, disabled)
                .Add(g => g.DisabledReason, reason)));

        var link = cut.Find("[data-part=link]");
        var toggle = cut.Find("[data-part=group-toggle]");
        var reasons = cut.FindAll("[data-part=reason]");
        Assert.Equal(disabled ? [reason, reason] : [], reasons.Select(each => each.TextContent));
        Assert.Equal((disabled ? $"note {reasons[0].Id}" : "note", disabled ? reasons[1].Id : null),
            (link.GetAttribute("aria-describedby"), toggle.GetAttribute("aria-describedby")));
        Assert.Equal(disabled ? 2 : 0, cut.FindAll("[role=tooltip]").Count);
        // The reason isn't part of either name.
        Assert.Equal(["Reports", "Admin"], [Choices.NameOf(link), Choices.NameOf(toggle)]);
    }

    [Fact]
    public async Task OnClick_ShouldRun_WhenTheLinkIsFollowed()
    {
        var clicks = 0;
        var cut = Render<TbNavMenu>(parameters => parameters.AddChildContent<TbNavLink>(link => link
            .Add(l => l.Href, "reports").Add(l => l.OnClick, () => clicks++).AddChildContent("Reports")));

        await cut.Tb().NavMenu().FollowAsync("Reports");

        Assert.Equal((1, "http://localhost/reports"), (clicks, Navigation.Uri));
    }

    [Fact]
    public void ForceLoad_ShouldMarkTheLink_WhenSet()
    {
        var cut = Render<TbNavMenu>(parameters => parameters.AddChildContent<TbNavLink>(link => link
            .Add(l => l.Href, "sign-out").Add(l => l.ForceLoad, true).AddChildContent("Sign out")));

        Assert.Equal(("", "false"),
            (cut.Find("a").GetAttribute("data-tb-force-load"), cut.Find("a").GetAttribute("data-enhance-nav")));
    }

    [Fact]
    public async Task Group_ShouldStayClosedAndRefuseToOpen_WhenDisabled()
    {
        Navigation.NavigateTo("admin/users");
        var changes = new List<bool>();
        var cut = Render<TbNavMenu>(parameters => parameters.AddChildContent<TbNavGroup>(group => group
            .Add(g => g.Text, "Admin").Add(g => g.Disabled, true).Add(g => g.ExpandedChanged, (bool e) => changes.Add(e))
            .AddChildContent<TbNavLink>(link => link.Add(l => l.Href, "admin/users").AddChildContent("Users"))));

        var toggle = cut.Find("[data-part=group-toggle]");
        await toggle.ClickAsync(new());

        Assert.Empty(changes);
        Assert.Equal(("true", "false"), (toggle.GetAttribute("aria-disabled"), toggle.GetAttribute("aria-expanded")));
        Assert.True(cut.Find("[data-part=group-items]").HasAttribute("hidden"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().NavMenu().ExpandAsync("Admin"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenALinkIsOutsideAMenu()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => Render<TbNavLink>(parameters => parameters
            .Add(link => link.Href, "trails")));

        Assert.Contains(nameof(TbNavMenu), thrown.Message);
    }

    private IRenderedComponent<TbNavMenu> RenderRow(List<bool>? trailsChanges = null) => Render<TbNavMenu>(parameters =>
        parameters.Add(menu => menu.Row, true)
            .AddChildContent<TbNavLink>(link => link.Add(l => l.Href, "").Add(l => l.Match, NavLinkMatch.All)
                .AddChildContent("Home"))
            .AddChildContent<TbNavGroup>(group => group.Add(g => g.Text, "Trails")
                .Add(g => g.ExpandedChanged, (bool expanded) => trailsChanges?.Add(expanded))
                .AddChildContent<TbNavLink>(link => link.Add(l => l.Href, "trails/ridge").AddChildContent("Ridge loop"))
                .AddChildContent<TbNavGroup>(inner => inner.Add(g => g.Text, "Archive")
                    .AddChildContent<TbNavLink>(link => link.Add(l => l.Href, "trails/archive/old")
                        .AddChildContent("Old trail"))))
            .AddChildContent<TbNavGroup>(group => group.Add(g => g.Text, "Settings")
                .AddChildContent<TbNavLink>(link => link.Add(l => l.Href, "settings/profile")
                    .AddChildContent("Profile"))));

    private static AngleSharp.Dom.IElement Toggle(IRenderedComponent<TbNavMenu> cut, string text) =>
        cut.FindAll("[data-part=group-toggle]").Single(toggle => toggle.TextContent.Trim() == text);

    private PopoverEvents ReportsFor(AngleSharp.Dom.IElement toggle) => JSInterop.Invocations["createPopover"]
        .Select(call => call.Arguments[4]).OfType<DotNetObjectReference<PopoverEvents>>()
        .Single(events => events.Value.PanelId == toggle.GetAttribute("aria-controls")).Value;

    [Fact]
    public void Row_ShouldLayTheMenuInARowAndOpenItsGroupsInPopups_WhenSet()
    {
        var cut = RenderRow();

        var trails = Toggle(cut, "Trails");
        var items = cut.Find($"[id='{trails.GetAttribute("aria-controls")}']");
        var inner = Toggle(cut, "Archive");
        var archive = cut.Find($"[id='{inner.GetAttribute("aria-controls")}']");

        Assert.Contains("tb-nav-menu--row", cut.Find("[data-part=nav-menu]").ClassList);
        Assert.Equal(("auto", items.Id), (items.GetAttribute("popover"), trails.GetAttribute("popovertarget")));
        Assert.Contains("tb-nav-menu__popup", items.ClassList);
        Assert.Equal((null, null), (archive.GetAttribute("popover"), inner.GetAttribute("popovertarget")));
        var call = JSInterop.Invocations["createPopover"].First();
        Assert.Equal((AnchorSide.Bottom, AnchorAlign.Start, false), (((AnchoredPositionOptions)call.Arguments[2]!).Side,
            ((AnchoredPositionOptions)call.Arguments[2]!).Align, call.Arguments[5]));
    }

    [Fact]
    public async Task Row_ShouldMarkTheGroupsButtonRatherThanOpenIt_WhenTheGroupHoldsTheCurrentPage()
    {
        Navigation.NavigateTo("trails/archive/old");

        var cut = RenderRow();

        Assert.Equal(("false", ""), (Toggle(cut, "Trails").GetAttribute("aria-expanded"),
            Toggle(cut, "Trails").GetAttribute("data-current")));
        Assert.Equal("true", Toggle(cut, "Archive").GetAttribute("aria-expanded"));
        Assert.Null(Toggle(cut, "Settings").GetAttribute("data-current"));
        Assert.Equal("Old trail", CurrentLink(cut));
        await cut.Tb().NavMenu().ExpandAsync("Trails");
        Assert.Null(Toggle(cut, "Trails").GetAttribute("data-current"));
    }

    [Fact]
    public void Group_ShouldMarkItsButton_WhenClosedWhileItHoldsTheCurrentPage()
    {
        Navigation.NavigateTo("settings/profile");
        var cut = RenderMenu();
        Assert.Null(cut.Find("[data-part=group-toggle]").GetAttribute("data-current"));

        cut.Find("[data-part=group-toggle]").Click();
        var closed = cut.Find("[data-part=group-toggle]").GetAttribute("data-current");
        Navigation.NavigateTo("trails");

        Assert.Equal("", closed);
        cut.WaitForAssertion(() => Assert.Null(cut.Find("[data-part=group-toggle]").GetAttribute("data-current")));
    }

    [Fact]
    public async Task Row_ShouldCloseTheOpenGroup_WhenAnotherGroupOpens()
    {
        var changes = new List<bool>();
        var cut = RenderRow(changes);

        await cut.Tb().NavMenu().ExpandAsync("Trails");
        await cut.Tb().NavMenu().ExpandAsync("Settings");

        Assert.Equal(("false", "true"), (Toggle(cut, "Trails").GetAttribute("aria-expanded"),
            Toggle(cut, "Settings").GetAttribute("aria-expanded")));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public async Task Row_ShouldCloseTheGroup_WhenOneOfItsLinksIsFollowed()
    {
        var changes = new List<bool>();
        var cut = RenderRow(changes);

        await cut.Tb().NavMenu().FollowAsync("Trails", "Archive", "Old trail");

        Assert.Equal("http://localhost/trails/archive/old", Navigation.Uri);
        Assert.Equal(("false", ""), (Toggle(cut, "Trails").GetAttribute("aria-expanded"),
            Toggle(cut, "Trails").GetAttribute("data-current")));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public async Task Row_ShouldFollowTheBrowser_WhenItReportsThePopupOpeningOrClosing()
    {
        var changes = new List<bool>();
        var cut = RenderRow(changes);
        var trails = Toggle(cut, "Trails");

        await cut.InvokeAsync(() => ReportsFor(trails).OnToggle(true));
        var opened = Toggle(cut, "Trails").GetAttribute("aria-expanded");
        await cut.InvokeAsync(() => ReportsFor(trails).OnToggle(false));

        Assert.Equal(("true", "false"), (opened, Toggle(cut, "Trails").GetAttribute("aria-expanded")));
        Assert.Equal([true, false], changes);
        Assert.Equal("2", Toggle(cut, "Trails").GetAttribute("data-commits"));
    }

    // The button's popovertarget opens the popup in the browser, which reports it.
    [Fact]
    public void Row_ShouldLeaveTheGroupToTheBrowser_WhenItsButtonIsClicked()
    {
        var popups = SetUpPopups();
        var changes = new List<bool>();
        var cut = RenderRow(changes);

        Toggle(cut, "Trails").Click();

        Assert.Empty(changes);
        Assert.Equal(("false", "0"), (Toggle(cut, "Trails").GetAttribute("aria-expanded"),
            Toggle(cut, "Trails").GetAttribute("data-commits")));
        Assert.Empty(popups.Invocations["setOpen"]);
    }

    [Fact]
    public void Row_ShouldOpenAndCloseThePopup_WhenTheAppSetsExpanded()
    {
        var popups = SetUpPopups();
        var cut = Render<TbNavMenu>(parameters => parameters.Add(menu => menu.Row, true).AddChildContent(Trails(true)));

        cut.Render(parameters => parameters.Add(menu => menu.Row, true).AddChildContent(Trails(false)));

        Assert.Equal([true, false], popups.Invocations["setOpen"].Select(call => (bool)call.Arguments[0]!));

        static RenderFragment Trails(bool expanded) => builder =>
        {
            builder.OpenComponent<TbNavGroup>(0);
            builder.AddAttribute(1, nameof(TbNavGroup.Text), "Trails");
            builder.AddAttribute(2, nameof(TbNavGroup.Expanded), expanded);
            builder.CloseComponent();
        };
    }

    [Fact]
    public void Group_ShouldHoldItsEndContentInItsButton_WhenGivenEnd()
    {
        var cut = Render<TbNavMenu>(parameters => parameters.AddChildContent<TbNavGroup>(group => group
            .Add(g => g.Text, "Approvals").Add(g => g.End, "3 waiting")));

        Assert.Equal("Approvals", cut.Find("[data-part=group-toggle] [data-part=label]").TextContent);
        Assert.Equal("3 waiting", cut.Find("[data-part=group-toggle] [data-part=end]").TextContent);
        Assert.False(cut.Tb().NavMenu().IsExpanded("Approvals"));
    }

    private BunitJSModuleInterop SetUpPopups()
    {
        var handle = JSInterop.SetupModule("./_content/Trailblazor/popover.js").SetupModule("createPopover", _ => true);
        handle.SetupVoid("setOpen", _ => true).SetVoidResult();
        return handle;
    }
}
