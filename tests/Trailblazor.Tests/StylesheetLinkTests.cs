using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Docs.Examples;
using Trailblazor.Tests.Docs;

namespace Trailblazor.Tests;

public class StylesheetLinkTests : DocsTest
{
    [Theory]
    [InlineData("data-grid", ".tb-data-grid", "data-grid")]
    [InlineData("chart", ".tb-chart", "chart")]
    [InlineData("pie-chart", ".tb-pie", "chart")]
    [InlineData("dock-manager", ".tb-dock-frame", "dock-manager")]
    [InlineData("rich-text-editor", ".tb-rich-text-editor", "rich-text-editor")]
    [InlineData("scheduler", ".tb-scheduler", "scheduler")]
    [InlineData("tabs", ".tb-tabs", "tabs")]
    public void Component_ShouldLinkItsOwnStylesheetBeforeItsContent_WhenRendered(string page, string root,
        string file)
    {
        var cut = Render(builder =>
        {
            builder.OpenComponent(0, ExampleCatalog.Find(page)!.Sections[0].Component);
            builder.CloseComponent();
        });

        // Only a figure's caption, which must be its first child, comes before the link.
        var link = cut.Find($"{root} > link");
        Assert.Equal(("stylesheet", $"_content/Trailblazor/{file}.css"),
            (link.GetAttribute("rel"), link.GetAttribute("href")));
        Assert.True(link.PreviousElementSibling is null or { LocalName: "figcaption" });
    }

    [Fact]
    public void StylesheetLink_ShouldLinkEachStylesheetOnce_WhenSeveralComponentsShareIt()
    {
        var cut = Render(builder =>
        {
            AddTabs(builder, 0, "Trips");
            AddTabs(builder, 10, "Gear");
        });

        var links = cut.FindAll("link");
        Assert.Equal(["_content/Trailblazor/tabs.css"], links.Select(link => link.GetAttribute("href")));
        Assert.Equal("Trips", links[0].ParentElement!.QuerySelector("[role=tablist]")!.GetAttribute("aria-label"));
    }

    // A static component can't take a link over later, so each links its own, and the browser fetches the file once.
    [Fact]
    public void StylesheetLink_ShouldLinkFromEachComponent_WhenRenderedStatically()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render(builder =>
        {
            AddTabs(builder, 0, "Trips");
            AddTabs(builder, 10, "Gear");
        });

        Assert.Equal(["_content/Trailblazor/tabs.css", "_content/Trailblazor/tabs.css"],
            cut.FindAll("link").Select(link => link.GetAttribute("href")));
    }

    [Fact]
    public void StylesheetLink_ShouldMoveToTheNextComponent_WhenTheOneThatLinkedItGoes()
    {
        var cut = Render<TwoTabs>();

        cut.Render(parameters => parameters.Add(tabs => tabs.ShowFirst, false));

        var link = cut.Find("link");
        Assert.Equal("_content/Trailblazor/tabs.css", link.GetAttribute("href"));
        Assert.Equal("Gear", link.ParentElement!.QuerySelector("[role=tablist]")!.GetAttribute("aria-label"));
    }

    [Fact]
    public void StylesheetLink_ShouldLinkNothing_WhenTheAppLinksTheBundle()
    {
        Services.Configure<TrailblazorOptions>(options => options.BundleStyles = true);

        var cut = Render(builder => AddTabs(builder, 0, "Trips"));

        Assert.Empty(cut.FindAll("link"));
    }

    private static void AddTabs(RenderTreeBuilder builder, int sequence, string label)
    {
        builder.OpenComponent<TbTabs>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbTabs.AriaLabel), label);
        builder.AddComponentParameter(sequence + 2, nameof(TbTabs.ChildContent), (RenderFragment)(tabs =>
        {
            tabs.OpenComponent<TbTab>(0);
            tabs.AddComponentParameter(1, nameof(TbTab.Text), "Overview");
            tabs.CloseComponent();
        }));
        builder.CloseComponent();
    }

    private sealed class TwoTabs : ComponentBase
    {
        [Parameter]
        public bool ShowFirst { get; set; } = true;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (ShowFirst)
            {
                AddTabs(builder, 0, "Trips");
            }

            AddTabs(builder, 10, "Gear");
        }
    }
}
