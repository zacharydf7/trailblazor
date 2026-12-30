using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// NewTab and ForceLoad on every component that draws a link; the link, nav link and menu item have tests of their own.
public class NewTabLinkTests : BunitContext
{
    private const string Address = "guide";

    public NewTabLinkTests()
    {
        this.AddTrailblazor();
    }

    public static TheoryData<Type> Links => new(typeof(TbCard), typeof(TbChip), typeof(TbListItem), typeof(TbButton),
        typeof(TbIconButton), typeof(TbFab));

    [Theory, MemberData(nameof(Links))]
    public void NewTab_ShouldOpenANewTabAndSaySo_WhenSet(Type component)
    {
        var link = RenderLink(component, new() { [nameof(TbLink.NewTab)] = true });
        var worded = RenderLink(component, new() { [nameof(TbLink.NewTab)] = true, [nameof(TbLink.NewTabHint)] = "new tab" });

        Assert.Equal(("_blank", "noopener noreferrer", "Trail guide (opens in a new tab)"),
            (link.GetAttribute("target"), link.GetAttribute("rel"), NameOf(link)));
        Assert.Equal("Trail guide (new tab)", NameOf(worded));
    }

    [Theory, MemberData(nameof(Links))]
    public void NewTab_ShouldLeaveTheLinkAsItWas_WhenNotSet(Type component)
    {
        var link = RenderLink(component, []);

        Assert.Equal((null, null, "Trail guide"),
            (link.GetAttribute("target"), link.GetAttribute("rel"), NameOf(link)));
    }

    [Theory, MemberData(nameof(Links))]
    public void ForceLoad_ShouldMarkTheLink_WhenSet(Type component)
    {
        var link = RenderLink(component, new() { [nameof(TbLink.ForceLoad)] = true });
        var plain = RenderLink(component, []);

        Assert.Equal(("", "false"), (link.GetAttribute("data-tb-force-load"), link.GetAttribute("data-enhance-nav")));
        Assert.Equal((null, null), (plain.GetAttribute("data-tb-force-load"), plain.GetAttribute("data-enhance-nav")));
    }

    [Fact]
    public void NewTab_ShouldAddTheHintToTheAppsAriaLabel_WhenAButtonHasOne()
    {
        var cut = Render<TbButton>(parameters => parameters.Add(button => button.Href, Address)
            .Add(button => button.NewTab, true).AddUnmatched("aria-label", "Read the guide").AddChildContent("Read"));

        Assert.Equal("Read the guide (opens in a new tab)", cut.Find("a").GetAttribute("aria-label"));
    }

    [Fact]
    public void NewTab_ShouldKeepTheAppsRel_WhenAButtonHasOne()
    {
        var cut = Render<TbButton>(parameters => parameters.Add(button => button.Href, Address)
            .Add(button => button.NewTab, true).AddUnmatched("rel", "nofollow").AddChildContent("Read"));

        Assert.Equal("nofollow noopener noreferrer", cut.Find("a").GetAttribute("rel"));
    }

    [Fact]
    public void NewTab_ShouldShowTheHintInTheTooltip_WhenAnIconButtonShowsItsName()
    {
        var cut = Render<TbIconButton>(parameters => parameters.Add(button => button.Href, Address)
            .Add(button => button.AriaLabel, "Trail guide").Add(button => button.NewTab, true)
            .Add(button => button.ShowTooltip, true));

        // The same words as the name, so the tooltip isn't read as a description too.
        Assert.Equal(cut.Find("a").GetAttribute("aria-label"), cut.Find("[role=tooltip]").TextContent.Trim());
    }

    [Fact]
    public void NewTab_ShouldLeaveTheNameAlone_WhenAButtonHasNoAddress()
    {
        var cut = Render<TbIconButton>(parameters => parameters.Add(button => button.AriaLabel, "Trail guide")
            .Add(button => button.NewTab, true));

        Assert.Equal("Trail guide", cut.Find("button").GetAttribute("aria-label"));
    }

    private IElement RenderLink(Type component, Dictionary<string, object> settings)
    {
        settings[nameof(TbLink.Href)] = Address;
        var name = component == typeof(TbCard) ? nameof(TbCard.Title) : component == typeof(TbChip) ? nameof(TbChip.Text)
            : component == typeof(TbIconButton) ? nameof(TbIconButton.AriaLabel)
            : component == typeof(TbFab) ? nameof(TbFab.Label) : null;
        if (name is null)
        {
            settings[nameof(TbButton.ChildContent)] = (RenderFragment)(builder => builder.AddContent(0, "Trail guide"));
        }
        else
        {
            settings[name] = "Trail guide";
        }

        return Render<DynamicComponent>(parameters => parameters.Add(dynamic => dynamic.Type, component)
            .Add(dynamic => dynamic.Parameters, settings)).Find("a");
    }

    private static string NameOf(IElement link) => link.GetAttribute("aria-label")
        ?? string.Join(' ', link.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
