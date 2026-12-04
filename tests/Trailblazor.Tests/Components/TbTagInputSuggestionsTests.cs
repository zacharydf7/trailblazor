using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbTagInputSuggestionsTests : BunitContext
{
    private static readonly string[] Features = ["Shade", "Shelter", "Café stop", "Water", "Waterfall"];

    private readonly FakeTimeProvider _time = new();
    private readonly BunitJSModuleInterop _handle;

    public TbTagInputSuggestionsTests()
    {
        Services.AddSingleton<TimeProvider>(_time);
        this.AddTrailblazor();
        var module = JSInterop.SetupModule("./_content/Trailblazor/tag-input.js");
        _handle = module.SetupModule("createTagInput", _ => true);
        _handle.SetupVoid("restore", _ => true).SetVoidResult();
        _handle.SetupVoid("dispose", _ => true).SetVoidResult();
        _handle.SetupVoid("focusTag", _ => true).SetVoidResult();
    }

    private IReadOnlyList<string> Tags { get; set; } = ["Shade"];

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    private static Task<IEnumerable<string>> Find(string text) =>
        Task.FromResult(Features.Where(feature => feature.Contains(text, StringComparison.OrdinalIgnoreCase)));

    private IRenderedComponent<TbTagInput> RenderTags(Action<ComponentParameterCollectionBuilder<TbTagInput>> more) =>
        Render<TbTagInput>(parameters =>
        {
            parameters.Add(field => field.Label, "Features").Add(field => field.Value, Tags)
                .Add(field => field.ValueChanged, (IReadOnlyList<string> tags) => Tags = tags);
            more(parameters);
        });

    private IRenderedComponent<TbTagInput> RenderItems(
        Action<ComponentParameterCollectionBuilder<TbTagInput>>? more = null) => RenderTags(parameters =>
    {
        parameters.Add(field => field.Items, Features);
        more?.Invoke(parameters);
    });

    private IRenderedComponent<TbTagInput> RenderSearch(
        Func<string, CancellationToken, Task<IEnumerable<string>>> search,
        Action<ComponentParameterCollectionBuilder<TbTagInput>>? more = null, TimeSpan delay = default)
    {
        return RenderTags(parameters =>
        {
            parameters.Add(field => field.Search, search).Add(field => field.DebounceDelay, delay);
            more?.Invoke(parameters);
        });
    }

    private TagInputEvents Events() =>
        ((DotNetObjectReference<TagInputEvents>)JSInterop.Invocations["createTagInput"][^1].Arguments[2]!).Value;

    [Fact]
    public void Render_ShouldMakeTheInputAComboboxThatControlsTheList_WhenGivenItems()
    {
        var cut = RenderItems();

        var input = cut.Find("input[data-part=input]");
        var listbox = cut.Find("[role=listbox]");
        Assert.Equal("combobox", input.GetAttribute("role"));
        Assert.Equal("list", input.GetAttribute("aria-autocomplete"));
        Assert.Equal("false", input.GetAttribute("aria-expanded"));
        Assert.Equal(listbox.Id, input.GetAttribute("aria-controls"));
        Assert.Equal("manual", listbox.GetAttribute("popover"));
        Assert.Equal(cut.Find("label").Id, listbox.GetAttribute("aria-labelledby"));
        Assert.NotNull(JSInterop.Invocations["createTagInput"].Single().Arguments[1]);
    }

    [Fact]
    public async Task Render_ShouldLeaveTheInputAPlainTextBox_WhenItSuggestsNothing()
    {
        var cut = RenderTags(_ => { });

        var input = cut.Find("input[data-part=input]");
        Assert.Null(input.GetAttribute("role"));
        Assert.Null(input.GetAttribute("aria-controls"));
        Assert.Empty(cut.FindAll("[role=listbox]"));
        Assert.Null(JSInterop.Invocations["createTagInput"].Single().Arguments[1]);
        // The server doesn't hear each keystroke of a field with nothing to suggest.
        await Assert.ThrowsAsync<MissingEventHandlerException>(
            () => input.InputAsync(new ChangeEventArgs { Value = "s" }));
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().TagInput("Features").SearchAsync("s"));
        Assert.Contains("give it Items or a Search", thrown.Message);
    }

    [Fact]
    public void Render_ShouldOfferNoList_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderItems();

        Assert.Empty(cut.FindAll("[role=listbox]"));
        Assert.Null(cut.Find("input[data-part=input]").GetAttribute("role"));
    }

    [Fact]
    public async Task Items_ShouldSuggestMatchesIgnoringCaseAndAccentsWithoutTheTagsAdded_WhenTheUserTypes()
    {
        var cut = RenderItems();
        var tags = cut.Tb().TagInput("Features");

        await tags.SearchAsync("SH");
        var sh = tags.Suggestions;
        await tags.SearchAsync("cafe");

        Assert.Equal(["Shelter"], sh);
        Assert.Equal(["Café stop"], tags.Suggestions);
        Assert.Equal("cafe", cut.Find("[role=listbox]").GetAttribute("data-results-for"));
        Assert.Null(cut.Find("input[data-part=input]").GetAttribute("data-input-delay"));
    }

    [Fact]
    public async Task ChooseAsync_ShouldAddTheSuggestionAndDropTheList_WhenASuggestionIsChosen()
    {
        var cut = RenderItems();
        var tags = cut.Tb().TagInput("Features");
        await tags.SearchAsync("wat");

        await tags.ChooseAsync("Waterfall");

        Assert.Equal(["Shade", "Waterfall"], Tags);
        Assert.Equal(["Shade", "Waterfall"], tags.Tags);
        Assert.Equal("Waterfall added", Announcer.Polite[^1]);
        Assert.Empty(tags.Suggestions);
        Assert.False(cut.Find("[role=listbox]").HasAttribute("data-results-for"));
    }

    [Fact]
    public async Task ChooseAsync_ShouldAddTheWholeSuggestion_WhenItHoldsASeparator()
    {
        var cut = RenderTags(parameters => parameters.Add(field => field.Items, ["Smith, Jo"]));
        var tags = cut.Tb().TagInput("Features");
        await tags.SearchAsync("smith");

        await tags.ChooseAsync("Smith, Jo");

        Assert.Equal(["Shade", "Smith, Jo"], Tags);
    }

    [Fact]
    public async Task ChooseAsync_ShouldPutTheSuggestionBackWithTheMessage_WhenTheFieldIsFull()
    {
        var cut = RenderItems(parameters => parameters.Add(field => field.MaxTags, 1));
        var tags = cut.Tb().TagInput("Features");
        await tags.SearchAsync("wat");

        await tags.ChooseAsync("Water");

        Assert.Equal(["Shade"], Tags);
        Assert.Equal("You can add only one tag.", cut.Find("[data-part=error]").TextContent.Trim());
        Assert.Equal(["Water"], (IEnumerable<string>)_handle.VerifyInvoke("restore").Arguments[0]!);
    }

    [Fact]
    public async Task AddAsync_ShouldAddTheTypedTextAndDropItsSuggestions_WhenNoSuggestionIsChosen()
    {
        var cut = RenderItems();
        var tags = cut.Tb().TagInput("Features");
        await tags.SearchAsync("wat");

        await tags.AddAsync("wat");

        Assert.Equal(["Shade", "wat"], Tags);
        Assert.Empty(tags.Suggestions);
    }

    [Fact]
    public async Task ChooseAsync_ShouldThrowListingTheSuggestions_WhenNoneHasTheName()
    {
        var cut = RenderItems();
        var tags = cut.Tb().TagInput("Features");
        await tags.SearchAsync("wat");

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => tags.ChooseAsync("Shade"));

        Assert.Equal("No option reads \"Shade\". The options read: \"Water\", \"Waterfall\".", thrown.Message);
    }

    [Fact]
    public async Task MaxItems_ShouldCapTheSuggestions_WhenMoreMatch()
    {
        var cut = RenderItems(parameters => parameters.Add(field => field.MaxItems, 2));
        var tags = cut.Tb().TagInput("Features");

        await tags.SearchAsync("");

        Assert.Equal(["Shelter", "Café stop"], tags.Suggestions);
        Assert.Equal("Suggestions: 2", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task Browse_ShouldSuggestForTheInputsTextOnce_WhenTheListOpensWithoutTyping()
    {
        var searched = new List<string>();
        var cut = RenderSearch((text, _) =>
        {
            searched.Add(text);
            return Find(text);
        });

        await cut.InvokeAsync(() => Events().OnBrowse("wat"));
        await cut.InvokeAsync(() => Events().OnBrowse("wat"));

        Assert.Equal(["wat"], searched);
        Assert.Equal(["Water", "Waterfall"], cut.Tb().TagInput("Features").Suggestions);
    }

    [Fact]
    public async Task Search_ShouldSuggestATagOnce_WhenItsResultsRepeatItInAnotherCase()
    {
        var cut = RenderSearch((_, _) => Task.FromResult<IEnumerable<string>>(["Water", "water", "Waterfall"]));
        var tags = cut.Tb().TagInput("Features");

        await tags.SearchAsync("wat");

        Assert.Equal(["Water", "Waterfall"], tags.Suggestions);
    }

    [Fact]
    public async Task Search_ShouldRunForTheTypedTextAndLeaveTheWaitToTheBrowser_WhenTheUserTypes()
    {
        var searched = new List<string>();
        var cut = RenderSearch((text, _) =>
        {
            searched.Add(text);
            return Find(text);
        }, delay: TimeSpan.FromMinutes(1));
        var tags = cut.Tb().TagInput("Features");

        await tags.SearchAsync("sh");

        Assert.Equal(["sh"], searched);
        Assert.Equal(["Shelter"], tags.Suggestions);
        Assert.Equal("60000", cut.Find("input[data-part=input]").GetAttribute("data-input-delay"));
        Assert.True(cut.Find("input[data-part=input]").HasAttribute("data-sends-on-leave"));
    }

    [Fact]
    public async Task Search_ShouldCancelTheRunningSearchAndDropItsResults_WhenTheUserTypesAgain()
    {
        var first = new TaskCompletionSource<IEnumerable<string>>();
        var tokens = new List<CancellationToken>();
        var cut = RenderSearch((text, token) =>
        {
            tokens.Add(token);
            return text == "s" ? first.Task : Find(text);
        });
        var tags = cut.Tb().TagInput("Features");

        var stale = cut.Find("input[data-part=input]").InputAsync(new ChangeEventArgs { Value = "s" });
        await tags.SearchAsync("wat");
        await cut.InvokeAsync(() => first.SetResult(["Shelter"]));
        await stale;

        Assert.True(tokens[0].IsCancellationRequested);
        Assert.Equal(["Water", "Waterfall"], tags.Suggestions);
        Assert.Equal("wat", cut.Find("[role=listbox]").GetAttribute("data-results-for"));
    }

    [Fact]
    public async Task Search_ShouldBeCanceled_WhenATagIsAddedWhileItRuns()
    {
        var found = new TaskCompletionSource<IEnumerable<string>>();
        CancellationToken token = default;
        var cut = RenderSearch((_, cancel) =>
        {
            token = cancel;
            return found.Task;
        });
        var tags = cut.Tb().TagInput("Features");

        var typing = cut.Find("input[data-part=input]").InputAsync(new ChangeEventArgs { Value = "wat" });
        await tags.AddAsync("wat");
        await cut.InvokeAsync(() => found.SetResult(["Water"]));
        await typing;

        Assert.True(token.IsCancellationRequested);
        Assert.Empty(tags.Suggestions);
    }

    [Fact]
    public async Task Search_ShouldSaySearchingOnce_WhenItTakesLongerThanHalfASecond()
    {
        var found = new TaskCompletionSource<IEnumerable<string>>();
        var cut = RenderSearch((_, _) => found.Task);

        var typing = cut.Find("input[data-part=input]").InputAsync(new ChangeEventArgs { Value = "wat" });
        _time.Advance(TimeSpan.FromMilliseconds(499));
        Assert.DoesNotContain("Searching…", Announcer.Polite);
        Assert.Equal("true", cut.Find("[role=listbox]").GetAttribute("aria-busy"));
        Assert.Equal("Searching…", cut.Find("[data-part=status]").TextContent.Trim());
        _time.Advance(TimeSpan.FromMilliseconds(1));
        cut.WaitForAssertion(() => Assert.Single(Announcer.Polite, "Searching…"));
        found.SetResult(["Water"]);
        await typing;

        cut.WaitForAssertion(() => Assert.Equal("Suggestions: 1", Announcer.Polite[^1]));
        Assert.False(cut.Find("[role=listbox]").HasAttribute("aria-busy"));
    }

    [Fact]
    public async Task Search_ShouldShowAndSayItFailedAndRaiseOnSearchFailed_WhenTheSearchThrows()
    {
        Exception? failure = null;
        var cut = RenderSearch((text, _) => text == "wa"
                ? Task.FromException<IEnumerable<string>>(new HttpRequestException("Down")) : Find(text),
            parameters => parameters.Add(field => field.OnSearchFailed, (Exception error) => failure = error));
        var tags = cut.Tb().TagInput("Features");

        await tags.SearchAsync("wa");

        Assert.Equal("Down", failure?.Message);
        Assert.Equal("Couldn't load suggestions.", cut.Find("[data-part=status]").TextContent.Trim());
        Assert.Equal("Couldn't load suggestions.", Announcer.Polite[^1]);
        await tags.SearchAsync("wat");
        Assert.Equal(["Water", "Waterfall"], tags.Suggestions);
    }

    [Fact]
    public async Task Search_ShouldAskForMoreTypingWithoutSearching_WhenTheTextIsShorterThanMinCharacters()
    {
        var searched = new List<string>();
        var cut = RenderSearch((text, _) =>
        {
            searched.Add(text);
            return Find(text);
        }, parameters => parameters.Add(field => field.MinCharacters, 2));

        await cut.Tb().TagInput("Features").SearchAsync("w");

        Assert.Empty(searched);
        Assert.Equal("Type to search", cut.Find("[data-part=status]").TextContent.Trim());
    }

    [Fact]
    public async Task Render_ShouldDescribeTheListByTheMessageInsteadOfAnOption_WhenNothingMatches()
    {
        var cut = RenderItems();

        await cut.Tb().TagInput("Features").SearchAsync("zzz");

        var message = cut.Find("[role=listbox] > [data-part=status]");
        Assert.Equal((null, "true"), (message.GetAttribute("role"), message.GetAttribute("aria-hidden")));
        Assert.Equal(message.Id, cut.Find("[role=listbox]").GetAttribute("aria-describedby"));
        Assert.Empty(cut.FindAll("[role=listbox] [role=option]"));
    }

    [Fact]
    public async Task Labels_ShouldReplaceTheListsWords_WhenGiven()
    {
        var cut = RenderItems(parameters => parameters.Add(field => field.Labels,
            new TagInputLabels { NoResults = "No such feature", Results = "{0} features" }));
        var tags = cut.Tb().TagInput("Features");

        await tags.SearchAsync("wat");
        var said = Announcer.Polite[^1];
        await tags.SearchAsync("zzz");

        Assert.Equal("2 features", said);
        Assert.Equal("No such feature", cut.Find("[data-part=status]").TextContent.Trim());
    }

    [Fact]
    public async Task RemoveAsync_ShouldSuggestTheRemovedTagAgain_WhenTheListIsOpen()
    {
        var cut = RenderItems();
        var tags = cut.Tb().TagInput("Features");
        await cut.InvokeAsync(() => Events().OnToggle(true));
        await cut.InvokeAsync(() => Events().OnBrowse(""));

        await tags.RemoveAsync("Shade");

        Assert.Equal(Features, tags.Suggestions);
    }

    [Fact]
    public async Task RemoveAsync_ShouldSuggestTheRemovedTagOnTheNextOpen_WhenTheListIsClosed()
    {
        var cut = RenderItems();
        var tags = cut.Tb().TagInput("Features");
        await tags.SearchAsync("sh");
        var said = Announcer.Polite.Count;

        await tags.RemoveAsync("Shade");
        var removed = Announcer.Polite.Skip(said).ToList();
        await cut.InvokeAsync(() => Events().OnBrowse("sh"));

        Assert.Equal(["Shade removed"], removed);
        Assert.Equal(["Shade", "Shelter"], tags.Suggestions);
    }

    [Fact]
    public async Task RemoveAsync_ShouldSearchNothing_WhenTheFieldStoppedSuggestingWithItsListOpen()
    {
        var cut = RenderItems();
        var tags = cut.Tb().TagInput("Features");
        await cut.InvokeAsync(() => Events().OnToggle(true));
        await cut.InvokeAsync(() => Events().OnBrowse(""));

        cut.Render(parameters => parameters.Add(field => field.Items, null));
        cut.WaitForAssertion(() => Assert.Equal(2, JSInterop.Invocations["createTagInput"].Count));
        var said = Announcer.Polite.Count;
        await tags.RemoveAsync("Shade");

        Assert.Equal(["Shade removed"], Announcer.Polite.Skip(said));
    }

    [Fact]
    public async Task Value_ShouldNotSuggestATagTheAppAdded_WhenTheListOpensAgain()
    {
        var cut = RenderItems();
        var tags = cut.Tb().TagInput("Features");
        await cut.InvokeAsync(() => Events().OnBrowse(""));

        cut.Render(parameters => parameters.Add(field => field.Value, ["Shade", "Water"]));
        var afterChange = tags.Suggestions;
        await cut.InvokeAsync(() => Events().OnBrowse(""));

        Assert.Empty(afterChange);
        Assert.Equal(["Shelter", "Café stop", "Waterfall"], tags.Suggestions);
    }

    [Fact]
    public async Task Items_ShouldAttachTheScriptAgainWithTheList_WhenTheyArriveAfterTheFirstRender()
    {
        var cut = RenderTags(_ => { });

        cut.Render(parameters => parameters.Add(field => field.Items, Features));

        cut.WaitForAssertion(() => Assert.Equal(2, JSInterop.Invocations["createTagInput"].Count));
        Assert.NotNull(JSInterop.Invocations["createTagInput"][1].Arguments[1]);
        await cut.Tb().TagInput("Features").SearchAsync("wat");
        Assert.Equal(["Water", "Waterfall"], cut.Tb().TagInput("Features").Suggestions);
    }
}
