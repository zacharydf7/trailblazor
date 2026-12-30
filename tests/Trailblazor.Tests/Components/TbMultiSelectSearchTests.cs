using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbMultiSelectSearchTests : BunitContext
{
    private static readonly string[] Trails = ["Eagle Ridge", "Pine Hollow", "Ridge Loop", "Cedar Flats"];

    private readonly FakeTimeProvider _time = new();

    private IReadOnlyList<string> Chosen { get; set; } = [];

    public TbMultiSelectSearchTests()
    {
        Services.AddSingleton<TimeProvider>(_time);
        this.AddTrailblazor();
    }

    private static Task<IEnumerable<string>> Find(string text) =>
        Task.FromResult(Trails.Where(trail => trail.Contains(text, StringComparison.OrdinalIgnoreCase)));

    private IRenderedComponent<TbMultiSelect<string>> RenderSearch(
        Func<string, CancellationToken, Task<IEnumerable<string>>> search,
        Action<ComponentParameterCollectionBuilder<TbMultiSelect<string>>>? more = null, TimeSpan delay = default) =>
        Render<TbMultiSelect<string>>(parameters =>
        {
            parameters.Add(select => select.Label, "Trails").Add(select => select.Search, search)
                .Add(select => select.DebounceDelay, delay).Add(select => select.Value, Chosen)
                .Add(select => select.ValueChanged, (IReadOnlyList<string> chosen) => Chosen = chosen);
            more?.Invoke(parameters);
        });

    private static IEnumerable<string> OptionTexts(IRenderedComponent<TbMultiSelect<string>> cut) =>
        cut.FindAll("[role=listbox] [data-part=option]").Select(option => option.TextContent.Trim());

    [Fact]
    public async Task Search_ShouldRunForTheTypedTextAndLeaveTheWaitToTheBrowser_WhenTheUserTypes()
    {
        var searched = new List<string>();
        var cut = RenderSearch((text, _) =>
        {
            searched.Add(text);
            return Find(text);
        }, delay: TimeSpan.FromMinutes(1));

        await cut.Tb().Select("Trails").SearchAsync("ridge");

        Assert.Equal(["", "ridge"], searched);
        Assert.Equal(["Eagle Ridge", "Ridge Loop"], OptionTexts(cut));
        Assert.Equal("60000", cut.Find("[data-part=filter]").GetAttribute("data-input-delay"));
        Assert.Equal("ridge", cut.Find("[role=listbox]").GetAttribute("data-results-for"));
        Assert.True(cut.Find("[role=listbox]").HasAttribute("data-search"));
    }

    [Fact]
    public async Task Search_ShouldLeaveTheFilterBoxUndelayed_WhenTheDelayIsZero()
    {
        var cut = RenderSearch((text, _) => Find(text));

        await cut.Tb().Select("Trails").OpenAsync();

        Assert.False(cut.Find("[data-part=filter]").HasAttribute("data-input-delay"));
        Assert.Equal("dialog", cut.Find("[role=combobox]").GetAttribute("aria-haspopup"));
    }

    [Fact]
    public async Task Search_ShouldCancelTheRunningSearchAndDropItsResults_WhenTheUserTypesAgain()
    {
        var first = new TaskCompletionSource<IEnumerable<string>>();
        var tokens = new List<CancellationToken>();
        var cut = RenderSearch((text, token) =>
        {
            tokens.Add(token);
            return text == "p" ? first.Task : Find(text);
        });
        var select = cut.Tb().Select("Trails");
        await select.OpenAsync();
        var filter = cut.Find("[data-part=filter]");

        var stale = filter.InputAsync(new ChangeEventArgs { Value = "p" });
        await select.SearchAsync("ridge");
        await cut.InvokeAsync(() => first.SetResult(["Pine Hollow"]));
        await stale;

        Assert.True(tokens[1].IsCancellationRequested);
        Assert.Equal(["Eagle Ridge", "Ridge Loop"], OptionTexts(cut));
        Assert.Equal("ridge", cut.Find("[role=listbox]").GetAttribute("data-results-for"));
    }

    [Fact]
    public async Task Search_ShouldSaySearchingOnce_WhenItTakesLongerThanHalfASecond()
    {
        var found = new TaskCompletionSource<IEnumerable<string>>();
        var cut = RenderSearch((text, _) => text == "" ? Find(text) : found.Task);
        var announcer = Services.GetRequiredService<FakeAnnouncer>();
        await cut.Tb().Select("Trails").OpenAsync();

        var typing = cut.Find("[data-part=filter]").InputAsync(new ChangeEventArgs { Value = "pine" });
        _time.Advance(TimeSpan.FromMilliseconds(499));
        Assert.DoesNotContain("Searching…", announcer.Polite);
        Assert.Equal("true", cut.Find("[role=listbox]").GetAttribute("aria-busy"));
        _time.Advance(TimeSpan.FromMilliseconds(1));
        cut.WaitForAssertion(() => Assert.Single(announcer.Polite, "Searching…"));
        found.SetResult(["Pine Hollow"]);
        await typing;

        cut.WaitForAssertion(() => Assert.Equal("Results: 1", announcer.Polite[^1]));
        Assert.False(cut.Find("[role=listbox]").HasAttribute("aria-busy"));
    }

    [Fact]
    public async Task Search_ShouldShowAndSayItFailedAndRaiseOnSearchFailed_WhenTheSearchThrows()
    {
        Exception? failure = null;
        var cut = RenderSearch((text, _) => text == "pi"
                ? Task.FromException<IEnumerable<string>>(new HttpRequestException("Down")) : Find(text),
            parameters => parameters.Add(select => select.OnSearchFailed, (Exception error) => failure = error));
        var announcer = Services.GetRequiredService<FakeAnnouncer>();
        var select = cut.Tb().Select("Trails");

        await select.SearchAsync("pi");

        Assert.Equal("Down", failure?.Message);
        Assert.Equal("Couldn't load suggestions.", cut.Find("[data-part=status]").TextContent.Trim());
        Assert.Equal("Couldn't load suggestions.", announcer.Polite[^1]);
        await select.SearchAsync("pine");
        Assert.Equal(["Pine Hollow"], OptionTexts(cut));
    }

    [Fact]
    public async Task Search_ShouldAskForMoreTypingWithoutSearching_WhenTheTextIsShorterThanMinCharacters()
    {
        var searched = new List<string>();
        var cut = RenderSearch((text, _) =>
        {
            searched.Add(text);
            return Find(text);
        }, parameters => parameters.Add(select => select.MinCharacters, 2));

        await cut.Tb().Select("Trails").SearchAsync("p");

        Assert.Empty(searched);
        Assert.Equal("Type to search", cut.Find("[data-part=status]").TextContent.Trim());
        Assert.Empty(OptionTexts(cut));
    }

    [Fact]
    public async Task Search_ShouldSayNothingMatched_WhenItFindsNothing()
    {
        var cut = RenderSearch((text, _) => Find(text));
        var announcer = Services.GetRequiredService<FakeAnnouncer>();

        await cut.Tb().Select("Trails").SearchAsync("zzz");

        Assert.Equal("No matches", cut.Find("[data-part=status]").TextContent.Trim());
        Assert.Equal("No matches", announcer.Polite[^1]);
    }

    [Fact]
    public async Task Search_ShouldKeepChosenValuesInTheFieldInTheOrderChosen_WhenALaterSearchLeavesThemOut()
    {
        var cut = RenderSearch((text, _) => Find(text), parameters => parameters.Add(select => select.Chips, true));
        var select = cut.Tb().Select("Trails");
        await select.SearchAsync("ridge");
        await select.ChooseAsync("Ridge Loop", "Eagle Ridge");
        await select.SearchAsync("pine");
        await select.ChooseAsync("Pine Hollow");

        await select.SearchAsync("cedar");

        Assert.Equal(["Ridge Loop", "Eagle Ridge", "Pine Hollow"], Chosen);
        Assert.Equal("Ridge Loop, Eagle Ridge, Pine Hollow", select.Text);
        Assert.Equal(["Cedar Flats"], OptionTexts(cut));
    }

    [Fact]
    public async Task Chip_ShouldTakeOutItsValue_WhenItIsRemovedWhileTheSearchLeavesItOut()
    {
        Chosen = ["Eagle Ridge", "Cedar Flats"];
        var cut = RenderSearch((text, _) => Find(text), parameters => parameters.Add(select => select.Chips, true));
        var select = cut.Tb().Select("Trails");
        await select.SearchAsync("pine");
        var toggle = (DotNetObjectReference<SelectToggle>)JSInterop.Invocations["createSelect"]
            .Single().Arguments[2]!;
        var chip = cut.FindAll("[data-part=chip]")[0];

        await cut.InvokeAsync(() => toggle.Value.OnRemoveChip(chip.GetAttribute("data-option")!, "Eagle Ridge"));

        Assert.Equal(["Cedar Flats"], Chosen);
    }

    [Fact]
    public async Task Chip_ShouldTakeOutTheValueItNamed_WhenTwoRemovalsArriveBeforeTheFieldRendersAgain()
    {
        Chosen = ["Eagle Ridge", "Ridge Loop", "Cedar Flats"];
        var cut = RenderSearch((text, _) => Find(text), parameters => parameters.Add(select => select.Chips, true));
        await cut.Tb().Select("Trails").SearchAsync("pine");
        var toggle = (DotNetObjectReference<SelectToggle>)JSInterop.Invocations["createSelect"]
            .Single().Arguments[2]!;
        var chips = cut.FindAll("[data-part=chip]").Select(chip => chip.GetAttribute("data-option")!).ToList();

        await cut.InvokeAsync(async () =>
        {
            await toggle.Value.OnRemoveChip(chips[0], "Eagle Ridge");
            await toggle.Value.OnRemoveChip(chips[1], "Ridge Loop");
        });

        Assert.Equal(["Cedar Flats"], Chosen);
    }

    [Fact]
    public void Open_ShouldSearchAndThenDropTheTypedSearch_WhenTheParentOpensAndClosesTheList()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/select.js");
        var handle = module.SetupModule("createSelect", _ => true);
        handle.Setup<bool>("setOpen", call => call.Arguments[0] is true).SetResult(true);
        handle.Mode = JSRuntimeMode.Loose;
        var searched = new List<string>();
        var cut = RenderSearch((text, _) =>
        {
            searched.Add(text);
            return Find(text);
        });

        cut.Render(parameters => parameters.Add(select => select.Open, true));
        cut.WaitForAssertion(() => Assert.Equal(4, OptionTexts(cut).Count()));
        cut.Find("[data-part=filter]").Input("pine");
        Assert.Equal(["Pine Hollow"], OptionTexts(cut));
        cut.Render(parameters => parameters.Add(select => select.Open, false));

        cut.WaitForAssertion(() => Assert.Empty(OptionTexts(cut)));
        Assert.Null(cut.Find("[role=listbox]").GetAttribute("data-results-for"));
        cut.Render(parameters => parameters.Add(select => select.Open, true));
        cut.WaitForAssertion(() => Assert.Equal(["", "pine", ""], searched));
    }

    [Fact]
    public void Open_ShouldDropTheOfferToAdd_WhenTheParentClosesTheList()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/select.js");
        var handle = module.SetupModule("createSelect", _ => true);
        handle.Setup<bool>("setOpen", call => call.Arguments[0] is true).SetResult(true);
        handle.Mode = JSRuntimeMode.Loose;
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Label, "Tags")
            .Add(select => select.Items, ["Hiking"]).Add(select => select.NewItem, text => text)
            .Add(select => select.Open, true));
        cut.Find("[data-part=filter]").Input("Kayaking");
        Assert.Single(cut.FindAll("[data-part=add]"));

        cut.Render(parameters => parameters.Add(select => select.Open, false));

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-part=add]")));
        Assert.Equal("", cut.Find("[role=listbox]").GetAttribute("data-results-for"));
    }

    [Fact]
    public void Search_ShouldAttachTheScriptAgainToTheNewList_WhenItComesLater()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/select.js");
        module.SetupModule("createSelect", _ => true).Mode = JSRuntimeMode.Loose;
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Label, "Trails")
            .Add(select => select.NewItem, text => text));
        Assert.Single(cut.FindAll("[data-part=result-count]"));

        cut.Render(parameters => parameters.Add(select => select.Search, (text, _) => Find(text)));

        Assert.Equal(2, module.Invocations["createSelect"].Count);
        Assert.Empty(cut.FindAll("[data-part=result-count]"));
    }

    [Fact]
    public async Task Search_ShouldSearchForTheEmptyTextOnceAndDropTheTypedSearch_WhenTheListOpensAndCloses()
    {
        var searched = new List<string>();
        var cut = RenderSearch((text, _) =>
        {
            searched.Add(text);
            return Find(text);
        });
        var select = cut.Tb().Select("Trails");
        await select.OpenAsync();
        await select.CloseAsync();
        await select.OpenAsync();
        Assert.Equal([""], searched);
        await select.SearchAsync("pine");

        await select.CloseAsync();
        await select.OpenAsync();

        Assert.Equal(["", "pine", ""], searched);
        Assert.Equal(4, OptionTexts(cut).Count());
    }

    [Fact]
    public async Task SelectAll_ShouldBeLeftOut_WhenTheOptionsComeFromASearch()
    {
        var cut = RenderSearch((text, _) => Find(text), parameters => parameters.Add(select => select.SelectAll, true));

        await cut.Tb().Select("Trails").OpenAsync();

        Assert.Empty(cut.FindAll("[data-part=select-all]"));
    }

    [Fact]
    public void Render_ShouldListOnlyTheChosenValues_WhenASearchingSelectIsRenderedStatically()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        Chosen = ["Eagle Ridge"];

        var cut = RenderSearch((text, _) => Find(text));

        var option = cut.Find("option");
        Assert.Equal(("Eagle Ridge", "Eagle Ridge", true),
            (option.GetAttribute("value"), option.TextContent, option.HasAttribute("selected")));
        Assert.Single(cut.FindAll("option"));
    }

    [Fact]
    public async Task NewItem_ShouldAddTheValueItMakesAndSayIt_WhenTheAddOptionIsChosenAfterASearch()
    {
        var made = new List<string>();
        var cut = RenderSearch((text, _) => Find(text), parameters => parameters.Add(select => select.Chips, true)
            .Add(select => select.NewItem, text =>
            {
                made.Add(text);
                return $"{text} (new)";
            }));
        var announcer = Services.GetRequiredService<FakeAnnouncer>();
        var select = cut.Tb().Select("Trails");

        await select.SearchAsync(" Bear Creek ");
        var add = cut.Find("[data-part=add]");
        Assert.Equal(("option", "Add “Bear Creek”"), (add.GetAttribute("role"), add.TextContent.Trim()));
        Assert.Empty(cut.FindAll("[data-part=status]"));
        await select.AddAsync(" Bear Creek ");

        Assert.Equal(["Bear Creek"], made);
        Assert.Equal(["Bear Creek (new)"], Chosen);
        Assert.Equal("Bear Creek (new)", select.Text);
        Assert.Contains("Bear Creek (new) added", announcer.Polite);
        Assert.False(select.IsOpen);
    }

    [Fact]
    public async Task NewItem_ShouldNotOffer_WhenAResultHasTheTypedTextIgnoringCase()
    {
        var cut = RenderSearch((text, _) => Find(text), parameters => parameters.Add(select => select.NewItem,
            text => text));

        await cut.Tb().Select("Trails").SearchAsync("pine hollow");

        Assert.Empty(cut.FindAll("[data-part=add]"));
    }

    [Fact]
    public async Task NewItem_ShouldWaitForTheSearch_WhenItIsStillRunning()
    {
        var found = new TaskCompletionSource<IEnumerable<string>>();
        var cut = RenderSearch((text, _) => text == "" ? Find(text) : found.Task,
            parameters => parameters.Add(select => select.NewItem, text => text));
        await cut.Tb().Select("Trails").OpenAsync();

        var typing = cut.Find("[data-part=filter]").InputAsync(new ChangeEventArgs { Value = "Bear" });

        Assert.Empty(cut.FindAll("[data-part=add]"));
        found.SetResult([]);
        await typing;
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-part=add]")));
    }

    [Fact]
    public async Task NewItem_ShouldOfferTheTypedTextBesideTheItems_WhenThereIsNoSearch()
    {
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Label, "Tags")
            .Add(select => select.Items, ["Hiking", "Camping"]).Add(select => select.Value, Chosen)
            .Add(select => select.ValueChanged, (IReadOnlyList<string> chosen) => Chosen = chosen)
            .Add(select => select.NewItem, text => text.ToLowerInvariant()));
        var select = cut.Tb().Select("Tags");

        await select.SearchAsync("hiking");
        Assert.Empty(cut.FindAll("[data-part=add]"));
        Assert.Equal("hiking", cut.Find("[role=listbox]").GetAttribute("data-results-for"));
        Assert.Null(cut.Find("[data-part=filter]").GetAttribute("data-input-delay"));
        await select.AddAsync("Kayaking");

        Assert.Equal(["kayaking"], Chosen);
        Assert.Equal("kayaking", select.Text);
        Assert.Equal(["Hiking", "Camping"], select.Options);
    }

    [Fact]
    public async Task NewItem_ShouldAddNothingButAnswerTheChoice_WhenItReturnsNull()
    {
        var changes = 0;
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Label, "Tags")
            .Add(select => select.Items, ["Hiking"]).Add(select => select.Value, ["Hiking"])
            .Add(select => select.ValueChanged, (IReadOnlyList<string> _) => changes++)
            .Add(select => select.NewItem, _ => null));

        await cut.Tb().Select("Tags").AddAsync("Kayaking");

        Assert.Equal(0, changes);
        Assert.Equal("Hiking", cut.Tb().Select("Tags").Text);
    }

    [Fact]
    public async Task NewItem_ShouldDisableTheAddOption_WhenMaxSelectedIsReached()
    {
        Chosen = ["Hiking"];
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Label, "Tags")
            .Add(select => select.Items, ["Hiking"]).Add(select => select.Value, Chosen)
            .Add(select => select.ValueChanged, (IReadOnlyList<string> chosen) => Chosen = chosen)
            .Add(select => select.MaxSelected, 1).Add(select => select.NewItem, text => text));
        var select = cut.Tb().Select("Tags");

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => select.AddAsync("Kayaking"));

        Assert.Equal("The option that adds \"Kayaking\" is disabled.", refused.Message);
        Assert.Equal("true", cut.Find("[data-part=add]").GetAttribute("aria-disabled"));
        await cut.Find("[data-part=add]").ClickAsync(new());
        Assert.Equal(["Hiking"], Chosen);
    }

    [Fact]
    public async Task NewItem_ShouldSayTheOfferToAddWithNoMatches_WhenASearchFindsNothing()
    {
        var cut = RenderSearch((text, _) => Find(text), parameters => parameters.Add(select => select.NewItem,
            text => text));
        var announcer = Services.GetRequiredService<FakeAnnouncer>();
        var select = cut.Tb().Select("Trails");

        await select.SearchAsync("bea");
        await select.SearchAsync("bear");

        Assert.Equal(["No matches. Add “bea”", "No matches. Add “bear”"],
            announcer.Polite.Where(said => said.StartsWith("No matches", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task NewItem_ShouldSayTheOfferToAddOnce_WhenTextTypedWithoutASearchFirstMatchesNothing()
    {
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Label, "Tags")
            .Add(select => select.Items, ["Hiking"]).Add(select => select.NewItem, text => text));
        var announcer = Services.GetRequiredService<FakeAnnouncer>();
        var select = cut.Tb().Select("Tags");

        await select.SearchAsync("hi");
        await select.SearchAsync("hix");
        await select.SearchAsync("hixy");

        Assert.Equal(["No matches. Add “hix”"],
            announcer.Polite.Where(said => said.StartsWith("No matches", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task NewItem_ShouldNotSayNoMatches_WhenTheTypedTextIsInAKeyword()
    {
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Label, "Tags")
            .Add(select => select.Items, ["Hiking"]).Add(select => select.ItemKeywords, _ => ["walk"])
            .Add(select => select.NewItem, text => text));
        var select = cut.Tb().Select("Tags");

        await select.SearchAsync("walk");

        Assert.Equal(["Hiking", "Add “walk”"], select.Options);
        Assert.DoesNotContain(Services.GetRequiredService<FakeAnnouncer>().Polite,
            said => said.StartsWith("No matches", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NewItem_ShouldAddTheTypedText_WhenItReachedTheServerBeforeTheListSaidItOpened()
    {
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Label, "Tags")
            .Add(select => select.Items, ["Hiking"]).Add(select => select.Value, Chosen)
            .Add(select => select.ValueChanged, (IReadOnlyList<string> chosen) => Chosen = chosen)
            .Add(select => select.NewItem, text => text));
        var toggle = (DotNetObjectReference<SelectToggle>)JSInterop.Invocations["createSelect"].Single().Arguments[2]!;

        // A letter typed on the closed select sends its input before the browser reports the list open.
        await cut.Find("[data-part=filter]").InputAsync(new ChangeEventArgs { Value = "k" });
        await cut.InvokeAsync(() => toggle.Value.OnToggle(true));
        await cut.Find("[data-part=add]").ClickAsync(new());

        Assert.Equal(["k"], Chosen);
    }

    [Fact]
    public async Task NewItem_ShouldSayNoMatches_WhenTextWithoutASearchNamesOnlyAChosenValue()
    {
        Chosen = ["Kayaking"];
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Label, "Tags")
            .Add(select => select.Items, ["Hiking"]).Add(select => select.Value, Chosen)
            .Add(select => select.NewItem, text => text));
        var announcer = Services.GetRequiredService<FakeAnnouncer>();

        await cut.Tb().Select("Tags").SearchAsync("kayaking");

        Assert.Empty(cut.FindAll("[data-part=add]"));
        Assert.Equal("No matches", cut.Find("[data-part=status]").TextContent.Trim());
        Assert.Equal("No matches", announcer.Polite[^1]);
    }

    [Fact]
    public async Task NewItem_ShouldNotOffer_WhenTheSearchFailed()
    {
        var cut = RenderSearch((text, _) => text == "" ? Find(text)
                : Task.FromException<IEnumerable<string>>(new HttpRequestException("Down")),
            parameters => parameters.Add(select => select.NewItem, text => text));

        await cut.Tb().Select("Trails").SearchAsync("bear");

        Assert.Empty(cut.FindAll("[data-part=add]"));
        Assert.Equal("Couldn't load suggestions.", cut.Find("[data-part=status]").TextContent.Trim());
    }

    [Fact]
    public async Task NewItem_ShouldNotOffer_WhenAChosenValueOutsideTheResultsHasTheTypedText()
    {
        Chosen = ["Bear Creek"];
        var cut = RenderSearch((text, _) => Find(text), parameters => parameters.Add(select => select.NewItem,
            text => text));

        await cut.Tb().Select("Trails").SearchAsync("bear creek");

        Assert.Empty(OptionTexts(cut));
        Assert.Empty(cut.FindAll("[data-part=add]"));
    }

    [Fact]
    public async Task MaxSelected_ShouldDisableTheResultsNotChosen_WhenTheLimitIsReachedFromASearch()
    {
        var cut = RenderSearch((text, _) => Find(text), parameters => parameters.Add(select => select.MaxSelected, 1));
        var select = cut.Tb().Select("Trails");
        await select.SearchAsync("ridge");
        await select.ChooseAsync("Ridge Loop");

        await select.SearchAsync("e");

        Assert.Equal(["true", "true", null, "true"], cut.FindAll("[role=listbox] [data-part=option]")
            .Select(option => option.GetAttribute("aria-disabled")));
        Assert.False(select.Option("Ridge Loop").Disabled);
    }

    [Fact]
    public async Task MaxShown_ShouldNameTheValuesChosenFirst_WhenTheyComeFromSearches()
    {
        var cut = RenderSearch((text, _) => Find(text), parameters => parameters.Add(select => select.MaxShown, 1));
        var select = cut.Tb().Select("Trails");
        await select.SearchAsync("pine");
        await select.ChooseAsync("Pine Hollow");

        await select.SearchAsync("ridge");
        await select.ChooseAsync("Eagle Ridge");

        Assert.Equal("Pine Hollow, 1 more", select.Text);
    }

    [Fact]
    public async Task Search_ShouldSayTheCountOnlyWhenItChanges_WhenTheUserSearchesAgain()
    {
        var cut = RenderSearch((text, _) => Find(text));
        var announcer = Services.GetRequiredService<FakeAnnouncer>();
        var select = cut.Tb().Select("Trails");

        await select.SearchAsync("ridge");
        await select.SearchAsync("ridg");
        await select.SearchAsync("pine");

        Assert.Equal(["Results: 4", "Results: 2", "Results: 1"],
            announcer.Polite.Where(said => said.StartsWith("Results", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task SearchAsync_ShouldLeaveOutSelectAll_WhenAFilterableMultiSelectIsFiltered()
    {
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Label, "Tags")
            .Add(select => select.Items, ["Hiking", "Biking", "Camping"]).Add(select => select.Filterable, true)
            .Add(select => select.SelectAll, true));
        var select = cut.Tb().Select("Tags");

        await select.SearchAsync("a");

        Assert.Equal(["Camping"], select.Options);
    }

    [Fact]
    public async Task SearchAsync_ShouldThrow_WhenTheSelectHasNoBox()
    {
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Label, "Tags")
            .Add(select => select.Items, ["Hiking"]));

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Select("Tags").SearchAsync("hik"));

        Assert.Contains("has no box to type in", refused.Message);
    }
}
