using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbEmptyStateTests : BunitContext
{
    private static readonly Icon Folder = new("<path d=\"M3 5h7l2 2h9v12H3z\" />");

    public TbEmptyStateTests()
    {
        this.AddTrailblazor();
    }

    [Fact]
    public void Driver_ShouldReadTheTitleAndDescription_WhenFoundByTitleOrAsTheOnlyOne()
    {
        var cut = Render<TbStack>(parameters => parameters
            .AddChildContent<TbEmptyState>(state => state.Add(s => s.Title, "No trails saved yet")
                .Add(s => s.Description, "Trails you save show here."))
            .AddChildContent<TbEmptyState>(state => state.Add(s => s.Status, EmptyStateStatus.NotFound)));

        var saved = cut.Tb().EmptyState("No trails saved yet");
        var missing = cut.Tb().EmptyState("Page not found");

        Assert.Equal(("No trails saved yet", "Trails you save show here."), (saved.Title, saved.Description));
        Assert.Equal(("Page not found", ""), (missing.Title, missing.Description));
        Assert.Throws<InvalidOperationException>(() => cut.Tb().EmptyState().Title);
    }

    [Fact]
    public void Render_ShouldShowTheTitleAsAHeadingWithItsDescriptionAndActions_WhenGivenThem()
    {
        var cut = Render<TbEmptyState>(parameters => parameters.Add(empty => empty.Title, "No trails saved yet")
            .Add(empty => empty.Description, "Trails you save show here.").Add(empty => empty.Icon, Folder)
            .Add(empty => empty.Actions, (RenderFragment)(builder => builder.AddMarkupContent(0,
                "<button type=\"button\">Find a trail</button>"))));

        Assert.Equal("No trails saved yet", cut.Find("h3[data-part=title]").TextContent);
        Assert.Equal("Trails you save show here.", cut.Find("[data-part=description]").TextContent.Trim());
        Assert.Equal("true", cut.Find("[data-part=icon] svg").GetAttribute("aria-hidden"));
        Assert.Equal("Find a trail", cut.Find("[data-part=actions] button").TextContent);
        Assert.DoesNotContain("tb-empty-state--compact", cut.Find(".tb-empty-state").ClassList);
    }

    [Fact]
    public void Render_ShouldLeaveOutTheParts_WhenOnlyATitleIsGiven()
    {
        var cut = Render<TbEmptyState>(parameters => parameters.Add(empty => empty.Title, "No trails saved yet"));

        Assert.Empty(cut.FindAll("[data-part=icon], [data-part=description], [data-part=actions]"));
    }

    [Fact]
    public void Render_ShouldShowItsOwnContentAndBeCompact_WhenGivenChildContentAndCompact()
    {
        var cut = Render<TbEmptyState>(parameters => parameters.Add(empty => empty.Title, "No trails match")
            .Add(empty => empty.Description, "Unused").Add(empty => empty.Compact, true)
            .AddChildContent("Try <strong>another name</strong>."));

        Assert.Equal("Try <strong>another name</strong>.", cut.Find("[data-part=description]").InnerHtml.Trim());
        Assert.Contains("tb-empty-state--compact", cut.Find(".tb-empty-state").ClassList);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void Render_ShouldUseTheGivenHeadingLevel_WhenHeadingLevelIsSet(int level)
    {
        var cut = Render<TbEmptyState>(parameters => parameters.Add(empty => empty.Title, "No trails saved yet")
            .Add(empty => empty.HeadingLevel, level));

        Assert.Equal($"H{level}", cut.Find("[data-part=title]").TagName);
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheTitleIsBlankAndThereIsNoStatus()
    {
        Assert.Contains(nameof(TbEmptyState.Status), Assert.Throws<InvalidOperationException>(() =>
            Render<TbEmptyState>(parameters => parameters.Add(empty => empty.Title, " "))).Message);
    }

    [Theory]
    [InlineData(EmptyStateStatus.Success, "Done", "m-1.5-6.4-2.4-2.4", "tb-icon--success")]
    [InlineData(EmptyStateStatus.Forbidden, "You don't have access to this page", "M7 10V7", "tb-icon--warning")]
    [InlineData(EmptyStateStatus.NotFound, "Page not found", "M10 3a7 7", null)]
    [InlineData(EmptyStateStatus.Error, "Something went wrong", "M11 7h2v6", "tb-icon--danger")]
    public void Status_ShouldGiveATitleAnIconAndATone_WhenSet(EmptyStateStatus status, string title, string path,
        string? tone)
    {
        var cut = Render<TbEmptyState>(parameters => parameters.Add(empty => empty.Status, status));

        var icon = cut.Find("[data-part=icon] svg");
        Assert.Equal(title, cut.Find("h3[data-part=title]").TextContent);
        Assert.Contains(path, icon.InnerHtml);
        Assert.Equal("true", icon.GetAttribute("aria-hidden"));
        Assert.Equal(tone, icon.ClassList.SingleOrDefault(name => Enum.GetNames<Tone>()
            .Any(each => name == $"tb-icon--{each.ToLowerInvariant()}")));
    }

    [Fact]
    public void Status_ShouldGiveWayToTheTitleIconAndTone_WhenTheyAreGiven()
    {
        var cut = Render<TbEmptyState>(parameters => parameters.Add(empty => empty.Status, EmptyStateStatus.Success)
            .Add(empty => empty.Title, "Report sent").Add(empty => empty.Icon, Folder)
            .Add(empty => empty.Tone, Tone.Info));

        Assert.Equal("Report sent", cut.Find("[data-part=title]").TextContent);
        Assert.Contains("M3 5h7l2 2h9v12H3z", cut.Find("[data-part=icon]").InnerHtml);
        Assert.Contains("tb-icon--info", cut.Find("[data-part=icon] svg").ClassList);
        Assert.DoesNotContain("tb-icon--success", cut.Find("[data-part=icon] svg").ClassList);
    }

    [Fact]
    public void Status_ShouldUseTheAppsText_WhenTheTitleIsLocalized()
    {
        Services.AddSingleton<ITbLocalizer, GermanNotFound>();

        var cut = Render<TbEmptyState>(parameters => parameters.Add(empty => empty.Status, EmptyStateStatus.NotFound));

        Assert.Equal("Seite nicht gefunden", cut.Find("[data-part=title]").TextContent);
    }

    private sealed class GermanNotFound : ITbLocalizer
    {
        public string this[string key] => key == TbStrings.EmptyStateNotFound ? "Seite nicht gefunden" : key;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void Render_ShouldThrow_WhenTheHeadingLevelIsOutOfRange(int level)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Render<TbEmptyState>(parameters => parameters
            .Add(empty => empty.Title, "No trails saved yet").Add(empty => empty.HeadingLevel, level)));
    }
}
