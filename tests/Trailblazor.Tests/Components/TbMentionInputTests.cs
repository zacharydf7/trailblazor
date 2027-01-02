using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbMentionInputTests : BunitContext
{
    private static readonly MentionItem Ana = new("Ana Lopez") { Id = "u1", Description = "Trail crew" };
    private static readonly MentionItem Dan = new("Dan Ng") { Id = "u2" };
    private static readonly MentionItem Priya = new("Priya Shah") { Id = "u3" };

    private readonly FakeTimeProvider _time = new();
    private string? _value;
    private IReadOnlyList<Mention>? _mentions;

    public TbMentionInputTests()
    {
        this.AddTrailblazor();
        Services.AddSingleton<TimeProvider>(_time);
        JSInterop.SetupModule("./_content/Trailblazor/mention-input.js")
            .SetupModule("createMentionInput", _ => true).SetupVoid("dispose", _ => true).SetVoidResult();
    }

    [Fact]
    public void Render_ShouldBeALabeledFieldThatControlsAListOfSuggestions_WhenCalled()
    {
        var cut = RenderInput();

        var input = cut.Find("textarea[data-part=input]");
        var listbox = cut.Find("[role=listbox]");
        Assert.Equal(input.Id, cut.Find("label").GetAttribute("for"));
        Assert.Equal(("list", listbox.Id, "@"), (input.GetAttribute("aria-autocomplete"),
            input.GetAttribute("aria-controls"), input.GetAttribute("data-triggers")));
        Assert.Equal(cut.Find("label").Id, listbox.GetAttribute("aria-labelledby"));
        Assert.Equal("text", Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Title")
            .Add(field => field.Lines, 1)).Find("input[data-part=input]").GetAttribute("type"));
    }

    [Fact]
    public async Task TypeAsync_ShouldSuggestTheItemsMatchingTheTextAfterTheTrigger_WhenATriggerStartsAWord()
    {
        var cut = RenderInput();
        var field = cut.Tb().MentionInput("Comment");

        await field.TypeAsync("Thanks @an");

        Assert.Equal(["Ana Lopez", "Dan Ng"], field.Suggestions);
        Assert.Equal("Trail crew", cut.Find($"#{cut.Find("[role=option]").GetAttribute("aria-describedby")}")
            .TextContent);
        await field.TypeAsync("Thanks@an");
        Assert.Empty(field.Suggestions);
    }

    [Fact]
    public async Task ChooseAsync_ShouldPutTheMentionInAndReportIt_WhenASuggestionIsChosen()
    {
        var cut = RenderInput();
        var field = cut.Tb().MentionInput("Comment");
        await field.TypeAsync("Thanks @an");

        await field.ChooseAsync("Ana Lopez");

        Assert.Equal("Thanks @Ana Lopez ", _value);
        Assert.Equal([new Mention("@", Ana)], _mentions);
        Assert.Empty(field.Suggestions);
    }

    [Fact]
    public async Task TypeAsync_ShouldDropAMention_WhenItsTextIsDeleted()
    {
        var cut = RenderInput();
        var field = cut.Tb().MentionInput("Comment");
        await field.TypeAsync("Thanks @an");
        await field.ChooseAsync("Ana Lopez");

        await field.TypeAsync("Thanks @Ana Lo");

        Assert.Empty(_mentions!);
    }

    [Fact]
    public async Task Search_ShouldBeAskedWithTheTriggerAndText_WhenGiven()
    {
        var queries = new List<MentionQuery>();
        var cut = Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.Triggers, "@#")
            .Add(field => field.Search, (query, _) =>
            {
                queries.Add(query);
                return Task.FromResult<IEnumerable<MentionItem>>(query.Trigger == "#" ? [new("pine-hollow")] : []);
            }));

        await cut.Tb().MentionInput("Comment").TypeAsync("See #pi");

        Assert.Equal([new MentionQuery("#", "pi")], queries);
        Assert.Equal(["pine-hollow"], cut.Tb().MentionInput("Comment").Suggestions);
    }

    [Fact]
    public async Task TypeAsync_ShouldCancelTheSearchBefore_WhenTheTextChangesAgain()
    {
        var first = new TaskCompletionSource<IEnumerable<MentionItem>>();
        var tokens = new List<CancellationToken>();
        var cut = Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.Search, (query, token) =>
            {
                tokens.Add(token);
                return query.Text == "a" ? first.Task : Task.FromResult<IEnumerable<MentionItem>>([Priya]);
            }));
        var field = cut.Tb().MentionInput("Comment");

        _ = field.TypeAsync("@a");
        await field.TypeAsync("@pr");
        first.SetResult([Ana]);

        Assert.True(tokens[0].IsCancellationRequested);
        Assert.Equal(["Priya Shah"], field.Suggestions);
    }

    [Fact]
    public async Task ChooseAsync_ShouldStopTheSearchStillRunning_WhenASuggestionIsChosen()
    {
        var later = new TaskCompletionSource<IEnumerable<MentionItem>>();
        CancellationToken stopped = default;
        var cut = Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.Search, (query, token) =>
            {
                if (query.Text == "a")
                {
                    stopped = token;
                    return later.Task;
                }

                return Task.FromResult<IEnumerable<MentionItem>>([Ana, Dan]);
            }));
        var field = cut.Tb().MentionInput("Comment");
        await field.TypeAsync("@");
        _ = field.TypeAsync("@a");

        await field.ChooseAsync("Ana Lopez");
        later.SetResult([Ana]);

        Assert.True(stopped.IsCancellationRequested);
        Assert.Empty(field.Suggestions);
    }

    [Fact]
    public async Task OnChosen_ShouldNotCountTheChoice_WhenItComesFromSuggestionsALaterQueryReplaced()
    {
        var cut = RenderInput();
        var field = cut.Tb().MentionInput("Comment");
        await field.TypeAsync("@a");
        var stale = int.Parse(cut.Find("[role=listbox]").GetAttribute("data-results-for")!);
        await field.TypeAsync("@an");

        await cut.InvokeAsync(() => Events().OnChosen(0, stale));
        await cut.Find("textarea").InputAsync(new ChangeEventArgs { Value = "@Ana Lopez " });

        Assert.Null(_mentions);
    }

    [Fact]
    public async Task Render_ShouldAttachTheScriptAgain_WhenLinesSwapsTheInputForATextArea()
    {
        var cut = RenderInput();

        cut.Render(parameters => parameters.Add(field => field.Lines, 1));

        Assert.Equal(2, JSInterop.Invocations["createMentionInput"].Count);
        await cut.Tb().MentionInput("Comment").TypeAsync("@an");
        Assert.Equal(["Ana Lopez", "Dan Ng"], cut.Tb().MentionInput("Comment").Suggestions);
    }

    [Fact]
    public async Task TypeAsync_ShouldShowAndReportTheFailure_WhenTheSearchFails()
    {
        var failures = new List<Exception>();
        var cut = Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.Search, (query, _) => query.Text == "x"
                ? throw new TimeoutException("The people search timed out.")
                : Task.FromResult<IEnumerable<MentionItem>>([Ana]))
            .Add(field => field.OnSearchFailed, failure => failures.Add(failure)));
        var field = cut.Tb().MentionInput("Comment");
        await field.TypeAsync("@");

        await field.TypeAsync("@x");

        Assert.Empty(field.Suggestions);
        Assert.IsType<TimeoutException>(Assert.Single(failures));
        Assert.Contains("Couldn't load suggestions.", Services.GetRequiredService<FakeAnnouncer>().Polite);
        var status = cut.Find("[role=listbox] [data-part=status]");
        Assert.Equal(("Couldn't load suggestions.", "true"), (status.TextContent, status.GetAttribute("aria-hidden")));
        Assert.Equal(status.Id, cut.Find("[role=listbox]").GetAttribute("aria-describedby"));
        await field.TypeAsync("@");
        Assert.Empty(cut.FindAll("[data-part=status]"));
    }

    [Fact]
    public async Task Search_ShouldShowAndSayThatItRuns_WhenItTakesLongerThanHalfASecond()
    {
        var first = new TaskCompletionSource<IEnumerable<MentionItem>>();
        var second = new TaskCompletionSource<IEnumerable<MentionItem>>();
        var cut = Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.Search, (query, _) => query.Text == "a" ? first.Task : second.Task));
        var field = cut.Tb().MentionInput("Comment");

        _ = field.TypeAsync("@a");
        _time.Advance(TimeSpan.FromMilliseconds(499));
        Assert.Empty(cut.FindAll("[data-part=status]"));
        Assert.Null(cut.Find("[role=listbox]").GetAttribute("data-searching-for"));
        _time.Advance(TimeSpan.FromMilliseconds(1));
        cut.WaitForAssertion(() => Assert.Equal("Searching…", cut.Find("[data-part=status]").TextContent));

        Assert.Equal("1", cut.Find("[role=listbox]").GetAttribute("data-searching-for"));
        Assert.Contains("Searching…", Services.GetRequiredService<FakeAnnouncer>().Polite);
        // The words stay while more is typed.
        var typing = cut.InvokeAsync(() => Events().OnQuery("@", "an", 2));
        cut.WaitForAssertion(() => Assert.Equal(("Searching…", "2"), (cut.Find("[data-part=status]").TextContent,
            cut.Find("[role=listbox]").GetAttribute("data-searching-for"))));
        second.SetResult([Ana]);
        await typing;
        Assert.Equal(["Ana Lopez"], field.Suggestions);
        Assert.Empty(cut.FindAll("[data-part=status]"));
        Assert.Null(cut.Find("[role=listbox]").GetAttribute("data-searching-for"));
    }

    [Fact]
    public async Task TypeAsync_ShouldSuggestNothing_WhenTheTextIsShorterThanMinCharacters()
    {
        var queries = new List<string>();
        var cut = Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.MinCharacters, 2).Add(field => field.Search, (query, _) =>
            {
                queries.Add(query.Text);
                return Task.FromResult<IEnumerable<MentionItem>>([Ana]);
            }));
        var field = cut.Tb().MentionInput("Comment");

        await field.TypeAsync("@a");
        Assert.Empty(field.Suggestions);
        await field.TypeAsync("@an");

        Assert.Equal(["Ana Lopez"], field.Suggestions);
        Assert.Equal(["an"], queries);
    }

    [Fact]
    public void Render_ShouldGiveTheScriptTheDelayOnlyWithASearch_WhenCalled()
    {
        var cut = Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.DebounceDelay, TimeSpan.FromMilliseconds(350))
            .Add(field => field.Search, (_, _) => Task.FromResult<IEnumerable<MentionItem>>([])));

        Assert.Equal("350", cut.Find("[role=listbox]").GetAttribute("data-search-delay"));
        Assert.Null(RenderInput().Find("[role=listbox]").GetAttribute("data-search-delay"));
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(3, "8")]
    public void Render_ShouldLimitCountAndGrowTheField_WhenGivenMaxLengthShowCountAndMaxLines(int lines, string? grows)
    {
        var cut = Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.Lines, lines).Add(field => field.MaxLines, 8).Add(field => field.MaxLength, 20)
            .Add(field => field.ShowCount, true).Add(field => field.Value, "Thanks"));

        var input = cut.Find("[data-part=input]");
        var count = cut.Find("[data-part=count]");
        Assert.Equal(("20", count.Id, grows), (input.GetAttribute("maxlength"), input.GetAttribute("data-count"),
            input.GetAttribute("data-max-lines")));
        Assert.Contains(count.Id, input.GetAttribute("aria-describedby")!.Split(' '));
        Assert.Equal(("6 / 20", "6 of 20 characters"), (count.QuerySelector("[data-part=count-shown]")!.TextContent,
            count.QuerySelector("[data-part=count-said]")!.TextContent));
    }

    [Fact]
    public async Task CharactersLeft_ShouldBeSaidInTheLabelsWords_WhenTheScriptReportsThem()
    {
        var cut = Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.MaxLength, 20)
            .Add(field => field.Labels, new MentionInputLabels { CharactersLeft = "{0} letters to go" }));

        await cut.Find("textarea").TriggerEventAsync("ontbcharactersleft", new CharactersLeftEventArgs { Left = 3 });

        Assert.Contains("3 letters to go", Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public void Submit_ShouldBlockTheFormAndExplain_WhenAValueSetFromCodeIsLongerThanMaxLength()
    {
        var submitted = false;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, new object())
            .Add(form => form.OnValidSubmit, () => submitted = true)
            .AddChildContent<TbMentionInput>(field => field.Add(input => input.Label, "Comment")
                .Add(input => input.Value, "Thanks @Ana Lopez").Add(input => input.MaxLength, 10)));

        cut.Find("form").Submit();

        Assert.False(submitted);
        Assert.Equal("Comment can be at most 10 characters.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Submit_ShouldCountALineBreakAsOneCharacter_WhenTheValueWritesItAsTwo()
    {
        var submitted = false;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, new object())
            .Add(form => form.OnValidSubmit, () => submitted = true)
            .AddChildContent<TbMentionInput>(field => field.Add(input => input.Label, "Comment")
                .Add(input => input.Value, "Pine\r\nridge\r\n").Add(input => input.ShowCount, true)
                .Add(input => input.MaxLength, 11)));

        cut.Find("form").Submit();

        Assert.True(submitted);
        Assert.Equal("11 / 11", cut.Find("[data-part=count-shown]").TextContent);
    }

    [Fact]
    public void Render_ShouldThrow_WhenMaxLengthIsBelowOne()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => Render<TbMentionInput>(parameters =>
            parameters.Add(field => field.Label, "Comment").Add(field => field.MaxLength, 0)));

        Assert.Equal("TbMentionInput \"Comment\" has a MaxLength of 0; it has to be at least 1.", thrown.Message);
    }

    [Fact]
    public void Render_ShouldMakeAOneLineFieldACombobox_WhenLinesIsOne()
    {
        var cut = Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.Lines, 1));

        var input = cut.Find("input[data-part=input]");
        Assert.Equal(("combobox", "false"), (input.GetAttribute("role"), input.GetAttribute("aria-expanded")));
        Assert.Null(RenderInput().Find("textarea").GetAttribute("role"));
    }

    [Fact]
    public async Task Mentions_ShouldKeepTheMentionsGiven_WhenTheirTextStays()
    {
        var cut = RenderInput("Hi @Dan Ng", [new Mention("@", Dan)]);
        var field = cut.Tb().MentionInput("Comment");

        await field.TypeAsync("Hi @Dan Ng and @pr");
        await field.ChooseAsync("Priya Shah");

        Assert.Equal([new Mention("@", Dan), new Mention("@", Priya)], _mentions);
    }

    [Fact]
    public async Task TypeAsync_ShouldThrow_WhenTheFieldIsReadOnly()
    {
        var cut = Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.ReadOnly, true));

        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().MentionInput("Comment").TypeAsync("@a"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenATriggerIsASpace()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => Render<TbMentionInput>(parameters => parameters
            .Add(field => field.Label, "Comment").Add(field => field.Triggers, "@ ")));

        Assert.Equal("TbMentionInput needs at least one character in Triggers, and no whitespace.", thrown.Message);
    }

    private MentionInputEvents Events() => ((DotNetObjectReference<MentionInputEvents>)
        JSInterop.Invocations["createMentionInput"][^1].Arguments[2]!).Value;

    private IRenderedComponent<TbMentionInput> RenderInput(string? value = null,
        IReadOnlyList<Mention>? mentions = null)
    {
        (_value, _mentions) = (value, mentions);
        return Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.Value, value).Add(field => field.ValueChanged, text => _value = text)
            .Add(field => field.Mentions, mentions)
            .Add(field => field.MentionsChanged, found => _mentions = found)
            .Add(field => field.Items, [Ana, Dan, Priya]));
    }
}
