using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Tests.Components;

public class TbCardTests : BunitContext
{
    public TbCardTests()
    {
        this.AddTrailblazor();
    }

    [Fact]
    public void Render_ShouldNameTheArticleByItsHeading_WhenGivenATitle()
    {
        var cut = Render<TbCard>(parameters => parameters.Add(card => card.Title, "Ridge loop")
            .Add(card => card.Subtitle, "12 km").Add(card => card.Outlined, true).AddChildContent("A steady climb."));

        var card = cut.Find("[data-part=card]");
        var title = cut.Find("[data-part=title]");

        Assert.Equal("ARTICLE", card.TagName);
        Assert.Equal(["tb-surface", "tb-surface--low", "tb-surface--outlined", "tb-card"], card.ClassList);
        Assert.Equal(("H3", "Ridge loop"), (title.TagName, title.TextContent));
        Assert.Equal(title.Id, card.GetAttribute("aria-labelledby"));
        Assert.Equal("12 km", cut.Find("[data-part=subtitle]").TextContent);
        Assert.Equal("A steady climb.", cut.Find("[data-part=content]").TextContent);
    }

    [Fact]
    public void Render_ShouldGiveTheHeadingTheTitleId_WhenOneIsSet()
    {
        var cut = Render<TbCard>(parameters => parameters.Add(card => card.Title, "Alerts")
            .Add(card => card.TitleId, "alerts"));

        Assert.Equal(("alerts", "alerts"),
            (cut.Find("[data-part=title]").Id, cut.Find("[data-part=card]").GetAttribute("aria-labelledby")));
    }

    [Fact]
    public void Render_ShouldUseTheGivenHeadingLevel_WhenOneIsSet()
    {
        var cut = Render<TbCard>(parameters => parameters.Add(card => card.Title, "Ridge loop")
            .Add(card => card.HeadingLevel, 2));

        Assert.Equal("H2", cut.Find("[data-part=title]").TagName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void Render_ShouldThrow_WhenTheHeadingLevelIsOutOfRange(int level)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Render<TbCard>(parameters => parameters
            .Add(card => card.Title, "Ridge loop").Add(card => card.HeadingLevel, level)));
    }

    [Fact]
    public void Render_ShouldLeaveTheCardUnnamed_WhenItIsAListItem()
    {
        var cut = Render<TbCard>(parameters => parameters.Add(card => card.Title, "Ridge loop")
            .Add(card => card.As, LayoutElement.Li));

        var card = cut.Find("[data-part=card]");

        Assert.Equal(("LI", null), (card.TagName, card.GetAttribute("aria-labelledby")));
    }

    [Fact]
    public void Render_ShouldPutEachSlotInItsPart_WhenTheyAreGiven()
    {
        var cut = Render<TbCard>(parameters => parameters.Add(card => card.Title, "Ridge loop")
            .Add(card => card.Start, "avatar").Add(card => card.End, "menu").Add(card => card.Media, "photo")
            .Add(card => card.Actions, "buttons"));

        Assert.Equal(["avatar", "menu", "photo", "buttons"],
            new[] { "start", "end", "media", "actions" }.Select(part => cut.Find($"[data-part={part}]").TextContent));
    }

