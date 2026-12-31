using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// bUnit draws the first hundred rows of a virtualized list, which is every row of these, so they check what each option
// says and what the server does for the options a browser's page wouldn't hold. ListBoxVirtualTests covers the rest in
// the browsers.
public class ListBoxVirtualizeTests : BunitContext
{
    private readonly List<IReadOnlyList<Trail>> _changes = [];

    public ListBoxVirtualizeTests() => this.AddTrailblazor();

    // Every tenth trail is closed, and the first half is in the north.
    private IRenderedComponent<TbMultiListBox<Trail>> RenderTrails(IReadOnlyList<Trail>? value = null,
        IEqualityComparer<Trail>? comparer = null) =>
        Render<TbMultiListBox<Trail>>(parameters => parameters.Add(list => list.Label, "Trails")
            .Add(list => list.Items, Enumerable.Range(1, 40).Select(id => new Trail(id)).ToList())
            .Add(list => list.ItemText, trail => $"Trail {trail.Id}")
            .Add(list => list.ItemKeywords, trail => trail.Id == 25 ? ["Skyline"] : [])
            .Add(list => list.ItemDisabled, trail => trail.Id % 10 == 0)
            .Add(list => list.ItemGroup, trail => trail.Id <= 20 ? "North" : "South")
            .Add(list => list.Virtualize, true).Add(list => list.Comparer, comparer)
            .Add(list => list.Value, value ?? []).Add(list => list.ValueChanged, _changes.Add));

    private ListBoxEvents Events() =>
        ((DotNetObjectReference<ListBoxEvents>)JSInterop.Invocations["attachListBox"].Single().Arguments[1]!).Value;

    private IEnumerable<int> Chosen => Assert.Single(_changes).Select(trail => trail.Id);

    [Fact]
    public void Render_ShouldGiveEachOptionItsPlaceAndGroup_WhenVirtualized()
    {
        var cut = RenderTrails();

        var option = cut.Find("[role=option][data-text='Trail 22']");
        Assert.Equal(("21", "22", "40"), (option.GetAttribute("data-index"), option.GetAttribute("aria-posinset"),
            option.GetAttribute("aria-setsize")));
        Assert.Equal("South", option.ParentElement!.GetAttribute("aria-label"));
        Assert.Equal(["North", "South"], cut.FindAll("[data-part=group-label]").Select(label => label.TextContent.Trim()));
        Assert.Equal("40", cut.Find("[role=listbox]").GetAttribute("data-count"));
    }

    [Fact]
    public void Render_ShouldGiveThePlaceOfTheFirstChosenOptionThatIsOn_WhenVirtualized()
    {
        var cut = RenderTrails([new(33), new(10), new(31)]);

        Assert.Equal("30", cut.Find("[role=listbox]").GetAttribute("data-chosen"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenAVirtualizedListHasOptionChildren()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => Render<TbListBox<int>>(parameters => parameters
            .Add(list => list.Label, "Trail").Add(list => list.Virtualize, true)
            .AddChildContent<TbOption<int>>(option => option.Add(each => each.Value, 1))));

        Assert.Equal("TbListBox with Virtualize takes its options as Items, not as TbOption children, which are always "
            + "drawn.", thrown.Message);
    }

    [Fact]
    public void Render_ShouldListEveryOption_WhenAVirtualizedListIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        Assert.Equal(40, RenderTrails().FindAll("select option").Count);
    }

    [Theory, InlineData("trail 1", 11, 10), InlineData("skyLINE", 1, 1), InlineData("fjord", 0, 0)]
    public async Task ChooseAll_ShouldTakeOnlyWhatTheFilterFindsAndIsOn_WhenVirtualized(string query, int found, int taken)
    {
        var cut = RenderTrails();

        await cut.InvokeAsync(() => Events().OnFilter(query));
        await cut.InvokeAsync(() => Events().OnChooseAll());

        Assert.Equal($"{found}", cut.Find("[role=listbox]").GetAttribute("data-count"));
        Assert.Equal(taken, _changes.SingleOrDefault()?.Count ?? 0);
    }

    [Theory, InlineData("Trail 8", "Trail 12"), InlineData("Trail 12", "Trail 8")]
    public async Task ChooseBetween_ShouldTakeWhatIsOnFromOneEndToTheOther_WhenVirtualized(string from, string to)
    {
        var cut = RenderTrails([new(9)]);

        await cut.InvokeAsync(() => Events().OnChooseBetween(IdOf(cut, from), IdOf(cut, to), false));

        Assert.Equal([9, 8, 11, 12], Chosen);
    }

    [Fact]
    public async Task ChooseBetween_ShouldTakeOnlyTheFarEnd_WhenAFilterHidesTheOther()
    {
        var cut = RenderTrails();
        var (from, to) = (IdOf(cut, "Trail 3"), IdOf(cut, "Trail 25"));
        await cut.InvokeAsync(() => Events().OnFilter("Trail 2"));

        await cut.InvokeAsync(() => Events().OnChooseBetween(from, to, true));

        Assert.Equal([25], Chosen);
    }

    [Fact]
    public async Task ChooseAll_ShouldLeaveOutWhatTheComparerSaysIsChosen_WhenVirtualized()
    {
        var cut = RenderTrails([new(1) { Name = "Loaded again" }],
            EqualityComparer<Trail>.Create((one, other) => one?.Id == other?.Id, trail => trail.Id));

        await cut.InvokeAsync(() => Events().OnChooseBetween(null, IdOf(cut, "Trail 1"), false));
        await cut.InvokeAsync(() => Events().OnChooseAll());

        Assert.Equal(36, Chosen.Count());
    }

    [Fact]
    public async Task Find_ShouldGiveThePlaceAmongTheOptionsShown_WhenVirtualized()
    {
        var cut = RenderTrails();

        await cut.InvokeAsync(() => Events().OnFilter("Trail 2"));

        // Trail 2, then 20 to 29, of which 20 is off.
        Assert.Equal((2, -1), (await cut.InvokeAsync(() => Events().OnFind(0, "trail 21")),
            await cut.InvokeAsync(() => Events().OnFind(0, "trail 20"))));
    }

    private static string IdOf(IRenderedComponent<TbMultiListBox<Trail>> cut, string text) =>
        cut.Find($"[role=option][data-text='{text}']").Id!;

    private sealed record Trail(int Id)
    {
        public string? Name { get; init; }
    }
}
