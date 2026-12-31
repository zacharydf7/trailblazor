using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Time.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbTransferListTests : BunitContext
{
    public TbTransferListTests()
    {
        this.AddTrailblazor();
    }

    public sealed record Hiker(int Id, string Name);

    private static readonly Hiker[] Hikers = [new(1, "Avery"), new(2, "Blake"), new(3, "Casey"), new(4, "Devon")];

    private List<IReadOnlyList<Hiker>> Changes { get; } = [];

    private IRenderedComponent<TbTransferList<Hiker>> RenderCrew(IReadOnlyList<Hiker> chosen,
        Action<ComponentParameterCollectionBuilder<TbTransferList<Hiker>>>? configure = null) =>
        Render<TbTransferList<Hiker>>(parameters =>
        {
            parameters.Add(list => list.Label, "Crew").Add(list => list.Items, Hikers)
                .Add(list => list.ItemText, hiker => hiker.Name).Add(list => list.Value, chosen)
                .Add(list => list.ValueChanged, (IReadOnlyList<Hiker> next) => Changes.Add(next));
            configure?.Invoke(parameters);
        });

    private static IReadOnlyList<string> Names(IEnumerable<Hiker> hikers) => [.. hikers.Select(hiker => hiker.Name)];

    [Fact]
    public void Render_ShouldListTheItemsNotChosenAndTheChosenOnes_WhenGivenAValue()
    {
        var cut = RenderCrew([Hikers[2]]);

        Assert.Equal("Crew", cut.Find("legend[data-part=label]").TextContent.Trim());
        Assert.Equal(["Avery", "Blake", "Devon"], cut.Tb().ListBox("Available").Options);
        Assert.Equal(["Casey"], cut.Tb().TransferList("Crew").Chosen);
        Assert.Equal("true", cut.Find("[data-part=move-chosen]").GetAttribute("aria-disabled"));
        Assert.Null(cut.Find("[data-part=move-all-chosen]").GetAttribute("aria-disabled"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Move_ShouldMatchItemsThroughTheComparer_WhenVirtualized(bool reorderable)
    {
        // The value was loaded apart from the items, so only the comparer matches them.
        var cut = RenderCrew([new Hiker(3, "Casey (old)"), new Hiker(9, "Gone")], parameters => parameters
            .Add(list => list.Virtualize, true).Add(list => list.Reorderable, reorderable).Add(list => list.Comparer,
                EqualityComparer<Hiker>.Create((one, other) => one?.Id == other?.Id, hiker => hiker.Id)));
        var crew = cut.Tb().TransferList("Crew");
        Assert.All(cut.FindComponents<TbMultiListBox<Hiker>>(), list => Assert.True(list.Instance.Virtualize));
        Assert.Equal(["Avery", "Blake", "Devon"], cut.Tb().ListBox("Available").Options);
        Assert.Equal(["Casey"], crew.Chosen);

        await crew.MoveAsync("Devon", "Avery");
        await crew.MoveBackAsync("Casey");

        Assert.Equal(reorderable ? ["Casey (old)", "Gone", "Avery", "Devon"] : ["Avery", "Casey", "Devon", "Gone"],
            Names(Changes[0]));
        Assert.Equal(reorderable ? ["Gone", "Avery", "Devon"] : ["Avery", "Devon", "Gone"], Names(Changes[1]));
    }

    [Fact]
    public async Task Options_ShouldKeepTheirIds_WhenOthersMoveAway()
    {
        var cut = RenderCrew([]);
        string? IdOf(string name) => cut.FindAll("[data-part=available] [role=option]")
            .Single(option => option.TextContent.Trim() == name).Id;
        var id = IdOf("Devon");

        await cut.Tb().TransferList("Crew").MoveAsync("Avery");
        // The parent makes its items again on each render.
        cut.Render(parameters => parameters.Add(list => list.Value, Changes.Single())
            .Add(list => list.Items, Hikers.Select(hiker => hiker with { }).ToList()));

        Assert.Equal(["Blake", "Casey", "Devon"], cut.Tb().ListBox("Available").Options);
        Assert.Equal(id, IdOf("Devon"));
    }

    [Fact]
    public async Task MoveAsync_ShouldAskTheLocalizerForTheCountedWords_WhenItemsMove()
    {
        Services.AddScoped<ITbLocalizer, PluralRecorder>();
        var host = Render<AnnouncerHost>();
        var cut = RenderCrew([Hikers[2]]);

        await cut.Tb().TransferList("Crew").MoveAsync("Devon", "Avery");

        host.WaitForAssertion(() => Assert.Equal(["TransferList.Moved for 2"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public async Task MoveAsync_ShouldMoveTheMarkedItemsKeepingTheItemsOrderAndSaySo_WhenCalled()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderCrew([Hikers[2]]);

        await cut.Tb().TransferList("Crew").MoveAsync("Devon", "Avery");

        Assert.Equal(["Avery", "Casey", "Devon"], Names(Changes.Single()));
        host.WaitForAssertion(() => Assert.Equal(["Moved 2 to Chosen"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public async Task Labels_ShouldWordTheTitlesFiltersMovesAndAnnouncement_WhenGiven()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderCrew([Hikers[2]], parameters => parameters.Add(list => list.Filterable, true)
            .Add(list => list.Labels, new TransferListLabels
            {
                Available = "Free", Chosen = "Going", Empty = "No one", Filter = "Find in {0}", Move = "Send to {0}",
                MoveAll = "Send all to {0}", Moved = "{0} sent to {1}", MoveUp = "Earlier", MoveDown = "Later", Reordered = "{0} is {1} of {2}",
            }).Add(list => list.Reorderable, true));

        Assert.Equal(["Avery", "Blake", "Devon"], cut.Tb().ListBox("Free").Options);
        Assert.Equal(["Casey"], cut.Tb().ListBox("Going").Options);
        var labels = cut.FindAll("label").Select(label => label.TextContent.Trim()).ToList();
        Assert.Contains("Find in Free", labels);
        Assert.Contains("Find in Going", labels);
        Assert.Equal(["Send to Going", "Send all to Going", "Send to Free", "Send all to Free"],
            cut.FindAll("[data-part=moves] button").Select(button => button.GetAttribute("aria-label")));
        Assert.Equal(["Earlier", "Later"],
            cut.FindAll("[data-part=order] button").Select(button => button.GetAttribute("aria-label")));
        await cut.Tb().TransferList("Crew").MoveAsync("Devon");
        host.WaitForAssertion(() => Assert.Equal(["1 sent to Going"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
        await cut.Tb().TransferList("Crew").MoveUpAsync("Devon");

        host.WaitForAssertion(() => Assert.Equal("Devon is 1 of 2",
            host.FindAll("[role=status] p")[^1].TextContent));
        await cut.Tb().TransferList("Crew").MoveBackAsync("Casey", "Devon");
        Assert.Contains("No one", cut.Find("[data-part=chosen]").TextContent);
    }

    [Fact]
    public async Task Option_ShouldMoveToTheOtherList_WhenDoubleClicked()
    {
        var cut = RenderCrew([Hikers[2]]);

        await cut.FindAll("[data-part=available] [role=option]").Single(option => option.TextContent.Trim() == "Blake")
            .DoubleClickAsync(new());
        cut.Render(parameters => parameters.Add(list => list.Value, Changes[^1]));
        await cut.FindAll("[data-part=chosen] [role=option]").Single(option => option.TextContent.Trim() == "Casey")
            .DoubleClickAsync(new());

        Assert.Equal([["Blake", "Casey"], ["Blake"]], Changes.Select(Names));
    }

    [Fact]
    public async Task Option_ShouldStayInItsList_WhenDoubleClickedInAReadOnlyList()
    {
        var cut = RenderCrew([Hikers[2]], parameters => parameters.Add(list => list.ReadOnly, true));

        await cut.Find("[data-part=available] [role=option]").DoubleClickAsync(new());

        Assert.Empty(Changes);
    }

    [Fact]
    public async Task MoveBackAsync_ShouldReturnTheMarkedItems_WhenCalled()
    {
        var cut = RenderCrew([Hikers[0], Hikers[2]]);

        await cut.Tb().TransferList("Crew").MoveBackAsync("Avery");

        Assert.Equal(["Casey"], Names(Changes.Single()));
    }

    [Fact]
    public void Options_ShouldShowTheTemplateAndKeepTheTextAsTheirName_WhenItemTemplateIsSet()
    {
        var cut = RenderCrew([Hikers[2]], parameters => parameters.Add(list => list.ItemTemplate,
            hiker => builder => builder.AddMarkupContent(0, $"<b>{hiker.Name}</b> no. {hiker.Id}")));

        Assert.Equal(["Avery no. 1", "Blake no. 2", "Devon no. 4", "Casey no. 3"],
            cut.FindAll("[role=option]").Select(option => option.TextContent.Trim()));
        Assert.Equal(["Avery", "Blake", "Devon", "Casey"],
            cut.FindAll("[role=option]").Select(option => option.GetAttribute("aria-label")));
    }

    [Fact]
    public async Task Item_ShouldStayInItsListWithItsReason_WhenItIsDisabled()
    {
        var cut = RenderCrew([Hikers[2], Hikers[3]], parameters => parameters
            .Add(list => list.ItemDisabled, hiker => hiker.Id is 1 or 3)
            .Add(list => list.ItemDisabledReason, hiker => hiker.Id == 1 ? "On leave" : null));
        AngleSharp.Dom.IElement Option(string name) =>
            cut.FindAll("[role=option]").Single(option => option.TextContent.Contains(name, StringComparison.Ordinal));

        await Option("Avery").DoubleClickAsync(new());
        await Option("Casey").DoubleClickAsync(new());

        Assert.Empty(Changes);
        Assert.Equal(["true", "true"], [Option("Avery").GetAttribute("aria-disabled"),
            Option("Casey").GetAttribute("aria-disabled")]);
        Assert.Contains("On leave", Option("Avery").TextContent);
    }

    [Fact]
    public async Task MoveAll_ShouldLeaveTheDisabledItemsBehind_WhenBothListsHaveOne()
    {
        var cut = RenderCrew([Hikers[2], Hikers[3]], parameters => parameters
            .Add(list => list.ItemDisabled, hiker => hiker.Id is 1 or 3));

        await cut.Find("[data-part=move-all-chosen]").ClickAsync(new());
        cut.Render(parameters => parameters.Add(list => list.Value, Changes[^1]));
        await cut.Find("[data-part=move-all-available]").ClickAsync(new());

        Assert.Equal([["Blake", "Casey", "Devon"], ["Casey"]], Changes.Select(Names));
    }

    [Fact]
    public void MoveAll_ShouldBeOff_WhenEveryItemOfTheListIsDisabled()
    {
        var cut = RenderCrew([Hikers[2]], parameters => parameters
            .Add(list => list.ItemDisabled, hiker => hiker.Id == 3));

        Assert.Equal("true", cut.Find("[data-part=move-all-available]").GetAttribute("aria-disabled"));
        Assert.Null(cut.Find("[data-part=move-all-chosen]").GetAttribute("aria-disabled"));
    }

    [Fact]
    public async Task Move_ShouldLeaveAMarkedItemBehind_WhenTheAppTurnsItOffAfterItWasMarked()
    {
        var cut = RenderCrew([]);
        await cut.FindAll("[role=option]")[0].ClickAsync(new());
        await cut.FindAll("[role=option]")[1].ClickAsync(new());

        cut.Render(parameters => parameters.Add(list => list.ItemDisabled, hiker => hiker.Id == 1));
        await cut.Find("[data-part=move-chosen]").ClickAsync(new());

        Assert.Equal(["Blake"], Names(Changes.Single()));
    }

    [Fact]
    public async Task MoveAll_ShouldMoveOnlyTheItemsTheFilterShows_WhenTheListIsFiltered()
    {
        var cut = RenderCrew([], parameters => parameters.Add(list => list.Filterable, true));

        await cut.Find("input[type=text]").InputAsync(new ChangeEventArgs { Value = "a" });
        await cut.Find("[data-part=move-all-chosen]").ClickAsync(new());

        Assert.Equal(["Avery", "Blake", "Casey"], Names(Changes.Single()));
    }

    [Fact]
    public async Task Filter_ShouldIgnoreAccents_WhenTyped()
    {
        var cut = Render<TbTransferList<string>>(parameters => parameters.Add(list => list.Label, "Crew")
            .Add(list => list.Items, ["José", "Ana"]).Add(list => list.Filterable, true));

        await cut.Find("input[type=text]").InputAsync(new ChangeEventArgs { Value = "jose" });

        Assert.Equal(["José"], cut.Tb().ListBox("Available").Options);
    }

    [Fact]
    public async Task Filter_ShouldFindAnItemByItsKeywordsInItsPlace_WhenGivenItemKeywords()
    {
        var cut = Render<TbTransferList<string>>(parameters => parameters.Add(list => list.Label, "Crew")
            .Add(list => list.Items, ["Ana", "Mo", "Moss"]).Add(list => list.Filterable, true)
            .Add(list => list.ItemKeywords, name => name == "Ana" ? ["Mossy"] : []));

        await cut.Find("input[type=text]").InputAsync(new ChangeEventArgs { Value = "moss" });

        Assert.Equal(["Ana", "Moss"], cut.Tb().ListBox("Available").Options);
    }

    [Fact]
    public void Render_ShouldDescribeTheListAsRequiredAndStillBeFoundByItsLabel_WhenRequired()
    {
        var cut = RenderCrew([], parameters => parameters.Add(list => list.Required, true));

        Assert.Equal("required", cut.Find($"#{cut.Find("fieldset").GetAttribute("aria-describedby")}").TextContent);
        Assert.Empty(cut.Tb().TransferList("Crew").Chosen);
    }

    [Fact]
    public void Value_ShouldMatchItsItems_WhenTheComparerSaysTheyAreTheSame()
    {
        var cut = RenderCrew([new Hiker(2, "Blake (loaded again)")], parameters => parameters.Add(list => list.Comparer,
            EqualityComparer<Hiker>.Create((one, other) => one?.Id == other?.Id, hiker => hiker.Id)));

        Assert.Equal(["Blake"], cut.Tb().TransferList("Crew").Chosen);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Render_ShouldOfferNoMoves_WhenDisabledOrReadOnly(bool disabled, bool readOnly)
    {
        var cut = RenderOrder([Hikers[0], Hikers[1]]);
        await cut.Tb().TransferList("Crew").MoveUpAsync("Blake");
        Assert.False(cut.Find("[data-part=move-down]").HasAttribute("data-disabled"));

        cut.Render(parameters => parameters.Add(list => list.Disabled, disabled).Add(list => list.ReadOnly, readOnly));

        Assert.All(cut.FindAll("[data-part=moves] button, [data-part=order] button"), button => Assert.True(
            button.HasAttribute("disabled") || button.GetAttribute("aria-disabled") == "true"));
    }

    [Fact]
    public async Task MoveAsync_ShouldKeepAChosenValueThatMatchesNoItem_WhenOtherItemsMove()
    {
        var gone = new Hiker(9, "Morgan");
        var cut = RenderCrew([gone]);

        await cut.Tb().TransferList("Crew").MoveAsync("Avery");

        Assert.Equal(["Avery", "Morgan"], Names(Changes.Single()));
    }

    [Fact]
    public async Task MoveButton_ShouldHaveNothingToMove_WhenTheFilterHidesTheMarkedItem()
    {
        var cut = RenderCrew([], parameters => parameters.Add(list => list.Filterable, true));
        await cut.Tb().ListBox("Available").ChooseAsync("Avery");

        await cut.Find("input[type=text]").InputAsync(new ChangeEventArgs { Value = "lake" });

        Assert.Equal("true", cut.Find("[data-part=move-chosen]").GetAttribute("aria-disabled"));
    }

    [Fact]
    public async Task MoveAllBack_ShouldReturnEveryChosenItem_WhenClicked()
    {
        var cut = RenderCrew([Hikers[0], Hikers[3]]);

        await cut.Find("[data-part=move-all-available]").ClickAsync(new());

        Assert.Empty(Changes.Single());
    }

    private IRenderedComponent<TbTransferList<Hiker>> RenderOrder(IReadOnlyList<Hiker> chosen,
        Action<ComponentParameterCollectionBuilder<TbTransferList<Hiker>>>? configure = null) =>
        RenderCrew(chosen, parameters =>
        {
            parameters.Add(list => list.Reorderable, true);
            configure?.Invoke(parameters);
        });

    [Fact]
    public async Task MoveAsync_ShouldPutItemsAtTheEnd_WhenReorderable()
    {
        var cut = RenderOrder([Hikers[3], Hikers[1]]);
        var crew = cut.Tb().TransferList("Crew");

        await crew.MoveAsync("Casey", "Avery");
        await crew.MoveUpAsync("Casey");
        await crew.MoveBackAsync("Devon");
        await crew.MoveAsync("Devon");

        Assert.Equal([["Devon", "Blake", "Avery", "Casey"], ["Devon", "Blake", "Casey", "Avery"],
            ["Blake", "Casey", "Avery"], ["Blake", "Casey", "Avery", "Devon"]], Changes.Select(Names));
        Assert.Equal(["Blake", "Casey", "Avery", "Devon"], crew.Chosen);
    }

    [Theory]
    [InlineData("Blake", true, "Blake Avery Casey Devon")]
    [InlineData("Blake", false, "Avery Casey Blake Devon")]
    [InlineData("Blake Casey", true, "Blake Casey Avery Devon")]
    [InlineData("Blake Casey", false, "Avery Devon Blake Casey")]
    // One already at the end stays, and the other still moves.
    [InlineData("Avery Casey", true, "Avery Casey Blake Devon")]
    [InlineData("Blake Devon", false, "Avery Casey Blake Devon")]
    public async Task Reorder_ShouldMoveEachMarkedItemPastItsNeighbor_WhenGivenMarks(string marked, bool up,
        string expected)
    {
        var crew = RenderOrder(Hikers).Tb().TransferList("Crew");

        await (up ? crew.MoveUpAsync(marked.Split(' ')) : crew.MoveDownAsync(marked.Split(' ')));

        Assert.Equal(expected.Split(' '), Names(Changes.Single()));
    }

    [Fact]
    public async Task Reorder_ShouldLeaveHiddenItemsInPlace_WhenTheListIsFiltered()
    {
        var gone = new Hiker(9, "Morgan");
        var cut = RenderOrder([Hikers[0], Hikers[1], gone, Hikers[3]], parameters =>
            parameters.Add(list => list.Filterable, true));
        var crew = cut.Tb().TransferList("Crew");

        // Hides Blake; Morgan isn't in Items, so it never shows.
        await cut.FindAll("input[type=text]")[1].InputAsync(new ChangeEventArgs { Value = "v" });
        await crew.MoveUpAsync("Devon");
        await crew.MoveDownAsync("Devon");

        Assert.Equal([["Devon", "Blake", "Morgan", "Avery"], ["Avery", "Blake", "Morgan", "Devon"]],
            Changes.Select(Names));
    }

    [Fact]
    public async Task Reorder_ShouldSayWhereEachItemIsNow_WhenSeveralMove()
    {
        var host = Render<AnnouncerHost>();
        var crew = RenderOrder(Hikers).Tb().TransferList("Crew");

        await crew.MoveDownAsync("Avery", "Casey");

        host.WaitForAssertion(() => Assert.Equal(["Avery moved to position 2 of 4. Casey moved to position 4 of 4."],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public void Value_ShouldShowInItsOwnOrder_WhenTheAppReordersIt()
    {
        var cut = RenderOrder([Hikers[2], Hikers[0]]);
        Assert.Equal(["Casey", "Avery"], cut.Tb().TransferList("Crew").Chosen);

        cut.Render(parameters => parameters.Add(list => list.Value, [Hikers[0], Hikers[2]]));

        Assert.Equal(["Avery", "Casey"], cut.Tb().TransferList("Crew").Chosen);
    }

    [Fact]
    public async Task Reorder_ShouldLeaveTheFormUnsaved_WhenOnlyTheOrderChanges()
    {
        var dirty = false;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.IsDirtyChanged, (bool now) => dirty = now)
            .AddChildContent<TbTransferList<Hiker>>(list => list.Add(crew => crew.Label, "Crew")
                .Add(crew => crew.Items, Hikers).Add(crew => crew.ItemText, hiker => hiker.Name)
                .Add(crew => crew.Value, Hikers).Add(crew => crew.Reorderable, true)));
        var crew = cut.Tb().TransferList("Crew");

        await crew.MoveUpAsync("Blake");
        Assert.True(dirty);
        await crew.MoveDownAsync("Blake");

        Assert.False(dirty);
    }

    [Fact]
    public async Task MoveAsync_ShouldSayTheButtonIsBusy_WhenTheLastMoveIsStillRunning()
    {
        var time = new FakeTimeProvider();
        Services.AddSingleton<TimeProvider>(time);
        var saved = new TaskCompletionSource();
        var cut = Render<TbTransferList<Hiker>>(parameters => parameters.Add(list => list.Label, "Crew")
            .Add(list => list.Items, Hikers).Add(list => list.ItemText, hiker => hiker.Name)
            .Add(list => list.Value, Hikers).Add(list => list.Reorderable, true)
            .Add(list => list.ValueChanged, (IReadOnlyList<Hiker> _) => saved.Task));
        var crew = cut.Tb().TransferList("Crew");

        var first = crew.MoveUpAsync("Devon");
        time.Advance(TimeSpan.FromMilliseconds(250));
        cut.WaitForAssertion(() => Assert.True(cut.Tb().Button("Move up").IsBusy));
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => crew.MoveUpAsync("Devon"));
        saved.SetResult();
        await first;

        Assert.Equal("\"Move up\" is still busy with the last move, so it ignores clicks.", thrown.Message);
    }

    [Fact]
    public async Task MoveUpAsync_ShouldThrow_WhenTheItemsCantMove()
    {
        var plain = RenderCrew(Hikers).Tb().TransferList("Crew");
        var top = RenderOrder(Hikers).Tb().TransferList("Crew");

        var notReorderable = await Assert.ThrowsAsync<InvalidOperationException>(() => plain.MoveUpAsync("Blake"));
        var atTheTop = await Assert.ThrowsAsync<InvalidOperationException>(() => top.MoveUpAsync("Avery", "Blake"));

        Assert.Equal("This transfer list isn't Reorderable.", notReorderable.Message);
        Assert.Equal("\"Move up\" is off: the transfer list is read-only, or the items can't move further.",
            atTheTop.Message);
        Assert.Empty(Changes);
    }
}
