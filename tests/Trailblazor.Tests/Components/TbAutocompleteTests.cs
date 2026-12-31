using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Trailblazor.Internal.Events;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbAutocompleteTests : BunitContext
{
    private static readonly string[] Trails = ["Pine Hollow", "Eagle Ridge", "Cedar Flats", "Pine Bluff"];

    private static readonly string[] Campsites = [.. Enumerable.Range(1, 60).Select(number => $"Site {number}")];

    private readonly FakeTimeProvider _time = new();

    public TbAutocompleteTests()
    {
        Services.AddSingleton<TimeProvider>(_time);
        this.AddTrailblazor();
    }

    [Fact]
    public void Render_ShouldBeAComboboxThatControlsAListbox_WhenInteractive()
    {
        var cut = RenderTrails();

        var input = cut.Find("input");
        Assert.Equal("combobox", input.GetAttribute("role"));
        Assert.Equal("list", input.GetAttribute("aria-autocomplete"));
        Assert.Equal(input.Id, cut.Find("label").GetAttribute("for"));
        Assert.Equal("listbox", cut.Find($"#{input.GetAttribute("aria-controls")}").GetAttribute("role"));
    }

    [Fact]
    public void Input_ShouldSuggestTheMatchingItems_WhenTheUserTypes()
    {
        var cut = RenderTrails(maxItems: 1);

        cut.Find("input").Input("pine");

        Assert.Equal(["Pine Hollow"], cut.FindAll("[role=option]").Select(option => option.TextContent.Trim()));
    }

    [Fact]
    public void Input_ShouldIgnoreAccents_WhenTheItemsAreLocal()
    {
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Stop")
            .Add(field => field.Items, ["Café Rouge", "Pine Hollow"]));

        cut.Find("input").Input("cafe");

        Assert.Equal(["Café Rouge"], cut.FindAll("[role=option]").Select(option => option.TextContent.Trim()));
    }

    private IRenderedComponent<TbAutocomplete<string?>> RenderNumbered() => Render<TbAutocomplete<string?>>(parameters =>
        parameters.Add(field => field.Label, "Trail").Add(field => field.Items, ["Pine Bluff", "Eagle Ridge", "Café Loop"])
            .Add(field => field.ItemKeywords, trail => trail switch
            {
                "Pine Bluff" => ["No. 7", "Old Café Road"],
                "Eagle Ridge" => ["No. 41"],
                _ => [],
            }));

    [Theory]
    [InlineData("41", "Eagle Ridge")]
    [InlineData("no.", "Pine Bluff, Eagle Ridge")]
    [InlineData("cafe", "Café Loop, Pine Bluff")]
    public void ItemKeywords_ShouldFindItemsAfterThoseWhoseTextMatches_WhenTheTypedTextIsInAKeyword(string typed,
        string found)
    {
        var cut = RenderNumbered();

        cut.Find("input").Input(typed);

        Assert.Equal(found, string.Join(", ", cut.Tb().Autocomplete("Trail").Suggestions));
    }

    [Fact]
    public async Task ItemKeywords_ShouldNotCommitAnItem_WhenAKeywordIsTypedAndTheFieldLeft()
    {
        var cut = RenderNumbered();
        var trail = cut.Tb().Autocomplete("Trail");

        await trail.EnterAsync("No. 41");

        Assert.Null(cut.Instance.Value);
        await trail.ChooseAsync("41", "Eagle Ridge");
        Assert.Equal("Eagle Ridge", cut.Instance.Value);
    }

    [Fact]
    public void Input_ShouldSuggestFiftyMatches_WhenMoreMatchAndMaxItemsIsNotSet()
    {
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Campsite")
            .Add(field => field.Items, Campsites));

        cut.Find("input").Input("site");

        Assert.Equal(50, cut.FindAll("[role=option]").Count);
    }

    [Fact]
    public void Input_ShouldSuggestEveryMatch_WhenMaxItemsIsNull()
    {
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Campsite")
            .Add(field => field.Items, Campsites).Add(field => field.MaxItems, null));

        cut.Find("input").Input("site");

        Assert.Equal(Campsites.Length, cut.FindAll("[role=option]").Count);
    }

    [Fact]
    public void Click_ShouldChooseTheSuggestion_WhenAnOptionIsClicked()
    {
        string? chosen = null;
        var cut = RenderTrails(onChange: value => chosen = value);
        cut.Find("input").Input("ridge");

        cut.Find("[role=option]").Click();

        Assert.Equal("Eagle Ridge", chosen);
        Assert.Equal("Eagle Ridge", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void ItemDisabled_ShouldMarkTheSuggestionAndKeepItFromBeingChosen_WhenItIsDisabled()
    {
        string? chosen = null;
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.ItemDisabled, trail => trail == "Eagle Ridge")
            .Add(field => field.ValueChanged, (string? next) => chosen = next));
        cut.Find("input").Input("ridge");

        var option = cut.Find("[role=option]");
        var marked = option.GetAttribute("aria-disabled");
        var described = cut.Tb().Autocomplete("Trail").Suggestion("Eagle Ridge");
        option.Click();
        cut.Find("input").Input("Eagle Ridge");
        cut.Find("input").Change("Eagle Ridge");

        Assert.Equal("true", marked);
        Assert.True(described.Disabled);
        Assert.Null(chosen);
        Assert.Equal("", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void ItemDisabledReason_ShouldDescribeTheSuggestionWithoutNamingIt_WhenItIsDisabled()
    {
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.ItemDisabled, trail => trail == "Eagle Ridge")
            .Add(field => field.ItemDisabledReason, _ => "Flooded.")
            .Add(field => field.ItemAttributes, trail => new Dictionary<string, object>
            {
                ["class"] = "trail", ["data-trail"] = trail!.Length,
            }));

        cut.Find("input").Input("e");

        var field = cut.Tb().Autocomplete("Trail");
        Assert.Equal("Flooded.", field.Suggestion("Eagle Ridge").DisabledReason);
        var reason = Assert.Single(cut.FindAll("[data-part=reason]"));
        var option = cut.Find("[role=option][aria-disabled=true]");
        Assert.Equal((reason.Id, "tb-select__option trail", "11"), (option.GetAttribute("aria-describedby"),
            option.ClassName, option.GetAttribute("data-trail")));
    }

    [Fact]
    public async Task ChooseAsync_ShouldThrow_WhenTheSuggestionIsDisabled()
    {
        string? chosen = null;
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.ItemDisabled, trail => trail == "Eagle Ridge")
            .Add(field => field.ValueChanged, (string? next) => chosen = next));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Autocomplete("Trail").ChooseAsync("ridge", "Eagle Ridge"));

        Assert.Equal("The suggestion \"Eagle Ridge\" is disabled.", error.Message);
        Assert.Null(chosen);
    }

    [Fact]
    public void Render_ShouldPutTheHeaderAndFooterInThePopupOutsideTheListbox_WhenGivenThem()
    {
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.Header, "Open trails")
            .Add(field => field.Footer, builder => builder.AddMarkupContent(0, "<button>Add a trail</button>")));
        cut.Find("input").Input("pine");

        var popup = cut.Find("[data-part=popup]");
        var listbox = cut.Find("[role=listbox]");
        Assert.Equal("manual", popup.GetAttribute("popover"));
        Assert.False(listbox.HasAttribute("popover"));
        Assert.Equal(["header", "listbox", "footer"], popup.Children.Select(part => part.GetAttribute("data-part")));
        Assert.Equal("Open trails", popup.Children[0].TextContent);
        Assert.Empty(listbox.QuerySelectorAll("button"));
        Assert.Equal(2, listbox.QuerySelectorAll("[role=option]").Length);
    }

    [Fact]
    public void Render_ShouldKeepTheListboxAsThePopup_WhenThereIsNoHeaderOrFooter()
    {
        var cut = RenderTrails();

        Assert.Equal("manual", cut.Find("[role=listbox]").GetAttribute("popover"));
        Assert.Empty(cut.FindAll("[data-part=popup]"));
    }

    [Fact]
    public void Footer_ShouldAttachTheScriptAgainToTheNewList_WhenItComesOrGoes()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/autocomplete.js");
        module.SetupModule("createAutocomplete", _ => true).Mode = JSRuntimeMode.Loose;
        var cut = RenderTrails();

        cut.Render(parameters => parameters.Add(field => field.Footer, "Add a trail"));
        cut.Render(parameters => parameters.Add(field => field.Header, "Open trails"));
        Assert.Equal(2, module.Invocations["createAutocomplete"].Count);
        cut.Render(parameters => parameters.Add(field => field.Footer, (RenderFragment?)null)
            .Add(field => field.Header, (RenderFragment?)null));

        Assert.Equal(3, module.Invocations["createAutocomplete"].Count);
    }

    [Fact]
    public void ItemGroup_ShouldListEachGroupsSuggestionsTogetherUnderItsName_WhenGiven()
    {
        string[] trails = ["Pine Hollow", "Eagle Ridge", "Pine Bluff", "Cedar Flats"];
        var regions = new Dictionary<string, string?>
        {
            ["Pine Hollow"] = "North", ["Eagle Ridge"] = "South", ["Pine Bluff"] = "North", ["Cedar Flats"] = null,
        };
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, trails).Add(field => field.ItemGroup, trail => regions[trail!]));

        cut.Find("input").Input("e");

        var groups = cut.FindAll("[role=listbox] > [role=group]");
        Assert.Equal(["North", "South"], groups.Select(group =>
            cut.Find($"#{group.GetAttribute("aria-labelledby")}").TextContent));
        Assert.Equal(["Pine Hollow", "Pine Bluff"], groups[0].QuerySelectorAll("[role=option]")
            .Select(option => option.TextContent.Trim()));
        Assert.Equal(["Pine Hollow", "Pine Bluff", "Eagle Ridge", "Cedar Flats"],
            cut.Tb().Autocomplete("Trail").Suggestions);
        Assert.Equal("South", cut.Tb().Autocomplete("Trail").Suggestion("Eagle Ridge").Group);
        Assert.Null(cut.Tb().Autocomplete("Trail").Suggestion("Cedar Flats").Group);
        Assert.Equal(["0", "1", "2", "3"], cut.FindAll("[role=option]").Select(option => option.Id!.Split('-')[^1]));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Click_ShouldLeaveTheValue_WhenTheFieldTurnedReadOnlyOrDisabledWithTheListShowing(bool readOnly, bool disabled)
    {
        string? chosen = null;
        var cut = RenderTrails(onChange: value => chosen = value);
        cut.Find("input").Input("ridge");

        cut.Render(parameters => parameters.Add(field => field.ReadOnly, readOnly).Add(field => field.Disabled, disabled));
        cut.Find("[role=option]").Click();

        Assert.Null(chosen);
    }

    [Theory]
    [InlineData("Eagle Ridge", false)]
    [InlineData("Somewhere new", true)]
    [InlineData("", false)]
    public void Change_ShouldPutBackTheValuesText_WhenTheFieldTurnedReadOnlyWithTextTyped(string typed, bool freeText)
    {
        var changes = 0;
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.Value, "Pine Hollow")
            .Add(field => field.FreeText, freeText).Add(field => field.ValueChanged, (string? _) => changes++));
        cut.Find("input").Input(typed);

        cut.Render(parameters => parameters.Add(field => field.ReadOnly, true));
        cut.Find("input").Change(typed);

        Assert.Equal(0, changes);
        Assert.Equal("Pine Hollow", cut.Find("input").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-part=option]"));
    }

    [Fact]
    public void Input_ShouldSearchAtOnceAndLeaveTheWaitToTheBrowser_WhenGivenASearch()
    {
        var searched = new List<string>();
        var cut = Render<TbAutocomplete<string>>(parameters => parameters
            .Add(field => field.DebounceDelay, TimeSpan.FromMinutes(1)).Add(field => field.Search, (text, _) =>
            {
                searched.Add(text);
                return Task.FromResult(Trails.Where(trail => trail.Contains(text, StringComparison.OrdinalIgnoreCase)));
            }));

        cut.Find("input").Input("pine b");

        cut.WaitForAssertion(() => Assert.Equal(["Pine Bluff"],
            cut.FindAll("[role=option]").Select(option => option.TextContent.Trim())));
        Assert.Equal(["pine b"], searched);
        Assert.Equal("60000", cut.Find("input").GetAttribute("data-input-delay"));
    }

    [Fact]
    public void OnTextChanged_ShouldReportAtOnce_WhenTheBrowserWaitsForASearch()
    {
        var reported = new List<string>();
        var cut = Render<TbAutocomplete<string>>(parameters => parameters
            .Add(field => field.DebounceDelay, TimeSpan.FromMinutes(1))
            .Add(field => field.Search, (_, _) => Task.FromResult<IEnumerable<string>>(Trails))
            .Add(field => field.OnTextChanged, (string text) => reported.Add(text)));

        cut.Find("input").Input("pin");

        cut.WaitForAssertion(() => Assert.Equal(["pin"], reported));
    }

    [Fact]
    public void Render_ShouldLeaveTheWaitToTheServer_WhenGivenNoSearch()
    {
        var cut = Render<TbAutocomplete<string>>(parameters => parameters.Add(field => field.Items, Trails));

        Assert.False(cut.Find("input").HasAttribute("data-input-delay"));
    }

    [Fact]
    public async Task Input_ShouldCancelTheRunningSearch_WhenTheUserTypesAgain()
    {
        var tokens = new List<CancellationToken>();
        var cut = Render<TbAutocomplete<string>>(parameters => parameters
            .Add(field => field.DebounceDelay, TimeSpan.Zero)
            .Add(field => field.Search, async (text, token) =>
            {
                tokens.Add(token);
                if (tokens.Count == 1)
                {
                    await Task.Delay(Timeout.Infinite, token);
                }

                return Trails.Where(trail => trail.Contains(text, StringComparison.OrdinalIgnoreCase));
            }));

        var first = cut.InvokeAsync(() => cut.Find("input").Input("p"));
        await cut.InvokeAsync(() => cut.Find("input").Input("pine b"));
        await first;

        Assert.True(tokens[0].IsCancellationRequested);
        cut.WaitForAssertion(() => Assert.Equal(["Pine Bluff"],
            cut.FindAll("[role=option]").Select(option => option.TextContent.Trim())));
    }

    [Fact]
    public async Task Render_ShouldDescribeTheClearButtonByTheFieldsLabel_WhenThereIsTextToClear()
    {
        var cut = Render<TbAutocomplete<string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.DebounceDelay, TimeSpan.Zero).Add(field => field.Clearable, true)
            .Add(field => field.Search, (_, _) => Task.FromResult<IEnumerable<string>>([])));

        await cut.InvokeAsync(() => cut.Find("input").Input("lak"));

        var clear = cut.Find("[data-part=clear]");
        Assert.Equal("Trail", cut.Find($"[id='{clear.GetAttribute("aria-describedby")}']").TextContent.Trim());
    }

    [Fact]
    public async Task Clear_ShouldStopTheSearch_WhenOneIsRunning()
    {
        var cut = Render<TbAutocomplete<string>>(parameters => parameters
            .Add(field => field.DebounceDelay, TimeSpan.Zero)
            .Add(field => field.Clearable, true)
            .Add(field => field.Search, async (_, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return [];
            }));
        var typing = cut.InvokeAsync(() => cut.Find("input").Input("lak"));

        await cut.InvokeAsync(() => cut.Find("[data-part=clear]").Click());
        await typing;

        Assert.False(cut.Find("[role=listbox]").HasAttribute("aria-busy"));
    }

    [Fact]
    public async Task Render_ShouldShowAndSayTheLabelsText_WhenGivenLabels()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = Render<TbAutocomplete<string>>(parameters => parameters
            .Add(field => field.DebounceDelay, TimeSpan.Zero).Add(field => field.Clearable, true)
            .Add(field => field.Labels,
                new AutocompleteLabels { Clear = "Empty", SearchFailed = "Trails are offline." })
            .Add(field => field.Search, (_, _) => Task.FromException<IEnumerable<string>>(new IOException("Down"))));

        await cut.InvokeAsync(() => cut.Find("input").Input("pi"));

        cut.WaitForAssertion(() =>
            Assert.Equal("Trails are offline.", cut.Find("[data-part=status]").TextContent.Trim()));
        announcer.WaitForAssertion(() =>
            Assert.Equal("Trails are offline.", announcer.Find("[role=status] p").TextContent));
        Assert.Equal("Empty", cut.Find("[data-part=clear]").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Search_ShouldSayTheSuggestionsFailedAndRaiseTheError_WhenTheSearchThrows()
    {
        var announcer = Render<AnnouncerHost>();
        Exception? failure = null;
        var calls = 0;
        var cut = Render<TbAutocomplete<string>>(parameters => parameters
            .Add(field => field.DebounceDelay, TimeSpan.Zero)
            .Add(field => field.OnSearchFailed, (Exception error) => failure = error)
            .Add(field => field.Search, (_, _) => ++calls == 1
                ? Task.FromException<IEnumerable<string>>(new HttpRequestException("Down"))
                : Task.FromResult<IEnumerable<string>>(Trails)));

        await cut.InvokeAsync(() => cut.Find("input").Input("pi"));
        cut.WaitForAssertion(() =>
            Assert.Equal("Couldn't load suggestions.", cut.Find("[data-part=status]").TextContent.Trim()));
        Assert.Equal("Down", failure?.Message);
        Assert.False(cut.Find("[role=listbox]").HasAttribute("aria-busy"));
        announcer.WaitForAssertion(() =>
            Assert.Equal("Couldn't load suggestions.", announcer.Find("[role=status] p").TextContent));
        await cut.InvokeAsync(() => cut.Find("input").Input("pin"));

        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll("[role=option]").Count));
    }

    [Fact]
    public async Task Search_ShouldIgnoreAnEarlierSearchsFailure_WhenItEndsAfterTheUserTypedAgain()
    {
        var first = new TaskCompletionSource<IEnumerable<string>>();
        Exception? failure = null;
        var calls = 0;
        var cut = Render<TbAutocomplete<string>>(parameters => parameters
            .Add(field => field.DebounceDelay, TimeSpan.Zero)
            .Add(field => field.OnSearchFailed, (Exception error) => failure = error)
            .Add(field => field.Search, (_, _) => ++calls == 1 ? first.Task
                : Task.FromResult<IEnumerable<string>>(Trails)));
        var typed = cut.InvokeAsync(() => cut.Find("input").Input("pi"));
        await cut.InvokeAsync(() => cut.Find("input").Input("pin"));

        await cut.InvokeAsync(() => first.SetException(new InvalidOperationException("Cancelled upstream")));
        await typed;

        Assert.Null(failure);
        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll("[role=option]").Count));
    }

    [Fact]
    public async Task Search_ShouldAskForMoreTyping_WhenAFailedSearchsTextBecomesTooShort()
    {
        var cut = Render<TbAutocomplete<string>>(parameters => parameters
            .Add(field => field.DebounceDelay, TimeSpan.Zero)
            .Add(field => field.MinCharacters, 2)
            .Add(field => field.Search, (_, _) => Task.FromException<IEnumerable<string>>(new IOException())));
        await cut.InvokeAsync(() => cut.Find("input").Input("pi"));

        await cut.InvokeAsync(() => cut.Find("input").Input("p"));

        Assert.Equal("Type to search", cut.Find("[data-part=status]").TextContent.Trim());
    }

    [Fact]
    public async Task Browse_ShouldShowThatItIsSearchingThenTheSuggestions_WhenTheListOpensWithoutTyping()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/autocomplete.js");
        module.SetupModule("createAutocomplete", _ => true).Mode = JSRuntimeMode.Loose;
        var found = new TaskCompletionSource<IEnumerable<string>>();
        var cut = Render<TbAutocomplete<string>>(parameters => parameters
            .Add(field => field.DebounceDelay, TimeSpan.Zero)
            .Add(field => field.Search, (_, _) => found.Task));
        var events = (DotNetObjectReference<AutocompleteEvents>)module.Invocations["createAutocomplete"].Single()
            .Arguments[2]!;

        var browse = cut.InvokeAsync(() => events.Value.OnBrowse());
        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[role=listbox]").GetAttribute("aria-busy")));
        Assert.Equal("Searching…", cut.Find("[data-part=status]").TextContent.Trim());
        found.SetResult(Trails);
        await browse;

        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll("[role=option]").Count));
    }

    [Fact]
    public async Task Search_ShouldSaySearchingOnce_WhenItTakesLongerThanHalfASecond()
    {
        var found = new TaskCompletionSource<IEnumerable<string>>();
        var cut = Render<TbAutocomplete<string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.DebounceDelay, TimeSpan.Zero).Add(field => field.Search, (_, _) => found.Task));
        var announcer = Services.GetRequiredService<FakeAnnouncer>();

        var typing = cut.Find("input").InputAsync(new ChangeEventArgs { Value = "pine" });
        _time.Advance(TimeSpan.FromMilliseconds(499));
        Assert.DoesNotContain("Searching…", announcer.Polite);
        _time.Advance(TimeSpan.FromMilliseconds(1));
        cut.WaitForAssertion(() => Assert.Single(announcer.Polite, "Searching…"));
        found.SetResult(Trails);
        await typing;

        cut.WaitForAssertion(() => Assert.Equal("Suggestions: 4", announcer.Polite[^1]));
    }

    [Fact]
    public async Task Search_ShouldStayQuietAboutSearching_WhenItFinishesWithinHalfASecond()
    {
        var cut = Render<TbAutocomplete<string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.DebounceDelay, TimeSpan.Zero)
            .Add(field => field.Search, (_, _) => Task.FromResult<IEnumerable<string>>(Trails)));
        var announcer = Services.GetRequiredService<FakeAnnouncer>();

        await cut.Find("input").InputAsync(new ChangeEventArgs { Value = "pine" });
        _time.Advance(TimeSpan.FromSeconds(1));
        await cut.InvokeAsync(() => { });

        Assert.DoesNotContain("Searching…", announcer.Polite);
    }

    [Fact]
    public async Task Search_ShouldSayTheCountAgain_WhenASlowSearchFindsAsManyAsBefore()
    {
        var slow = new TaskCompletionSource<IEnumerable<string>>();
        var searches = new Queue<Task<IEnumerable<string>>>([Task.FromResult<IEnumerable<string>>(Trails), slow.Task]);
        var cut = Render<TbAutocomplete<string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.DebounceDelay, TimeSpan.Zero).Add(field => field.Search, (_, _) => searches.Dequeue()));
        var announcer = Services.GetRequiredService<FakeAnnouncer>();
        await cut.Find("input").InputAsync(new ChangeEventArgs { Value = "p" });

        var typing = cut.Find("input").InputAsync(new ChangeEventArgs { Value = "pi" });
        _time.Advance(TimeSpan.FromMilliseconds(500));
        cut.WaitForAssertion(() => Assert.Equal("Searching…", announcer.Polite[^1]));
        slow.SetResult(Trails);
        await typing;

        cut.WaitForAssertion(() => Assert.Equal("Suggestions: 4", announcer.Polite[^1]));
    }

    [Theory]
    [InlineData(true, "")]
    [InlineData(false, null)]
    public void Render_ShouldMarkTheInputForTheScriptToOpenOnFocus_WhenOpenOnFocusIsSet(bool openOnFocus, string? mark)
    {
        var cut = Render<TbAutocomplete<string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.OpenOnFocus, openOnFocus));

        Assert.Equal(mark, cut.Find("input").GetAttribute("data-open-on-focus"));
    }

    [Fact]
    public void Open_ShouldShowTheSuggestions_WhenTheParentOpensTheList()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/autocomplete.js");
        var handle = module.SetupModule("createAutocomplete", _ => true);
        handle.Setup<bool>("setOpen", call => call.Arguments[0] is true).SetResult(true);

        var cut = Render<TbAutocomplete<string>>(parameters => parameters.Add(field => field.Items, Trails)
            .Add(field => field.Open, true));

        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll("[role=option]").Count));
    }

    [Fact]
    public void Input_ShouldAnnounceTheNumberOfSuggestionsOnlyWhenItChanges_WhenTheUserTypes()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderTrails();

        cut.Find("input").Input("p");
        cut.Find("input").Input("pi");
        cut.Find("input").Input("pine b");

        Assert.Equal(["Suggestions: 2", "Suggestions: 1"],
            announcer.FindAll("[role=status] p").Select(spoken => spoken.TextContent));
    }

    [Fact]
    public void Change_ShouldPutBackTheChosenText_WhenTypedTextIsntASuggestion()
    {
        var cut = RenderTrails("Cedar Flats");

        cut.Find("input").Input("mountain");
        cut.Find("input").Change("mountain");

        Assert.Equal("Cedar Flats", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Change_ShouldChooseASuggestion_WhenTheTypedTextMatchesOne()
    {
        string? chosen = null;
        var cut = RenderTrails(onChange: value => chosen = value);

        cut.Find("input").Input("eagle ridge");
        cut.Find("input").Change("eagle ridge");

        Assert.Equal("Eagle Ridge", chosen);
    }

    [Fact]
    public void Change_ShouldChooseTheItem_WhenTheTextMatchesItIgnoringAccents()
    {
        string? chosen = null;
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Stop")
            .Add(field => field.Items, ["Café Rouge", "Pine Hollow"])
            .Add(field => field.ValueChanged, (string? value) => chosen = value));

        cut.Find("input").Input("cafe rouge");
        cut.Find("input").Change("cafe rouge");

        Assert.Equal("Café Rouge", chosen);
    }

    [Fact]
    public void Change_ShouldDropAParseError_WhenTheValuesOwnTextIsTypedBack()
    {
        var cut = Render<TbAutocomplete<double?>>(parameters => parameters.Add(field => field.FreeText, true)
            .Add(field => field.Value, 5).Add(field => field.Items, [5, 10]));

        cut.Find("input").Input("abc");
        cut.Find("input").Change("abc");
        Assert.NotEmpty(cut.FindAll("[data-part=error]"));
        cut.Find("input").Input("5");
        cut.Find("input").Change("5");

        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public void Change_ShouldClearTheValue_WhenTheTextIsEmptied()
    {
        string? chosen = "Cedar Flats";
        var cut = RenderTrails("Cedar Flats", onChange: value => chosen = value);

        cut.Find("input").Input("");
        cut.Find("input").Change("");

        Assert.Null(chosen);
    }

    [Theory]
    [InlineData("8.25")]
    [InlineData("٨٫٢٥")]
    public void Change_ShouldReadTheTypedTextAsTheValue_WhenFreeText(string text)
    {
        double? weight = null;
        var cut = Render<TbAutocomplete<double?>>(parameters => parameters.Add(field => field.FreeText, true)
            .Add(field => field.Items, [5, 10])
            .Add(field => field.ValueChanged, (double? value) => weight = value));

        cut.Find("input").Input(text);
        cut.Find("input").Change(text);

        Assert.Equal(8.25, weight);
    }

    [Fact]
    public void Render_ShouldSayWhyTheListIsEmpty_WhenNothingMatchesOrMoreTextIsNeeded()
    {
        var cut = RenderTrails(minCharacters: 2);

        cut.Find("input").Input("p");
        Assert.Equal("Type to search", cut.Find("[data-part=status]").TextContent.Trim());
        cut.Find("input").Input("zzz");

        Assert.Equal("No matches", cut.Find("[data-part=status]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldDescribeTheListByTheMessageInsteadOfAnOption_WhenOnlyAMessageShows()
    {
        var cut = RenderTrails(minCharacters: 2);

        cut.Find("input").Input("p");

        var message = cut.Find("[role=listbox] > [data-part=status]");
        Assert.Equal((null, "true"), (message.GetAttribute("role"), message.GetAttribute("aria-hidden")));
        Assert.Equal(message.Id, cut.Find("[role=listbox]").GetAttribute("aria-describedby"));
        Assert.Empty(cut.FindAll("[role=listbox] [role=option]"));
    }

    [Fact]
    public void Click_ShouldClearTheFieldAndFocusIt_WhenTheClearButtonIsClicked()
    {
        string? chosen = "Cedar Flats";
        var cut = RenderTrails("Cedar Flats", onChange: value => chosen = value, clearable: true);

        cut.Find("[data-part=clear]").Click();

        Assert.Null(chosen);
        Assert.Equal("", cut.Find("input").GetAttribute("value"));
        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public void Render_ShouldBeAPlainTextInput_WhenRenderedStatically()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderTrails("Cedar Flats");

        var input = cut.Find("input");
        Assert.Null(input.GetAttribute("role"));
        Assert.True(input.HasAttribute("data-static"));
        Assert.Empty(cut.FindAll("[role=listbox]"));
        Assert.Equal("Cedar Flats", input.GetAttribute("value"));
    }

    [Fact]
    public void OnTextChanged_ShouldReportTheTextOnce_WhenTheUserPausesTyping()
    {
        var reported = new List<string>();
        var cut = RenderReporting(reported);

        cut.Find("input").Input("p");
        cut.Find("input").Input("pin");
        Assert.Empty(reported);
        _time.Advance(TimeSpan.FromMilliseconds(200));

        cut.WaitForAssertion(() => Assert.Equal(["pin"], reported));
    }

    [Fact]
    public void OnTextChanged_ShouldReportAtOnce_WhenASuggestionIsChosenOrTheFieldIsCleared()
    {
        var reported = new List<string>();
        var cut = RenderReporting(reported);
        cut.Find("input").Input("ridge");

        cut.Find("[role=option]").Click();
        cut.Find("[data-part=clear]").Click();
        _time.Advance(TimeSpan.FromMilliseconds(200));

        Assert.Equal(["Eagle Ridge", ""], reported);
    }

    [Fact]
    public async Task Choose_ShouldCountTheChoiceOnceOnTextChangedHasFinished_WhenTheListenerIsSlow()
    {
        var reported = new TaskCompletionSource();
        var reports = 0;
        // The typed text's report finishes at once; the choice's waits for the test.
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails)
            .Add(field => field.OnTextChanged, (string _) => ++reports == 1 ? Task.CompletedTask : reported.Task));
        string? Handled() => cut.Find("[role=listbox]").GetAttribute("data-handled");
        var typing = cut.Find("input").InputAsync(new ChangeEventArgs { Value = "ridge" });
        _time.Advance(TimeSpan.FromMilliseconds(200));
        await typing;
        var typed = Handled();

        var choosing = cut.Find("[role=option]").ClickAsync(new());
        // The app can render the field while its listener runs, which mustn't show the choice counted yet.
        cut.Render();
        var pending = Handled();
        await cut.InvokeAsync(reported.SetResult);
        await choosing;

        Assert.Equal(("1", "1", "2"), (typed, pending, Handled()));
    }

    [Fact]
    public void OnTextChanged_ShouldStayQuiet_WhenTheParentSetsTheValue()
    {
        var reported = new List<string>();
        var cut = RenderReporting(reported);

        cut.Render(parameters => parameters.Add(field => field.Value, "Cedar Flats"));

        Assert.Equal("Cedar Flats", cut.Find("input").GetAttribute("value"));
        Assert.Empty(reported);
    }

    [Fact]
    public void OnTextChanged_ShouldReportTheText_WhenItIsTooShortToSearch()
    {
        var reported = new List<string>();
        var cut = RenderReporting(reported, parameters => parameters.Add(field => field.MinCharacters, 3));

        cut.Find("input").Input("pi");
        _time.Advance(TimeSpan.FromMilliseconds(200));

        cut.WaitForAssertion(() => Assert.Equal(["pi"], reported));
    }

    [Fact]
    public void Input_ShouldShowTheSuggestions_WhenAnOnTextChangedListenerIsStillRunning()
    {
        var listening = new TaskCompletionSource();
        var cut = Render<TbAutocomplete<string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Search, (text, _) => Task.FromResult(Trails.Where(trail => trail.StartsWith(text,
                StringComparison.OrdinalIgnoreCase))))
            .Add(field => field.OnTextChanged, (string _) => listening.Task));

        cut.Find("input").Input("Eagle");

        cut.WaitForAssertion(() => Assert.Equal("Eagle Ridge", cut.Find("[role=option]").TextContent.Trim()));
        listening.SetResult();
    }

    [Theory]
    [InlineData(false, "Cedar Flats")]
    [InlineData(true, "zzz")]
    public void OnTextChanged_ShouldReportAtOnce_WhenLeavingTheFieldSettlesTheText(bool freeText, string expected)
    {
        var reported = new List<string>();
        var cut = RenderReporting(reported, parameters => parameters.Add(field => field.Value, "Cedar Flats")
            .Add(field => field.FreeText, freeText));
        cut.Find("input").Input("zzz");

        cut.Find("input").Change("zzz");

        Assert.Equal([expected], reported);
    }

    [Fact]
    public void OnTextChanged_ShouldReportTheTypedText_WhenAFreeTextFieldWithAnAsyncBindingIsLeftEarly()
    {
        var reported = new List<string>();
        var cut = Render<BindingParent>(parameters => parameters.Add(parent => parent.Reported, reported));
        cut.Find("input").Input("zzz");

        cut.Find("input").Change("zzz");

        cut.WaitForAssertion(() => Assert.Equal(["zzz"], reported));
    }

    [Fact]
    public void OnTextChanged_ShouldReportOnce_WhenLeavingTheFieldChoosesTheTypedSuggestion()
    {
        var reported = new List<string>();
        var cut = RenderReporting(reported);
        cut.Find("input").Input("eagle ridge");

        cut.Find("input").Change("eagle ridge");

        Assert.Equal(["Eagle Ridge"], reported);
    }

    [Fact]
    public void OnTextChanged_ShouldNotRepeatTheText_WhenTheFieldIsLeftAfterItWasReported()
    {
        var reported = new List<string>();
        var cut = RenderReporting(reported, parameters => parameters.Add(field => field.FreeText, true));
        cut.Find("input").Input("pin");
        _time.Advance(TimeSpan.FromMilliseconds(200));
        cut.WaitForAssertion(() => Assert.Equal(["pin"], reported));

        cut.Find("input").Change("pin");

        Assert.Equal(["pin"], reported);
    }

    [Fact]
    public void OnTextChanged_ShouldReportTheValuesText_WhenLeavingPutsItBackAfterTheTypedTextWasReported()
    {
        var reported = new List<string>();
        var cut = RenderReporting(reported, parameters => parameters.Add(field => field.Value, "Cedar Flats"));
        cut.Find("input").Input("zzz");
        _time.Advance(TimeSpan.FromMilliseconds(200));
        cut.WaitForAssertion(() => Assert.Equal(["zzz"], reported));

        cut.Find("input").Change("zzz");

        Assert.Equal(["zzz", "Cedar Flats"], reported);
    }

    [Fact]
    public void OnTextChanged_ShouldReportTheEmptyText_WhenAFieldThatStartedWithAValueIsCleared()
    {
        var reported = new List<string>();
        var cut = RenderReporting(reported, parameters => parameters.Add(field => field.Value, "Cedar Flats"));

        cut.Find("[data-part=clear]").Click();

        Assert.Equal([""], reported);
    }

    [Fact]
    public void OnTextChanged_ShouldReportTheChoiceAgain_WhenTheParentResetTheValueInBetween()
    {
        var reported = new List<string>();
        var cut = RenderReporting(reported);
        cut.Find("input").Input("ridge");
        cut.Find("[role=option]").Click();
        cut.Render(parameters => parameters.Add(field => field.Value, null));

        cut.Find("input").Input("ridge");
        cut.Find("[role=option]").Click();

        Assert.Equal(["Eagle Ridge", "Eagle Ridge"], reported);
    }

    [Fact]
    public void Choose_ShouldNotReportTheText_WhenTheParentRemovesTheFieldWhileHandlingTheValue()
    {
        var reported = new List<string>();
        var cut = Render<RemovingParent>(parameters => parameters.Add(parent => parent.Reported, reported));
        cut.Find("input").Input("ridge");

        cut.Find("[role=option]").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("input")));
        Assert.Empty(reported);
    }

    private IRenderedComponent<TbAutocomplete<string?>> RenderReporting(List<string> reported,
        Action<ComponentParameterCollectionBuilder<TbAutocomplete<string?>>>? configure = null) =>
        Render<TbAutocomplete<string?>>(parameters =>
        {
            parameters.Add(field => field.Label, "Trail").Add(field => field.Items, Trails)
                .Add(field => field.Clearable, true)
                .Add(field => field.OnTextChanged, (string text) => reported.Add(text));
            configure?.Invoke(parameters);
        });

    // Binds a free-text field with an async handler, as @bind-Value:after does, so the field renders again mid-change.
    private sealed class BindingParent : ComponentBase
    {
        private string? _trail;

        [Parameter]
        public List<string> Reported { get; set; } = [];

        [Parameter]
        public bool UpdateOnInput { get; set; }

        [Parameter]
        public Func<string?, Task> Saving { get; set; } = async _ => await Task.Yield();

        public string? Trail => _trail;

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbAutocomplete<string?>>(0);
            builder.AddComponentParameter(1, nameof(TbAutocomplete<string?>.Label), "Trail");
            builder.AddComponentParameter(2, nameof(TbAutocomplete<string?>.Items), Trails);
            builder.AddComponentParameter(3, nameof(TbAutocomplete<string?>.FreeText), true);
            builder.AddComponentParameter(4, nameof(TbAutocomplete<string?>.Value), _trail);
            builder.AddComponentParameter(5, nameof(TbAutocomplete<string?>.ValueChanged),
                EventCallback.Factory.Create<string?>(this, async value =>
                {
                    await Saving(value);
                    _trail = value;
                }));
            builder.AddComponentParameter(6, nameof(TbAutocomplete<string?>.OnTextChanged),
                EventCallback.Factory.Create<string>(this, Reported.Add));
            builder.AddComponentParameter(7, nameof(TbAutocomplete<string?>.UpdateOnInput), UpdateOnInput);
            builder.CloseComponent();
        }
    }

    // Closes its editor once a trail is chosen, as a dialog or an inline editor does.
    private sealed class RemovingParent : ComponentBase
    {
        private bool _editing = true;

        [Parameter]
        public List<string> Reported { get; set; } = [];

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            if (!_editing)
            {
                return;
            }

            builder.OpenComponent<TbAutocomplete<string?>>(0);
            builder.AddComponentParameter(1, nameof(TbAutocomplete<string?>.Label), "Trail");
            builder.AddComponentParameter(2, nameof(TbAutocomplete<string?>.Items), Trails);
            builder.AddComponentParameter(3, nameof(TbAutocomplete<string?>.ValueChanged),
                EventCallback.Factory.Create<string?>(this, async _ =>
                {
                    await Task.Yield();
                    _editing = false;
                }));
            builder.AddComponentParameter(4, nameof(TbAutocomplete<string?>.OnTextChanged),
                EventCallback.Factory.Create<string>(this, Reported.Add));
            builder.CloseComponent();
        }
    }

    [Fact]
    public async Task Typing_ShouldReachTheField_WhenItRendersBetweenATestReadingTheInputAndRaisingItsEvents()
    {
        string? chosen = null;
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.ValueChanged, (string? value) => chosen = value));
        var input = cut.Find("input");
        var typed = HandlerIds.Read(input, "oninput");
        var changed = HandlerIds.Read(input, "onchange");

        // Stands in for a background continuation rendering the field after the test has read its handler ids.
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, typed, cut.ComponentId, "Cedar Flats",
            new ChangeEventArgs { Value = "Cedar Flats" });
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, changed, cut.ComponentId, "Cedar Flats",
            new ChangeEventArgs { Value = "Cedar Flats" });

        Assert.Equal("Cedar Flats", chosen);
    }

    [Fact]
    public void FreeText_ShouldOfferTheTypedTextAndSayIt_WhenNothingMatches()
    {
        var announcer = Render<AnnouncerHost>();
        string? chosen = null;
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.FreeText, true)
            .Add(field => field.ValueChanged, (string? value) => chosen = value));

        cut.Find("input").Input("Bear Creek");
        var use = cut.Find("[data-part=use]");

        Assert.Equal(("option", "Use “Bear Creek”"), (use.GetAttribute("role"), use.TextContent));
        Assert.Equal("No matches. Use “Bear Creek”", announcer.Find("[role=status] p").TextContent);
        use.Click();
        Assert.Equal("Bear Creek", chosen);
    }

    [Fact]
    public void FreeText_ShouldOfferTheTypedText_WhenOnlyADisabledSuggestionOrNoneHasIt()
    {
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.FreeText, true)
            .Add(field => field.ItemDisabled, trail => trail == "Pine Bluff"));

        cut.Find("input").Input("pine");
        Assert.Equal("Use “pine”", cut.Find("[data-part=use]").TextContent);
        cut.Find("input").Input("pine bluff");
        Assert.Equal("Use “pine bluff”", cut.Find("[data-part=use]").TextContent);
        cut.Find("input").Input("pine hollow");

        Assert.Empty(cut.FindAll("[data-part=use]"));
    }

    [Fact]
    public void FreeText_ShouldOfferNoTypedTextOption_WhenCommittingItWouldTakeASuggestionOrKeepTheValue()
    {
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, ["Café Loop", "Bear Creek"]).Add(field => field.FreeText, true)
            .Add(field => field.Value, "Lone Pine"));

        cut.Find("input").Input("cafe loop");
        Assert.Empty(cut.FindAll("[data-part=use]"));
        cut.Find("input").Input("Lone Pine");

        Assert.Empty(cut.FindAll("[data-part=use]"));
    }

    [Fact]
    public void FreeText_ShouldOfferNoTypedTextOption_WhenTheTextIsntAValue()
    {
        var cut = Render<TbAutocomplete<double?>>(parameters => parameters.Add(field => field.Label, "Weight")
            .Add(field => field.Items, [5, 7.5]).Add(field => field.FreeText, true));

        cut.Find("input").Input("heavy");

        Assert.Empty(cut.FindAll("[data-part=use]"));
        Assert.Equal("No matches", cut.Find("[data-part=status]").TextContent.Trim());
    }

    [Fact]
    public void Input_ShouldSayNoMatchesOnce_WhenEachKeyOfFreeTextFindsNothing()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.FreeText, true));

        cut.Find("input").Input("Be");
        cut.Find("input").Input("Bea");

        Assert.Equal(["No matches. Use “Be”"],
            announcer.FindAll("[role=status] p").Select(spoken => spoken.TextContent));
    }

    [Fact]
    public void Input_ShouldSayTheOfferAgain_WhenASearchWithoutOneOrAMatchCameBetween()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = Render<TbAutocomplete<double?>>(parameters => parameters.Add(field => field.Label, "Weight")
            .Add(field => field.Items, [5, 7.5]).Add(field => field.FreeText, true));

        foreach (var text in new[] { "-", "-6", "-6.", "7", "-8" })
        {
            cut.Find("input").Input(text);
        }

        Assert.Equal(["Suggestions: 0", "No matches. Use “-6”", "Suggestions: 1", "No matches. Use “-8”"],
            announcer.FindAll("[role=status] p").Select(spoken => spoken.TextContent));
    }

    [Theory]
    [InlineData(200, new[] { "No matches. Use “Be”", "No matches. Use “Bea”" })]
    [InlineData(0, new[] { "No matches. Use “Be”" })]
    public async Task Search_ShouldSayTheOfferAgainOnlyAfterAPause_WhenNothingMatches(int delay, string[] said)
    {
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.FreeText, true).Add(field => field.DebounceDelay, TimeSpan.FromMilliseconds(delay))
            .Add(field => field.Search, (_, _) => Task.FromResult<IEnumerable<string?>>([])));
        var announcer = Services.GetRequiredService<FakeAnnouncer>();

        await cut.Find("input").InputAsync(new ChangeEventArgs { Value = "Be" });
        await cut.Find("input").InputAsync(new ChangeEventArgs { Value = "Bea" });

        Assert.Equal(said, announcer.Polite.Where(spoken => spoken.StartsWith("No matches", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task ChooseAsync_ShouldTakeTheTypedText_WhenGivenItsOwnOptionsName()
    {
        string? chosen = null;
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.FreeText, true)
            .Add(field => field.ValueChanged, (string? value) => chosen = value));
        var trail = cut.Tb().Autocomplete("Trail");

        await trail.TypeAsync("pine b");
        Assert.Throws<InvalidOperationException>(() => trail.Suggestion("Use “pine b”"));
        await trail.ChooseAsync("pine b", "Use “pine b”");

        Assert.Equal("pine b", chosen);
        Assert.Equal(["Pine Bluff"], trail.Suggestions);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void FreeText_ShouldTakeTheTypedTextWithoutOfferingIt_WhenItsOptionIsHiddenOrTheValueFollowsTyping(
        bool hidden, bool updateOnInput)
    {
        var announcer = Render<AnnouncerHost>();
        string? chosen = null;
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.FreeText, true)
            .Add(field => field.HideFreeTextOption, hidden).Add(field => field.UpdateOnInput, updateOnInput)
            .Add(field => field.ValueChanged, (string? value) => chosen = value));

        cut.Find("input").Input("Bear Creek");

        Assert.Empty(cut.FindAll("[data-part=use]"));
        Assert.Equal("Suggestions: 0", announcer.Find("[role=status] p").TextContent);
        cut.Find("input").Change("Bear Creek");
        Assert.Equal("Bear Creek", chosen);
    }

    [Fact]
    public void Input_ShouldUpdateTheValueAndLeaveTheTextAlone_WhenUpdateOnInput()
    {
        var changes = new List<double?>();
        var cut = Render<TbAutocomplete<double?>>(parameters => parameters.Add(field => field.Label, "Weight")
            .Add(field => field.Items, [5, 7.5]).Add(field => field.FreeText, true)
            .Add(field => field.UpdateOnInput, true));
        cut.Render(parameters => parameters.Add(field => field.ValueChanged, (double? value) =>
        {
            changes.Add(value);
            cut.Render(again => again.Add(field => field.Value, value));
        }));

        foreach (var text in new[] { "2", "2.", "2.x", "2.50", "" })
        {
            cut.Find("input").Input(text);
            Assert.Equal(text, cut.Find("input").GetAttribute("value"));
        }

        Assert.Equal([2, 2.5, null], changes);
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public async Task Input_ShouldKeepTheTextAsTyped_WhenUpdateOnInputAndTheAppTakesAnEarlierValueLate()
    {
        var saves = new Dictionary<string, TaskCompletionSource> { ["zz"] = new(), ["zzz"] = new() };
        var cut = Render<BindingParent>(parameters => parameters.Add(parent => parent.UpdateOnInput, true)
            .Add(parent => parent.Saving, value => saves[value!].Task));

        cut.Find("input").Input("zz");
        cut.Find("input").Input("zzz");
        await cut.InvokeAsync(saves["zz"].SetResult);
        await cut.WaitForAssertionAsync(() => Assert.Equal("zz", cut.Instance.Trail));
        Assert.Equal("zzz", cut.Find("input").GetAttribute("value"));
        await cut.InvokeAsync(saves["zzz"].SetResult);

        await cut.WaitForAssertionAsync(() => Assert.Equal("zzz", cut.Instance.Trail));
        Assert.Equal("zzz", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Input_ShouldBringTheChosenValueBack_WhenUpdateOnInputAndItsTextIsTypedBack()
    {
        var changes = new List<string?>();
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Value, "PH").Add(field => field.Items, ["PH", "ER"])
            .Add(field => field.ItemText, code => code == "PH" ? "Pine Hollow" : code!)
            .Add(field => field.FreeText, true).Add(field => field.UpdateOnInput, true)
            .Add(field => field.ValueChanged, (string? value) => changes.Add(value)));

        foreach (var text in new[] { "Pine Hollowx", "Pine Hollowxx", "Pine Hollow" })
        {
            cut.Find("input").Input(text);
        }

        Assert.Equal(["Pine Hollowx", "Pine Hollowxx", "PH"], changes);
    }

    [Fact]
    public void Change_ShouldShowTheValuesOwnText_WhenUpdateOnInputTookTheValueAlready()
    {
        var cut = Render<TbAutocomplete<double?>>(parameters => parameters.Add(field => field.Label, "Weight")
            .Add(field => field.Items, [5, 7.5]).Add(field => field.FreeText, true)
            .Add(field => field.UpdateOnInput, true));

        cut.Find("input").Input("2.50");
        cut.Find("input").Change("2.50");

        Assert.Equal("2.5", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Input_ShouldWaitForTheFieldToBeLeft_WhenUpdateOnInputIsSetWithoutFreeText()
    {
        var changes = new List<string?>();
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.UpdateOnInput, true)
            .Add(field => field.ValueChanged, (string? value) => changes.Add(value)));

        cut.Find("input").Input("pine bluff");
        Assert.Empty(changes);
        cut.Find("input").Change("pine bluff");

        Assert.Equal(["Pine Bluff"], changes);
    }

    [Fact]
    public void Change_ShouldChooseTheSuggestionTheTextMatches_WhenUpdateOnInputTookTheTextItself()
    {
        var changes = new List<string?>();
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, ["PH", "ER"]).Add(field => field.FreeText, true)
            .Add(field => field.ItemText, code => code == "PH" ? "Pine Hollow" : code!)
            .Add(field => field.UpdateOnInput, true)
            .Add(field => field.ValueChanged, (string? value) => changes.Add(value)));

        cut.Find("input").Input("Pine Hollow");
        cut.Find("input").Change("Pine Hollow");

        Assert.Equal(["Pine Hollow", "PH"], changes);
    }

    [Fact]
    public void Footer_ShouldShowWhatTheSearchFound_WhenNothingElseRendersIt()
    {
        var found = 0;
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Search, (text, _) =>
            {
                found = text.Length * 10;
                return Task.FromResult<IEnumerable<string?>>(Trails);
            })
            .Add(field => field.Footer, builder => builder.AddContent(0, $"{found} match")));

        cut.Find("input").Input("pin");
        Assert.Equal("30 match", cut.Find("[data-part=footer]").TextContent);
        cut.Find("input").Input("pine");

        Assert.Equal("40 match", cut.Find("[data-part=footer]").TextContent);
    }

    [Fact]
    public void Render_ShouldOfferNoTypedTextOption_WhenNotFreeText()
    {
        var cut = RenderTrails();

        cut.Find("input").Input("Bear Creek");

        Assert.Empty(cut.FindAll("[data-part=use]"));
        Assert.Equal("No matches", cut.Find("[data-part=status]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldLimitAndCountTheTypedText_WhenGivenAMaxLengthAndShowCount()
    {
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.MaxLength, 20).Add(field => field.ShowCount, true));

        cut.Find("input").Input("Pine");

        var input = cut.Find("input");
        var count = cut.Find("[data-part=count]");
        Assert.Equal(("20", count.Id), (input.GetAttribute("maxlength"), input.GetAttribute("data-count")));
        Assert.Contains(count.Id, input.GetAttribute("aria-describedby")!.Split(' '));
        Assert.Equal(("4 / 20", "4 of 20 characters"), (count.QuerySelector("[data-part=count-shown]")!.TextContent,
            count.QuerySelector("[data-part=count-said]")!.TextContent));
    }

    [Fact]
    public async Task CharactersLeft_ShouldBeSaidInTheLabelsWords_WhenTheScriptReportsAThreshold()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.MaxLength, 20).Add(field => field.ShowCount, true)
            .Add(field => field.Labels, new AutocompleteLabels { CharactersLeft = "{0} letters to go" }));

        await cut.Find("input").TriggerEventAsync("ontbcharactersleft", new CharactersLeftEventArgs { Left = 0 });

        Assert.Equal("0 letters to go", announcer.Find("[role=status] p").TextContent);
    }

    [Fact]
    public void Submit_ShouldBlockTheFormAndExplain_WhenAValueSetFromCodeIsLongerThanMaxLength()
    {
        var trip = new Trip { Trail = "Eagle Ridge" };
        var submitted = false;
        var cut = Render<EditForm>(parameters => parameters.Add(form => form.Model, trip)
            .Add(form => form.OnValidSubmit, () => submitted = true)
            .Add(form => form.ChildContent, (EditContext _) => builder =>
            {
                builder.OpenComponent<TbAutocomplete<string?>>(0);
                builder.AddAttribute(1, "Value", trip.Trail);
                builder.AddAttribute(2, "ValueExpression", (Expression<Func<string?>>)(() => trip.Trail));
                builder.AddAttribute(3, "Label", "Trail");
                builder.AddAttribute(4, "MaxLength", 5);
                builder.CloseComponent();
            }));

        cut.Find("form").Submit();

        Assert.False(submitted);
        Assert.Equal("Trail can be at most 5 characters.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldThrow_WhenMaxLengthIsBelowOne()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbAutocomplete<string>>(parameters =>
            parameters.Add(field => field.MaxLength, 0)));

        Assert.Equal("TbAutocomplete has a MaxLength of 0; it has to be at least 1.", error.Message);
    }

    private IRenderedComponent<TbAutocomplete<string?>> RenderTrails(string? value = null,
        Action<string?>? onChange = null, int? maxItems = null, int minCharacters = 0, bool clearable = false) =>
        Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, Trails).Add(field => field.Value, value)
            .Add(field => field.MaxItems, maxItems).Add(field => field.MinCharacters, minCharacters)
            .Add(field => field.Clearable, clearable)
            .Add(field => field.ValueChanged, (string? next) => onChange?.Invoke(next)));

    private sealed class Trip
    {
        public string? Trail { get; set; }
    }
}
