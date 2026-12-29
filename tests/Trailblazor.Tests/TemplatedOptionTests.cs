using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests;

public class TemplatedOptionTests : BunitContext
{
    private static readonly MentionItem[] People =
        [new("Ana Lopez") { Description = "Ranger" }, new("Andy Moss") { Description = "Guide" }];

    private static readonly RenderFragment<MentionItem> Person = person => builder =>
        builder.AddContent(0, $"{person.Text}, {person.Description}");

    public TemplatedOptionTests() => this.AddTrailblazor();

    private IRenderedComponent<TbAutocomplete<string?>> RenderTrails(Func<string?, string>? text = null,
        bool freeText = false) => Render<TbAutocomplete<string?>>(parameters => parameters
            .Add(field => field.Label, "Trail").Add(field => field.Items, ["Ridge", "Ridge Loop", "Mill Creek"])
            .Add(field => field.ItemText, text).Add(field => field.FreeText, freeText)
            .Add(field => field.ItemTemplate, trail => builder => builder.AddContent(0, $"{trail} (open)")));

    [Fact]
    public async Task Autocomplete_ShouldChooseASuggestionByItsItemText_WhenATemplateDrawsIt()
    {
        var cut = RenderTrails();
        var trail = cut.Tb().Autocomplete("Trail");

        await trail.ChooseAsync("ridge", "Ridge");

        Assert.Equal("Ridge", cut.Instance.Value);
        Assert.True(trail.Suggestion("Ridge").Chosen);
        Assert.False(trail.Suggestion("Ridge Loop (open)").Chosen);
        await trail.ChooseAsync("ridge", "Ridge Loop (open)");
        Assert.Equal("Ridge Loop", cut.Instance.Value);
    }

    [Fact]
    public async Task Autocomplete_ShouldChooseASuggestionByItsItemText_WhenColumnsDrawIt()
    {
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, ["Ridge", "Ridge Loop"])
            .Add(field => field.Columns, [new("Trail", trail => trail ?? "")]));

        await cut.Tb().Autocomplete("Trail").ChooseAsync("ridge", "Ridge Loop");

        Assert.Equal("Ridge Loop", cut.Instance.Value);
    }

    [Fact]
    public async Task Autocomplete_ShouldNameTheOptions_WhenTwoShareAnItemText()
    {
        var trail = RenderTrails(trail => trail!.Split(' ')[0]).Tb().Autocomplete("Trail");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => trail.ChooseAsync("ridge", "Ridge"));

        Assert.Equal("2 options have the text \"Ridge\"; give the whole name of one: \"Ridge (open)\", "
            + "\"Ridge Loop (open)\".", error.Message);
    }

    // The option that takes the typed text carries that text too, but it's named "Use" and the text.
    [Fact]
    public async Task Autocomplete_ShouldNotTakeTheTypedText_WhenNoSuggestionHasTheTextAskedFor()
    {
        var trail = RenderTrails(freeText: true).Tb().Autocomplete("Trail");

        await Assert.ThrowsAsync<InvalidOperationException>(() => trail.ChooseAsync("Mill", "Mill"));
    }

    [Fact]
    public async Task MentionInput_ShouldChooseASuggestionByItsText_WhenATemplateDrawsIt()
    {
        var cut = Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.Items, People).Add(field => field.ItemTemplate, Person));
        var comment = cut.Tb().MentionInput("Comment");

        await comment.TypeAsync("Thanks @an");
        await comment.ChooseAsync("Andy Moss");

        Assert.Equal("Thanks @Andy Moss ", comment.Text);
    }

    [Fact]
    public async Task RichTextEditor_ShouldMentionAnItemByItsText_WhenATemplateDrawsIt()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.MentionTriggers, "@").Add(editor => editor.MentionItems, People)
            .Add(editor => editor.MentionItemTemplate, Person));

        await cut.Tb().RichTextEditor("Notes").MentionAsync("Ask @an", "Andy Moss");

        Assert.Contains("@Andy Moss", cut.Instance.Value);
    }

    [Fact]
    public async Task CommandPalette_ShouldRunACommandByItsItemText_WhenATemplateDrawsIt()
    {
        string? chosen = null;
        var cut = Render<TbCommandPalette<string>>(parameters => parameters.Add(palette => palette.Items, ["Pine", "Elm"])
            .Add(palette => palette.Label, "Picks").Add(palette => palette.Open, true)
            .Add(palette => palette.OnChoose, (string pick) => chosen = pick)
            .Add(palette => palette.ItemTemplate, pick => builder => builder.AddContent(0, $"{pick}, new")));

        await cut.Tb().CommandPalette("Picks").ChooseAsync("Elm");

        Assert.Equal("Elm", chosen);
    }

    [Fact]
    public async Task CommandPalette_ShouldNameTheCommands_WhenTwoShareAnItemText()
    {
        var cut = Render<TbCommandPalette<string>>(parameters => parameters.Add(palette => palette.Items, ["file", "map"])
            .Add(palette => palette.ItemText, _ => "Open").Add(palette => palette.Label, "Picks")
            .Add(palette => palette.Open, true)
            .Add(palette => palette.ItemTemplate, pick => builder => builder.AddContent(0, $"Open {pick}")));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cut.Tb().CommandPalette("Picks").ChooseAsync("Open"));

        Assert.Equal("2 options have the text \"Open\"; give the whole name of one: \"Open file\", \"Open map\".",
            error.Message);
    }
}
