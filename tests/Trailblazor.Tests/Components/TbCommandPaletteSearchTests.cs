using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbCommandPaletteSearchTests : BunitContext
{
    private static readonly Entry[] Commands =
        [new("New order", "Actions"), new("Orders", "Pages"), new("Settings", "Pages")];

    private readonly FakeTimeProvider _time = new();
    private readonly List<string> _searched = [];
    private readonly List<Entry> _chosen = [];

    public TbCommandPaletteSearchTests()
    {
        Services.AddSingleton<TimeProvider>(_time);
        this.AddTrailblazor();
    }

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    [Fact]
    public async Task Search_ShouldAddItsResultsAfterTheMatchingItemsAsGiven_WhenTheUserTypes()
    {
        Entry[] found = [new("Ada Brooks", "Customers"), new("Archive", "Pages"), new("Order 12", "Customers")];
        var cut = RenderPalette((_, _) => Task.FromResult<IEnumerable<Entry>>(found));

        await cut.Tb().CommandPalette().SearchAsync("ord");

        Assert.Equal(["Pages: Orders, Archive", "Actions: New order", "Customers: Ada Brooks, Order 12"],
            cut.FindAll("[role=group]").Select(group => $"{group.QuerySelector("[data-part=group-heading]")!.TextContent
                .Trim()}: {string.Join(", ", group.QuerySelectorAll("[data-part=label]").Select(name => name.TextContent))}"));
        Assert.Equal("Ord", cut.FindAll("mark")[^1].TextContent);
        Assert.Equal(["Results: 5"], Announcer.Polite);
        Assert.Empty(cut.FindAll("[data-part=status]"));
    }

    [Fact]
    public async Task Search_ShouldRunOnceTypingPausesWithTheItemsFilteredMeanwhile_WhenGivenADelay()
    {
        var cut = RenderPalette((text, _) => Found($"{text} form", "Files"), TimeSpan.FromMilliseconds(200));
        var palette = cut.Tb().CommandPalette();

        var first = palette.SearchAsync("or");
        _time.Advance(TimeSpan.FromMilliseconds(199));
        var second = palette.SearchAsync("ord");
        _time.Advance(TimeSpan.FromMilliseconds(199));
        Assert.Equal(["Orders", "New order"], palette.Results);
        Assert.Equal("Searching…", cut.Find("[data-part=status]").TextContent);
        Assert.Equal("true", cut.Find("[role=listbox]").GetAttribute("aria-busy"));
        Assert.Empty(_searched);
        _time.Advance(TimeSpan.FromMilliseconds(1));
        await Task.WhenAll(first, second);

        Assert.Equal(["ord"], _searched);
        Assert.Equal(["Orders", "New order", "ord form"], palette.Results);
        Assert.False(cut.Find("[role=listbox]").HasAttribute("aria-busy"));
    }

    [Fact]
    public async Task Search_ShouldDropTheOneBeforeAndKeepItsEarlierResults_WhenMoreIsTyped()
    {
        TaskCompletionSource<IEnumerable<Entry>> slow = new();
        List<CancellationToken> tokens = [];
        var cut = RenderPalette((text, token) =>
        {
            tokens.Add(token);
            return text == "ada" ? slow.Task : Found($"{text} result", "Customers");
        });
        var palette = cut.Tb().CommandPalette();
        await palette.SearchAsync("ad");

        var stale = palette.SearchAsync("ada");
        var meanwhile = palette.Results;
        await palette.SearchAsync("adam");
        await cut.InvokeAsync(() => slow.SetResult([new("Ada Brooks", "Customers")]));
        await stale;

        Assert.Equal(["ad result"], meanwhile);
        Assert.True(tokens[1].IsCancellationRequested);
        Assert.Equal(["adam result"], palette.Results);
    }

    [Fact]
    public async Task Search_ShouldSayItFailedUnderTheMatchingItemsAndRaiseOnSearchFailed_WhenItThrows()
    {
        Exception? failure = null;
        var cut = RenderPalette((text, _) => text == "orde"
                ? Task.FromException<IEnumerable<Entry>>(new HttpRequestException("Down"))
                : Found("Ada Brooks", "Customers"),
            more: parameters => parameters.Add(palette => palette.OnSearchFailed, (Exception error) => failure = error));
        var palette = cut.Tb().CommandPalette();
        await palette.SearchAsync("ord");

        await palette.SearchAsync("orde");

        Assert.Equal("Down", failure?.Message);
        Assert.Equal(["Orders", "New order"], palette.Results);
        Assert.Equal("Couldn't load search results.", cut.Find("[data-part=status]").TextContent);
        Assert.Equal("Couldn't load search results.", Announcer.Polite[^1]);
        await palette.SearchAsync("order");
        Assert.Equal(["Orders", "New order", "Ada Brooks"], palette.Results);
        Assert.Equal("Results: 3", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task Search_ShouldSaySearching_WhenItTakesLongerThanHalfASecond()
    {
        TaskCompletionSource<IEnumerable<Entry>> found = new();
        var cut = RenderPalette((_, _) => found.Task);

        var typing = cut.Tb().CommandPalette().SearchAsync("ada");
        _time.Advance(TimeSpan.FromMilliseconds(500));

        cut.WaitForAssertion(() => Assert.Equal(["Searching…"], Announcer.Polite));
        found.SetResult([]);
        await typing;
        Assert.Equal("No matching commands", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task Search_ShouldStopAndShowEveryCommand_WhenTheTextIsClearedMeanwhile()
    {
        TaskCompletionSource<IEnumerable<Entry>> slow = new();
        CancellationToken given = default;
        var cut = RenderPalette((_, token) =>
        {
            given = token;
            return slow.Task;
        });
        var palette = cut.Tb().CommandPalette();
        var typing = palette.SearchAsync("ada");
        _time.Advance(TimeSpan.FromMilliseconds(500));
        cut.WaitForAssertion(() => Assert.Equal(["Searching…"], Announcer.Polite));

        await palette.SearchAsync(" ");
        await cut.InvokeAsync(() => slow.SetResult([new("Ada Brooks", "Customers")]));
        await typing;

        Assert.True(given.IsCancellationRequested);
        Assert.Equal(["ada"], _searched);
        Assert.Equal(["New order", "Orders", "Settings"], palette.Results);
        Assert.Equal("Results: 3", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task Search_ShouldReadOutItsCountAgain_WhenTheTextWasClearedOrThePaletteClosedSince()
    {
        var cut = RenderPalette((_, _) => Found("Ada Brooks", "Customers"));
        var palette = cut.Tb().CommandPalette();
        await palette.SearchAsync("ada");
        await palette.SearchAsync("");

        await palette.SearchAsync("adam");
        Assert.Equal(["Results: 1", "Results: 3", "Results: 1"], Announcer.Polite);
        cut.Render(parameters => parameters.Add(component => component.Open, false));
        cut.Render(parameters => parameters.Add(component => component.Open, true));
        await palette.SearchAsync("ada");

        Assert.Equal(["Results: 1", "Results: 3", "Results: 1", "Results: 1"], Announcer.Polite);
    }

    [Fact]
    public async Task Search_ShouldNotShowAsRunning_WhenTheAppGivesItAfterTheUserTyped()
    {
        var cut = Render<TbCommandPalette<Entry>>(parameters => parameters
            .Add(palette => palette.Items, Commands).Add(palette => palette.Open, true)
            .Add(palette => palette.ItemText, entry => entry.Name));
        await cut.Tb().CommandPalette().SearchAsync("ord");

        cut.Render(parameters => parameters.Add(palette => palette.Search, (_, _) => Found("Ada", "Customers")));

        Assert.False(cut.Find("[role=listbox]").HasAttribute("aria-busy"));
        Assert.Empty(cut.FindAll("[data-part=status]"));
    }

    [Fact]
    public async Task Search_ShouldBeCanceledAndForgotten_WhenACommandIsChosenMeanwhile()
    {
        TaskCompletionSource<IEnumerable<Entry>> slow = new();
        CancellationToken given = default;
        var cut = RenderPalette((_, token) =>
        {
            given = token;
            return _searched.Count == 1 ? Found("Order 12", "Customers") : slow.Task;
        });
        await cut.Tb().CommandPalette().SearchAsync("or");
        var typing = cut.Tb().CommandPalette().SearchAsync("ord");

        await cut.Tb().CommandPalette().ChooseAsync("Orders");
        slow.SetResult([new("Ada Brooks", "Customers")]);
        await typing;
        cut.Render(parameters => parameters.Add(palette => palette.Open, false));
        cut.Render(parameters => parameters.Add(palette => palette.Open, true));

        Assert.True(given.IsCancellationRequested);
        Assert.Equal(["Orders"], _chosen.Select(entry => entry.Name));
        Assert.Equal(["New order", "Orders", "Settings"], cut.Tb().CommandPalette().Results);
    }

    private static Task<IEnumerable<Entry>> Found(string name, string group) =>
        Task.FromResult<IEnumerable<Entry>>([new(name, group)]);

    private IRenderedComponent<TbCommandPalette<Entry>> RenderPalette(
        Func<string, CancellationToken, Task<IEnumerable<Entry>>> search, TimeSpan delay = default,
        Action<ComponentParameterCollectionBuilder<TbCommandPalette<Entry>>>? more = null) =>
        Render<TbCommandPalette<Entry>>(parameters =>
        {
            parameters.Add(palette => palette.Items, Commands).Add(palette => palette.Open, true)
                .Add(palette => palette.ItemText, entry => entry.Name)
                .Add(palette => palette.ItemGroup, entry => entry.Group)
                .Add(palette => palette.DebounceDelay, delay)
                .Add(palette => palette.OnChoose, (Entry entry) => _chosen.Add(entry))
                .Add(palette => palette.Search, (text, token) =>
                {
                    _searched.Add(text);
                    return search(text, token);
                });
            more?.Invoke(parameters);
        });

    private sealed record Entry(string Name, string Group);
}
