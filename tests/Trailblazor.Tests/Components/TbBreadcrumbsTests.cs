using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbBreadcrumbsTests : BunitContext
{
    public TbBreadcrumbsTests()
    {
        this.AddTrailblazor();
    }

    private IRenderedComponent<TbBreadcrumbs> RenderTrail(Action<ComponentParameterCollectionBuilder<TbBreadcrumbs>>?
        configure = null) => Render<TbBreadcrumbs>(parameters =>
    {
        configure?.Invoke(parameters);
        parameters.AddChildContent<TbBreadcrumb>(item => item.Add(crumb => crumb.Href, "/").AddChildContent("Home"))
            .AddChildContent<TbBreadcrumb>(item => item.Add(crumb => crumb.Href, "/trails").AddChildContent("Trails"))
            .AddChildContent<TbBreadcrumb>(item => item.Add(crumb => crumb.Current, true)
                .AddChildContent("Ridge loop"));
    });

    [Fact]
    public void Render_ShouldListTheLinksAndMarkTheCurrentPage_WhenGivenATrail()
    {
        var cut = RenderTrail();

        var nav = cut.Find("nav");
        var items = cut.FindAll("[data-part=breadcrumb]");

        Assert.Equal(("breadcrumbs", "Breadcrumb"), (nav.GetAttribute("data-part"), nav.GetAttribute("aria-label")));
        Assert.Equal(("OL", "list"), (cut.Find("nav > *").TagName, cut.Find("nav > *").GetAttribute("role")));
        Assert.Equal(["LI", "LI", "LI"], items.Select(item => item.TagName));
        Assert.Equal(["/", "/trails"], cut.FindAll("a[data-part=link]").Select(link => link.GetAttribute("href")));
        Assert.Empty(cut.FindAll("a[aria-current]"));
        var current = cut.Find("[aria-current]");
        Assert.Equal(("text", "page", "Ridge loop"),
            (current.GetAttribute("data-part"), current.GetAttribute("aria-current"), current.TextContent));
        Assert.Contains("tb-breadcrumbs__item--current", items[2].ClassList);
    }

    [Fact]
    public void Render_ShouldMarkTheLinkAsTheCurrentPage_WhenTheCurrentItemHasAnAddress()
    {
        var cut = Render<TbBreadcrumbs>(parameters => parameters
            .AddChildContent<TbBreadcrumb>(item => item.Add(crumb => crumb.Href, "/").AddChildContent("Home"))
            .AddChildContent<TbBreadcrumb>(item => item.Add(crumb => crumb.Href, "/trails")
                .Add(crumb => crumb.Current, true).AddChildContent("Trails")));

        var current = cut.Find("[aria-current=page]");

        Assert.Equal(("A", "/trails"), (current.TagName, current.GetAttribute("href")));
    }

    [Fact]
    public void Render_ShouldShowPlainText_WhenAnItemHasNoAddress()
    {
        var cut = Render<TbBreadcrumbs>(parameters => parameters
            .AddChildContent<TbBreadcrumb>(item => item.AddChildContent("Settings")));

        var text = cut.Find("[data-part=text]");

        Assert.Equal(("SPAN", null, "Settings"), (text.TagName, text.GetAttribute("aria-current"), text.TextContent));
        Assert.Empty(cut.FindAll("a"));
    }

    [Fact]
    public void Render_ShouldHideEachSeparatorFromScreenReaders_WhenCalled()
    {
        var cut = RenderTrail();

        var separators = cut.FindAll("[data-part=separator]");

        Assert.NotEmpty(separators);
        Assert.All(separators, separator => Assert.Equal("true", separator.GetAttribute("aria-hidden")));
    }

    [Fact]
    public void Render_ShouldMirrorTheDefaultChevronInRightToLeftText_WhenCalled()
    {
        var chevrons = RenderTrail().FindAll("[data-part=separator] svg");

        Assert.NotEmpty(chevrons);
        Assert.All(chevrons, chevron => Assert.Contains("tb-icon--mirrored", chevron.ClassList));
    }

    [Fact]
    public void Render_ShouldPutAnItemsClassStyleAndAttributesOnItsListItem_WhenTheyArePassed()
    {
        var cut = Render<TbBreadcrumbs>(parameters => parameters.AddChildContent<TbBreadcrumb>(item => item
            .Add(crumb => crumb.Href, "/").Add(crumb => crumb.Class, "home").Add(crumb => crumb.Style, "color: teal")
            .AddUnmatched("data-kind", "root").AddChildContent("Home")));

        var listItem = cut.Find("li");
        Assert.Contains("home", listItem.ClassList);
        Assert.Equal("color: teal", listItem.GetAttribute("style"));
        Assert.Equal("root", listItem.GetAttribute("data-kind"));
    }

    [Fact]
    public void Render_ShouldPutTheGivenSeparatorAndLabelOnTheTrail_WhenTheyAreSet()
    {
        RenderFragment slash = builder => builder.AddContent(0, "/");
        var cut = RenderTrail(parameters => parameters.Add(trail => trail.Separator, slash)
            .Add(trail => trail.AriaLabel, "You are here"));

        Assert.Equal("You are here", cut.Find("nav").GetAttribute("aria-label"));
        Assert.All(cut.FindAll("[data-part=separator]"), separator => Assert.Equal("/", separator.TextContent.Trim()));
    }

    [Fact]
    public void Render_ShouldThrow_WhenABreadcrumbIsOutsideATrail()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => Render<TbBreadcrumb>());

        Assert.Contains(nameof(TbBreadcrumbs), thrown.Message);
    }

    private IRenderedComponent<TbBreadcrumbs> RenderDeepTrail(int? maxItems) => Render<TbBreadcrumbs>(parameters =>
    {
        parameters.Add(trail => trail.MaxItems, maxItems);
        foreach (var (step, href) in new[] { ("Home", "/"), ("Parks", "/parks"), ("North", "/parks/north"),
            ("Pine Hollow", "/parks/north/pine-hollow"), ("Trails", "/parks/north/pine-hollow/trails") })
        {
            parameters.AddChildContent<TbBreadcrumb>(item => item.Add(crumb => crumb.Href, href).AddChildContent(step));
        }

        parameters.AddChildContent<TbBreadcrumb>(item => item.Add(crumb => crumb.Current, true)
            .AddChildContent("Ridge loop"));
    });

    [Fact]
    public async Task MaxItems_ShouldFoldTheMiddleStepsIntoAMenu_WhenTheTrailIsLonger()
    {
        var cut = RenderDeepTrail(4);

        Assert.Equal(["Home", "Trails", "Ridge loop"], cut.Tb().Breadcrumbs().Items);
        var fold = cut.Find("[data-part=breadcrumb-fold] button");
        Assert.Equal("More steps", fold.GetAttribute("aria-label"));
        Assert.Equal(["Parks", "North", "Pine Hollow"],
            cut.FindAll("[data-part=breadcrumb-fold] [role=menuitem]").Select(item => item.TextContent.Trim()));

        await cut.Tb().Breadcrumbs().FollowAsync("North");

        Assert.Equal("http://localhost/parks/north", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public void MaxItems_ShouldShowEveryStep_WhenTheTrailFitsOrHasNoLimit()
    {
        Assert.Empty(RenderDeepTrail(6).FindAll("[data-part=breadcrumb-fold]"));
        Assert.Equal(6, RenderDeepTrail(null).FindAll("[data-part=breadcrumb]").Count);
    }

    [Fact]
    public async Task MaxItems_ShouldFoldByMarkupOrder_WhenStepsAreAddedLater()
    {
        var cut = Render<TbBreadcrumbs>(parameters => parameters.Add(trail => trail.MaxItems, 4)
            .Add(trail => trail.ChildContent, Trail([])));

        cut.Render(parameters => parameters.Add(trail => trail.ChildContent, Trail(["Parks", "North", "Pine Hollow"])));

        Assert.Equal(["Home", "Pine Hollow", "Ridge loop"], cut.Tb().Breadcrumbs().Items);
        var folded = cut.FindAll("[data-part=breadcrumb-fold] [role=menuitem]");
        Assert.Equal(["Parks", "North"], folded.Select(item => item.TextContent.Trim()));
        Assert.Equal("true", folded[0].GetAttribute("aria-disabled"));
        await cut.Tb().Breadcrumbs().FollowAsync("North");
        Assert.Equal("http://localhost/north", Services.GetRequiredService<NavigationManager>().Uri);

        // Parks has no page of its own, so it is listed but disabled.
        static RenderFragment Trail(string[] middle) => builder =>
        {
            builder.OpenComponent<TbBreadcrumb>(0);
            builder.AddAttribute(1, nameof(TbBreadcrumb.Href), "/");
            builder.AddAttribute(2, nameof(TbBreadcrumb.ChildContent), Text("Home"));
            builder.CloseComponent();
            foreach (var step in middle)
            {
                builder.OpenComponent<TbBreadcrumb>(10);
                builder.SetKey(step);
                builder.AddAttribute(11, nameof(TbBreadcrumb.Href), step == "Parks" ? null : "/" + step.ToLowerInvariant());
                builder.AddAttribute(12, nameof(TbBreadcrumb.ChildContent), Text(step));
                builder.CloseComponent();
            }

            builder.OpenComponent<TbBreadcrumb>(20);
            builder.AddAttribute(21, nameof(TbBreadcrumb.Current), true);
            builder.AddAttribute(22, nameof(TbBreadcrumb.ChildContent), Text("Ridge loop"));
            builder.CloseComponent();
        };

        static RenderFragment Text(string text) => builder => builder.AddContent(0, text);
    }

    [Fact]
    public void MaxItems_ShouldKeepTheFirstStep_WhenStepsAreAddedBeforeTheCurrentPage()
    {
        var cut = Render<TbBreadcrumbs>(parameters => parameters.Add(trail => trail.MaxItems, 4)
            .Add(trail => trail.ChildContent, Trail([])));

        cut.Render(parameters => parameters.Add(trail => trail.ChildContent,
            Trail(["Home", "Parks", "North", "Pine Hollow", "Trails"])));

        Assert.Equal(["Home", "Trails", "Ridge loop"], cut.Tb().Breadcrumbs().Items);

        static RenderFragment Trail(string[] before) => builder =>
        {
            foreach (var step in before)
            {
                builder.OpenComponent<TbBreadcrumb>(0);
                builder.SetKey(step);
                builder.AddAttribute(1, nameof(TbBreadcrumb.Href), "/" + step.ToLowerInvariant());
                builder.AddAttribute(2, nameof(TbBreadcrumb.ChildContent), (RenderFragment)(text => text.AddContent(0, step)));
                builder.CloseComponent();
            }

            builder.OpenComponent<TbBreadcrumb>(10);
            builder.SetKey("Ridge loop");
            builder.AddAttribute(11, nameof(TbBreadcrumb.Current), true);
            builder.AddAttribute(12, nameof(TbBreadcrumb.ChildContent), (RenderFragment)(text => text.AddContent(0, "Ridge loop")));
            builder.CloseComponent();
        };
    }

    [Fact]
    public void MaxItems_ShouldUnfold_WhenStepsAnotherComponentRendersAreRemoved()
    {
        var cut = Render<TbBreadcrumbs>(parameters => parameters.Add(trail => trail.MaxItems, 4)
            .Add(trail => trail.ChildContent, Trail(["Home", "Parks", "North", "Pine Hollow", "Trails", "Ridge loop"])));

        cut.Render(parameters => parameters.Add(trail => trail.ChildContent, Trail(["Home", "Parks", "North"])));

        Assert.Equal(["Home", "Parks", "North"], cut.Tb().Breadcrumbs().Items);
        Assert.Empty(cut.FindAll("[data-part=breadcrumb-fold]"));

        static RenderFragment Trail(string[] steps) => builder =>
        {
            foreach (var step in steps)
            {
                builder.OpenComponent<AppCrumb>(0);
                builder.SetKey(step);
                builder.AddAttribute(1, nameof(AppCrumb.Text), step);
                builder.AddAttribute(2, nameof(AppCrumb.Current), step == steps[^1]);
                builder.CloseComponent();
            }
        };
    }

    // An app's own step, whose parameters are all plain values, so the trail rendering again doesn't render it again.
    private sealed class AppCrumb : ComponentBase
    {
        [Parameter]
        public string Text { get; set; } = "";

        [Parameter]
        public bool Current { get; set; }

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbBreadcrumb>(0);
            builder.AddAttribute(1, nameof(TbBreadcrumb.Href), Current ? null : "/" + Text.ToLowerInvariant());
            builder.AddAttribute(2, nameof(TbBreadcrumb.Current), Current);
            builder.AddAttribute(3, nameof(TbBreadcrumb.ChildContent), (RenderFragment)(text => text.AddContent(0, Text)));
            builder.CloseComponent();
        }
    }

    private IRenderedComponent<TbBreadcrumbs> RenderFolderTrail(List<string> opened, int? maxItems = null) =>
        Render<TbBreadcrumbs>(parameters =>
        {
            parameters.Add(trail => trail.MaxItems, maxItems);
            foreach (var folder in new[] { "Files", "Parks", "North" })
            {
                parameters.AddChildContent<TbBreadcrumb>(item => item
                    .Add(crumb => crumb.OnClick, () => opened.Add(folder)).AddChildContent(folder));
            }

            parameters.AddChildContent<TbBreadcrumb>(item => item.Add(crumb => crumb.Current, true)
                .Add(crumb => crumb.OnClick, () => opened.Add("Pine Hollow")).AddChildContent("Pine Hollow"));
        });

    [Fact]
    public async Task OnClick_ShouldRenderAButtonThatRunsTheClick_WhenTheItemHasNoAddress()
    {
        var opened = new List<string>();
        var cut = RenderFolderTrail(opened);
        var trail = cut.Tb().Breadcrumbs();

        await trail.FollowAsync("Parks");
        await trail.FollowAsync("Pine Hollow");

        var buttons = cut.FindAll("[data-part=breadcrumb] > button");
        Assert.Equal(["Files", "Parks", "North", "Pine Hollow"], trail.Items);
        Assert.All(buttons, button => Assert.Equal(("button", "button"),
            (button.GetAttribute("type"), button.GetAttribute("data-part"))));
        Assert.All(buttons, button => Assert.Contains("tb-breadcrumbs__link", button.ClassList));
        Assert.Equal([null, null, null, "page"], buttons.Select(button => button.GetAttribute("aria-current")));
        Assert.Equal("Pine Hollow", trail.Current);
        Assert.Equal(["Parks", "Pine Hollow"], opened);
        Assert.Empty(cut.FindAll("a"));
    }

    [Fact]
    public async Task OnClick_ShouldRunFromTheFoldedMenu_WhenTheItemIsFolded()
    {
        var opened = new List<string>();
        var cut = RenderFolderTrail(opened, maxItems: 3);

        var folded = cut.FindAll("[data-part=breadcrumb-fold] [role=menuitem]");
        await cut.Tb().Breadcrumbs().FollowAsync("Parks");

        Assert.Equal(["Parks", "North"], folded.Select(item => item.TextContent.Trim()));
        Assert.All(folded, item => Assert.Null(item.GetAttribute("aria-disabled")));
        Assert.Equal(["Parks"], opened);
    }

    [Fact]
    public async Task OnClick_ShouldRunAndFollowTheLink_WhenTheItemAlsoHasAnAddress()
    {
        var clicks = 0;
        var cut = Render<TbBreadcrumbs>(parameters => parameters.AddChildContent<TbBreadcrumb>(item => item
            .Add(crumb => crumb.Href, "/trails").Add(crumb => crumb.OnClick, () => clicks++).AddChildContent("Trails")));

        await cut.Tb().Breadcrumbs().FollowAsync("Trails");

        Assert.Equal("link", cut.Find("a").GetAttribute("data-part"));
        Assert.Equal(1, clicks);
        Assert.Equal("http://localhost/trails", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public void MaxItems_ShouldThrow_WhenBelowThree()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => RenderDeepTrail(2));

        Assert.Contains("at least 3", thrown.Message);
    }

}
