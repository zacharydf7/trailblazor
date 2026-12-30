using System.Diagnostics.Metrics;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbSortableTests : BunitContext
{
    private readonly List<string> _rules = ["Block spam", "Flag invoices", "Archive the rest"];
    private readonly List<SortableMove<string>> _moves = [];

    public TbSortableTests()
    {
        this.AddTrailblazor();
    }

    [Fact]
    public void Render_ShouldNameWhatIsMissing_WhenTheItemTemplateIsLeftOut()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbSortable<string>>(parameters =>
            parameters.Add(list => list.Items, _rules).Add(list => list.Label, "Rules")));

        Assert.Equal("TbSortable needs an ItemTemplate.", error.Message);
    }

    [Theory]
    [InlineData(0, "No rules yet")]
    [InlineData(1, null)]
    public void Render_ShouldShowItsEmptyContentInTheList_WhenItHasNoItems(int count, string? shown)
    {
        var cut = Render<TbSortable<string>>(parameters => parameters
            .Add(list => list.Items, _rules.Take(count).ToList()).Add(list => list.Label, "Rules")
            .Add(list => list.ItemTemplate, rule => rule).Add(list => list.EmptyContent, "No rules yet"));

        Assert.Equal(shown, cut.FindAll("ul > li[data-part=empty]").SingleOrDefault()?.TextContent);
        Assert.Equal(count == 0, cut.Find("ul").ClassList.Contains("tb-sortable__list--empty"));
    }

    [Fact]
    public async Task Keys_ShouldMoveTheItemPressedAndFocusIt_WhenTwoItemsAreEqual()
    {
        _rules.Clear();
        _rules.AddRange(["", "Block spam", "", "Archive the rest"]);
        var cut = RenderRules();
        var second = cut.FindAll("li[data-part=item]")[2].GetAttribute("data-key")!;

        await cut.InvokeAsync(() => Events().OnKey(second, "Home"));

        var move = Assert.Single(_moves);
        Assert.Equal((2, 0), (move.From, move.To));
        Assert.Equal(4, cut.FindAll("li[data-part=item]").Select(item => item.GetAttribute("data-key")).Distinct().Count());
        var first = cut.FindAll("li[data-part=item]")[0].GetAttribute("data-key");
        Assert.Equal(first, JSInterop.Invocations["focusHandle"].Last().Arguments[0]);
    }

    [Fact]
    public void Render_ShouldNameTheListAndEachHandle_WhenGivenItems()
    {
        var cut = RenderRules();

        Assert.Equal("Rules", cut.Find("ul").GetAttribute("aria-label"));
        Assert.Equal(["Move Block spam", "Move Flag invoices", "Move Archive the rest"],
            Handles(cut).Select(handle => handle.GetAttribute("aria-label")));
        var hint = cut.Find($"#{Handles(cut)[0].GetAttribute("aria-describedby")}");
        Assert.Contains("Arrow keys", hint.TextContent);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void Render_ShouldMarkTheRootAndListWithTheLayout_WhenGivenRowOrWrap(bool row, bool wrap)
    {
        var cut = RenderRules(parameters => parameters.Add(list => list.Row, row).Add(list => list.Wrap, wrap));

        var (root, list) = (cut.Find(".tb-sortable"), cut.Find("ul"));
        Assert.Equal(row, root.ClassList.Contains("tb-sortable--row"));
        Assert.Equal(wrap, root.ClassList.Contains("tb-sortable--wrap"));
        Assert.Equal(row, list.HasAttribute("data-row"));
        Assert.Equal(wrap, list.HasAttribute("data-wrap"));
    }

    [Theory]
    [InlineData(null, "Left and Right move it, and Home and End move it to the start or end. Enter opens a menu of "
        + "moves.")]
    [InlineData("Arrows move it.", "Arrows move it.")]
    public void Render_ShouldDescribeLeftAndRightAsTheMoveKeys_WhenTheListIsARow(string? labelsHint, string hint)
    {
        var cut = RenderRules(parameters => parameters.Add(list => list.Row, true)
            .Add(list => list.Labels, new SortableLabels { Hint = labelsHint }));

        Assert.Equal(hint, cut.Find($"#{Handles(cut)[0].GetAttribute("aria-describedby")}").TextContent.Trim());
    }

    [Fact]
    public async Task Keys_ShouldMoveTheItemAndSaySo_WhenPressedOnItsHandle()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderRules();

        await cut.InvokeAsync(() => Events().OnKey("Block spam", "ArrowDown"));
        await cut.InvokeAsync(() => Events().OnKey("Block spam", "End"));
        await cut.InvokeAsync(() => Events().OnKey("Flag invoices", "ArrowUp"));
        await cut.InvokeAsync(() => Events().OnKey("Archive the rest", "Home"));

        Assert.Equal([new("Block spam", 0, 1), new("Block spam", 1, 2), new("Archive the rest", 1, 0)], _moves);
        Assert.Equal(["Archive the rest", "Flag invoices", "Block spam"], Texts(cut));
        announcer.WaitForAssertion(() => Assert.Equal("Archive the rest moved to position 1 of 3.",
            announcer.FindAll("[role=status] p").Last().TextContent));
    }

    [Fact]
    public async Task Drop_ShouldAskFirstAndSayWhy_WhenTheMoveIsRefused()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderRules(parameters => parameters.Add(list => list.CanMove, move =>
            Task.FromResult(move.Item == "Archive the rest" ? MoveCheck.Refuse("The catch-all rule stays last.")
                : MoveCheck.Allow)));

        var check = await cut.InvokeAsync(() => Events().OnDragOver("Archive the rest", "Block spam", before: true));
        await cut.InvokeAsync(() => Events().OnDrop("Archive the rest", "Block spam", before: true));
        await cut.InvokeAsync(() => Events().OnDrop("Block spam", "Flag invoices", before: false));

        Assert.False(check.Allowed);
        Assert.Equal([new("Block spam", 0, 1)], _moves);
        announcer.WaitForAssertion(() => Assert.Contains("The catch-all rule stays last.",
            announcer.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public async Task Moves_ShouldBeIgnored_WhenDisabled()
    {
        var cut = RenderRules(parameters => parameters.Add(list => list.Disabled, true));

        await cut.InvokeAsync(() => Events().OnDrop("Block spam", "Flag invoices", before: false));
        await cut.InvokeAsync(() => Events().OnKey("Block spam", "ArrowDown"));

        Assert.Empty(_moves);
        Assert.All(Handles(cut), handle => Assert.True(handle.HasAttribute("disabled")));
    }

    [Fact]
    public void Render_ShouldLeaveOnlyTheHandleOut_WhenItemMovableLeavesTheItemOut()
    {
        var cut = RenderRules(parameters => parameters.Add(list => list.ItemMovable, rule => rule != "Flag invoices"));

        Assert.Equal(["Move Block spam", "Move Archive the rest"],
            Handles(cut).Select(handle => handle.GetAttribute("aria-label")));
        Assert.Equal(_rules, Texts(cut));
        Assert.Equal("Flag invoices", Assert.Single(cut.FindAll(".tb-sortable__no-handle")).ParentElement!.TextContent
            .Trim());
        Assert.Equal([true, false, true], _rules.Select(cut.Tb().Sortable().IsMovable));
    }

    [Fact]
    public async Task ItemMovable_ShouldStopTheUserButNotTheAppOrTheOtherItems_WhenItLeavesAnItemOut()
    {
        var cut = RenderRules(parameters => parameters.Add(list => list.ItemMovable, rule => rule != "Flag invoices"));

        var check = await cut.InvokeAsync(() => Events().OnDragOver("Flag invoices", "Block spam", before: true));
        await cut.InvokeAsync(() => Events().OnDrop("Flag invoices", "Block spam", before: true));
        await cut.InvokeAsync(() => Events().OnKey("Flag invoices", "Home"));
        Assert.False(check.Allowed);
        Assert.Empty(_moves);

        await cut.InvokeAsync(() => Events().OnKey("Block spam", "ArrowDown"));
        Assert.Equal(["Flag invoices", "Block spam", "Archive the rest"], Texts(cut));
        await cut.InvokeAsync(() => cut.Instance.MoveAsync(0, 2));
        Assert.Equal(["Block spam", "Archive the rest", "Flag invoices"], Texts(cut));
    }

    [Fact]
    public async Task Helpers_ShouldSayWhyTheItemStays_WhenItemMovableLeavesItOut()
    {
        var cut = RenderRules(parameters => parameters.Add(list => list.ItemMovable, rule => rule != "Flag invoices"));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cut.Tb().Sortable().MoveAsync("Flag invoices", 0));

        Assert.Equal("\"Flag invoices\" can't move: its list's ItemMovable leaves it out.", error.Message);
    }

    [Fact]
    public void TryGetItem_ShouldFindTheItemOfAContextKey_WhenItIsStillInTheList()
    {
        var cut = RenderRules();
        var keys = cut.FindAll("[data-part=item]").Select(item => item.GetAttribute("data-context-key")).ToList();

        Assert.Equal(_rules, keys.Select(key => cut.Instance.TryGetItem(key, out var rule) ? rule : null));

        _rules.RemoveAt(0);
        cut.Render();
        Assert.False(cut.Instance.TryGetItem(keys[0], out _));
        Assert.False(cut.Instance.TryGetItem(null, out _));
    }

    [Fact]
    public async Task Keys_ShouldMoveTheItemTheyWerePressedOn_WhenTheyArriveBeforeTheLastMoveShows()
    {
        var cut = RenderRules();

        await cut.InvokeAsync(() => Events().OnKey("Block spam", "ArrowDown"));
        await cut.InvokeAsync(() => Events().OnKey("Block spam", "ArrowDown"));

        Assert.Equal(["Flag invoices", "Archive the rest", "Block spam"], Texts(cut));
    }

    [Fact]
    public async Task Keys_ShouldAskAndMoveOnce_WhenPressedAgainWhileCanMoveRuns()
    {
        var asks = 0;
        var held = new TaskCompletionSource<MoveCheck>();
        var cut = RenderRules(parameters => parameters.Add(list => list.CanMove, _ =>
        {
            asks++;
            return held.Task;
        }));

        var first = cut.InvokeAsync(() => Events().OnKey("Block spam", "ArrowDown"));
        var second = cut.InvokeAsync(() => Events().OnKey("Block spam", "ArrowDown"));
        await cut.InvokeAsync(() => held.SetResult(MoveCheck.Allow));
        await Task.WhenAll(first, second);

        Assert.Equal(1, asks);
        Assert.Equal([new("Block spam", 0, 1)], _moves);
    }

    [Fact]
    public async Task Keys_ShouldLeaveTheList_WhenItChangesWhileCanMoveRuns()
    {
        var held = new TaskCompletionSource<MoveCheck>();
        var cut = RenderRules(parameters => parameters.Add(list => list.CanMove, _ => held.Task));

        var move = cut.InvokeAsync(() => Events().OnKey("Block spam", "ArrowDown"));
        _rules.Insert(0, "Skip drafts");
        await cut.InvokeAsync(() => held.SetResult(MoveCheck.Allow));
        await move;

        Assert.Empty(_moves);
    }

    [Fact]
    public async Task Keys_ShouldLeaveTheList_WhenItsEndIsRemovedWhileCanMoveRuns()
    {
        var held = new TaskCompletionSource<MoveCheck>();
        var cut = RenderRules(parameters => parameters.Add(list => list.CanMove, _ => held.Task));

        var move = cut.InvokeAsync(() => Events().OnKey("Block spam", "End"));
        _rules.RemoveAt(2);
        await cut.InvokeAsync(() => held.SetResult(MoveCheck.Allow));
        await move;

        Assert.Empty(_moves);
    }

    [Fact]
    public async Task Keys_ShouldLeaveTheList_WhenTheParentReplacesItWhileCanMoveRuns()
    {
        var held = new TaskCompletionSource<MoveCheck>();
        var cut = RenderRules(parameters => parameters.Add(list => list.CanMove, _ => held.Task));

        var move = cut.InvokeAsync(() => Events().OnKey("Block spam", "ArrowDown"));
        cut.Render(parameters =>
            parameters.Add(list => list.Items, ["Archive the rest", "Block spam", "Flag invoices"]));
        await cut.InvokeAsync(() => held.SetResult(MoveCheck.Allow));
        await move;

        Assert.Empty(_moves);
    }

    [Fact]
    public void Menu_ShouldNotBeDrawn_WhenItsHandleIsNotUsedYet()
    {
        var cut = RenderRules();

        Assert.Equal(_rules.Count, Handles(cut).Count);
        Assert.Empty(cut.FindAll("[role=menu]"));
    }

    [Fact]
    public async Task Menu_ShouldMoveTheItemOrOfferNothing_WhenAMoveIsChosenFromItsHandle()
    {
        var cut = RenderRules();
        var choices = cut.DrawMenus().FindAll("[data-part=handle]")[0].QuerySelectorAll("[role=menuitem]");

        Assert.Equal(["Move up", "Move down", "Move to the start", "Move to the end"],
            choices.Select(choice => choice.TextContent.Trim()));
        Assert.Equal("true", choices[0].GetAttribute("aria-disabled"));
        await choices[3].ClickAsync(new());

        Assert.Equal(["Flag invoices", "Archive the rest", "Block spam"], Texts(cut));
    }

    [Fact]
    public async Task Labels_ShouldWordTheHandlesTheirMenuAndTheMove_WhenGiven()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderRules(parameters => parameters.Add(list => list.Labels, new SortableLabels
        {
            Handle = "Drag {0}", Hint = "Use the arrows.", MoveUp = "Up", MoveDown = "Down", MoveToStart = "First",
            MoveToEnd = "Last", Moved = "{0} is now {1} of {2}.",
        }));

        Assert.Equal("Drag Block spam", Handles(cut)[0].GetAttribute("aria-label"));
        Assert.Equal("Use the arrows.",
            cut.Find($"#{Handles(cut)[0].GetAttribute("aria-describedby")}").TextContent.Trim());
        Assert.Equal(["Up", "Down", "First", "Last"], cut.DrawMenus().FindAll("[data-part=handle]")[0]
            .QuerySelectorAll("[role=menuitem]").Select(choice => choice.TextContent.Trim()));
        await cut.InvokeAsync(() => Events().OnKey("Block spam", "End"));
        announcer.WaitForAssertion(() => Assert.Equal("Block spam is now 3 of 3.",
            announcer.FindAll("[role=status] p").Last().TextContent));
    }

    [Fact]
    public async Task MoveAsync_ShouldMoveTheItemAsTheUserWould_WhenAnAppsButtonAsks()
    {
        var cut = RenderRules();

        var moved = await cut.InvokeAsync(() => cut.Instance.MoveAsync(2, 0));
        var stayed = await cut.InvokeAsync(() => cut.Instance.MoveAsync(0, 5));

        Assert.True(moved);
        Assert.False(stayed);
        Assert.Equal(["Archive the rest", "Block spam", "Flag invoices"], Texts(cut));
    }

    [Fact]
    public async Task Moves_ShouldBeCountedWithTheirInput_WhenTheListHasATelemetryName()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var cut = RenderRules(parameters => parameters.Add(list => list.TelemetryName, "rule-order"));

        await cut.InvokeAsync(() => Events().OnDrop("Block spam", "Flag invoices", before: false));
        await cut.InvokeAsync(() => Events().OnKey("Flag invoices", "ArrowDown"));
        await cut.InvokeAsync(() => cut.Instance.MoveAsync(0, 1));

        Assert.Equal(["pointer", "keyboard"],
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.input"]));
    }

    [Fact]
    public void ApplyTo_ShouldPutTheItemAtItsNewIndex_WhenCalled()
    {
        List<string> items = ["a", "b", "c", "d"];

        new SortableMove<string>("a", 0, 2).ApplyTo(items);
        new SortableMove<string>("d", 3, 0).ApplyTo(items);

        Assert.Equal(["d", "b", "c", "a"], items);
    }

    [Fact]
    public async Task CanMove_ShouldCountARefusalButNoFailure_WhenItRefusesAMoveInAListWithATelemetryName()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderRules(parameters => parameters.Add(list => list.TelemetryName, "rule-order")
            .Add(list => list.CanMove, _ => Task.FromResult(MoveCheck.Refuse("The catch-all rule stays last."))));

        await cut.InvokeAsync(() => Events().OnDrop("Archive the rest", "Block spam", before: true));

        Assert.Equal(["refuse"], telemetry.Used("rule-order").Select(use => use.Action));
        Assert.Empty(telemetry.Failed("rule-order"));
    }

    [Fact]
    public async Task Menu_ShouldTurnOffTheMovesCanMoveRefuses_WhenItOpens()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderRules(parameters => parameters.Add(list => list.TelemetryName, "rule-order")
            .Add(list => list.CanMove, move => Task.FromResult(move.To == 0
                ? MoveCheck.Refuse("Block spam stays first.") : MoveCheck.Allow)));

        await OpenMoveMenuAsync(cut, 1);
        cut.Render();
        cut.DrawMenus();

        // Move up and Move to start both go to the first place; the menu of the item below wasn't opened.
        Assert.Equal(["true", null, "true", null], MovesTurnedOff(cut, 1));
        Assert.Equal([null, "true", null, "true"], MovesTurnedOff(cut, 2));
        Assert.DoesNotContain("refuse", telemetry.Used("rule-order").Select(use => use.Action));
    }

    [Fact]
    public async Task Menu_ShouldForgetWhatCanMoveRefused_WhenItCloses()
    {
        var answer = Task.FromResult(MoveCheck.Refuse("The rules are locked."));
        var cut = RenderRules(parameters => parameters.Add(list => list.CanMove, _ => answer));
        var events = await OpenMoveMenuAsync(cut, 0);
        Assert.Equal(["true", "true", "true", "true"], MovesTurnedOff(cut, 0));
        await cut.InvokeAsync(() => events.OnToggle(false));

        // The next opening waits for the app, so only an answer kept from before could turn a move off meanwhile.
        var pending = new TaskCompletionSource<MoveCheck>();
        answer = pending.Task;
        var opening = cut.InvokeAsync(() => events.OnToggle(true));

        Assert.Equal(["true", null, "true", null], MovesTurnedOff(cut, 0));
        pending.SetResult(MoveCheck.Allow);
        await opening;
    }

    [Fact]
    public async Task Menu_ShouldStopAskingForAnOpeningAndKeepNoneOfItsAnswers_WhenTheMenuClosesAndOpensAgainFirst()
    {
        // Only the first question waits; the rest are answered at once.
        List<int> asked = [];
        var held = new TaskCompletionSource<MoveCheck>();
        var cut = RenderRules(parameters => parameters.Add(list => list.CanMove, move =>
        {
            asked.Add(move.To);
            return asked.Count == 1 ? held.Task : Task.FromResult(MoveCheck.Allow);
        }));
        Handles(cut)[0].TriggerEvent("onpointerenter", new());
        var events = ((DotNetObjectReference<MenuEvents>)JSInterop.Invocations["createMenu"].Single()
            .Arguments[3]!).Value;
        var first = cut.InvokeAsync(() => events.OnToggle(true));
        await cut.InvokeAsync(() => events.OnToggle(false));
        await cut.InvokeAsync(() => events.OnToggle(true));

        held.SetResult(MoveCheck.Refuse("The rules are locked."));
        await first;

        Assert.Equal([1, 1, 2], asked);
        Assert.Equal(["true", null, "true", null], MovesTurnedOff(cut, 0));
    }

    // Opens the move menu of the item at index as its script would, and returns the menu's events.
    private async Task<MenuEvents> OpenMoveMenuAsync(IRenderedComponent<TbSortable<string>> cut, int index)
    {
        Handles(cut)[index].TriggerEvent("onpointerenter", new());
        var events = ((DotNetObjectReference<MenuEvents>)JSInterop.Invocations["createMenu"].Single()
            .Arguments[3]!).Value;
        await cut.InvokeAsync(() => events.OnToggle(true));
        return events;
    }

    // Each of Move up, Move down, Move to start and Move to end in the item's handle menu: "true" when turned off.
    private static IEnumerable<string?> MovesTurnedOff(IRenderedComponent<TbSortable<string>> cut, int index) =>
        cut.FindAll("[data-part=item]")[index].QuerySelectorAll("[role=menuitem]")
            .Select(item => item.GetAttribute("aria-disabled"));

    private IRenderedComponent<TbSortable<string>> RenderRules(
        Action<ComponentParameterCollectionBuilder<TbSortable<string>>>? configure = null) =>
        Render<TbSortable<string>>(parameters =>
        {
            parameters.Add(list => list.Items, _rules).Add(list => list.Label, "Rules")
                .Add(list => list.ItemTemplate, rule => builder => builder.AddContent(0, rule))
                .Add(list => list.OnMove, (SortableMove<string> move) =>
                {
                    _moves.Add(move);
                    move.ApplyTo(_rules);
                });
            configure?.Invoke(parameters);
        });

    private SortableEvents Events() =>
        ((DotNetObjectReference<SortableEvents>)JSInterop.Invocations["attachSortable"].Single().Arguments[1]!).Value;

    private static IReadOnlyList<AngleSharp.Dom.IElement> Handles(IRenderedComponent<TbSortable<string>> cut) =>
        cut.FindAll("[data-part=handle] > [data-part=trigger]");

    private static IEnumerable<string> Texts(IRenderedComponent<TbSortable<string>> cut) =>
        cut.FindAll("[data-part=item] .tb-sortable__content").Select(item => item.TextContent.Trim());
}
