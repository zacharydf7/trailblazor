using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;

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
}