    [Fact]
    public void Render_ShouldLeaveOutTheHeaderAndOtherParts_WhenOnlyContentIsGiven()
    {
        var cut = Render<TbCard>(parameters => parameters.AddChildContent("A steady climb."));

        Assert.Equal(["content"], cut.FindAll("[data-part]").Skip(1).Select(part => part.GetAttribute("data-part")));
        Assert.Null(cut.Find("[data-part=card]").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Render_ShouldShowTheSubtitle_WhenThereIsNoTitle()
    {
        var cut = Render<TbCard>(parameters => parameters.Add(card => card.Subtitle, "12 km"));

        Assert.Equal("12 km", cut.Find("[data-part=header] [data-part=subtitle]").TextContent);
    }

    [Fact]
    public void Render_ShouldKeepTheAppsName_WhenTheCardHasNoTitle()
    {
        var cut = Render<TbCard>(parameters => parameters.AddUnmatched("aria-labelledby", "my-heading"));

        Assert.Equal("my-heading", cut.Find("[data-part=card]").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Render_ShouldMakeTheTitleTheCardsLink_WhenGivenAnAddress()
    {
        var cut = Render<TbCard>(parameters => parameters.Add(card => card.Title, "Ridge loop")
            .Add(card => card.Href, "trails/ridge-loop"));

        var link = cut.Find("[data-part=title] > a");

        Assert.Equal(("link", "trails/ridge-loop", "Ridge loop"),
            (link.GetAttribute("data-part"), link.GetAttribute("href"), link.TextContent));
        Assert.Contains("tb-card--link", cut.Find("[data-part=card]").ClassList);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("trails/messages")]
    public void Render_ShouldShowTitleContentInTheHeadingAndNameTheCard_WhenGivenTitleContent(string? href)
    {
        var cut = Render<TbCard>(parameters => parameters
            .Add(card => card.TitleContent, "Messages <span id=\"count\">3 new</span>").Add(card => card.Href, href));

        var title = cut.Find("[data-part=title]");
        var shown = href is null ? title : cut.Find("[data-part=title] > [data-part=link]");

        Assert.Equal("Messages 3 new", shown.TextContent);
        Assert.NotNull(shown.QuerySelector(":scope > #count"));
        Assert.Equal(title.Id, cut.Find("[data-part=card]").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Render_ShouldShowTitleContentInPlaceOfTheTitle_WhenGivenBoth()
    {
        var cut = Render<TbCard>(parameters => parameters.Add(card => card.Title, "Inbox")
            .Add(card => card.TitleContent, "Messages"));

        Assert.Equal("Messages", cut.Find("[data-part=title]").TextContent);
    }

    [Theory]
    [InlineData("trails/ridge-loop", "link")]
    [InlineData(null, "button")]
    public void Render_ShouldThrow_WhenItActsButHasNoTitle(string? href, string kind)
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => Render<TbCard>(parameters => parameters
            .Add(card => card.Href, href).Add(card => card.OnClick, () => { })));

        Assert.Equal($"TbCard needs a Title or TitleContent to be a {kind}.", thrown.Message);
    }

    [Fact]
    public void Click_ShouldRunOnClickFromAButtonNamedByTheTitle_WhenItHasNoAddress()
    {
        var opened = 0;
        var cut = Render<TbCard>(parameters => parameters.Add(card => card.Title, "Ridge loop")
            .Add(card => card.OnClick, () => opened++));

        var button = cut.Find("[data-part=title] > button");
        button.Click();

        Assert.Equal((1, "button", "button", "Ridge loop"),
            (opened, button.GetAttribute("type"), button.GetAttribute("data-part"), button.TextContent));
        Assert.Contains("tb-card--link", cut.Find("[data-part=card]").ClassList);
    }

    [Fact]
    public void Click_ShouldRunOnClickFromTheLink_WhenItHasAnAddressToo()
    {
        var opened = 0;
        var cut = Render<TbCard>(parameters => parameters.Add(card => card.Title, "Ridge loop")
            .Add(card => card.Href, "trails/ridge-loop").Add(card => card.OnClick, () => opened++));

        cut.Find("[data-part=title] > a").Click();

        Assert.Equal(1, opened);
    }

    [Fact]
    public void Render_ShouldShapeTheMediaArea_WhenGivenAMediaAspectRatio()
    {
        var cut = Render<TbCard>(parameters => parameters.Add(card => card.Title, "Creek path")
            .Add(card => card.Media, "photo").Add(card => card.MediaAspectRatio, "4 / 3"));
        var plain = Render<TbCard>(parameters => parameters.Add(card => card.Title, "Creek path")
            .Add(card => card.Media, "photo"));

        var media = cut.Find("[data-part=media]");
        Assert.Equal("aspect-ratio: 4 / 3", media.GetAttribute("style"));
        Assert.Contains("tb-card__media--ratio", media.ClassList);
        Assert.Null(plain.Find("[data-part=media]").GetAttribute("style"));
        Assert.DoesNotContain("tb-card__media--ratio", plain.Find("[data-part=media]").ClassList);
    }

    [Fact]
    public void Render_ShouldPutTheFooterLast_WhenItHasActionsAndAFooter()
    {
        var cut = Render<TbCard>(parameters => parameters.Add(card => card.Title, "Ridge loop")
            .Add(card => card.Actions, "Directions").Add(card => card.Footer, "Closes at dusk"));

        var footer = cut.Find("[data-part=card] > [data-part=actions] + [data-part=footer]:last-child");
        Assert.Equal("Closes at dusk", footer.TextContent);
        Assert.Contains("tb-card__footer", footer.ClassList);
    }
}
