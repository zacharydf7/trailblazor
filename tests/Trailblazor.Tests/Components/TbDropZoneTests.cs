using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbDropZoneTests : BunitContext
{
    private readonly List<string> _photos = ["Ridge at dawn", "Lake path", "Old mill"];
    private readonly List<SortableMove<string>> _moves = [];

    public TbDropZoneTests() => this.AddTrailblazor();

    [Fact]
    public void Render_ShouldNameTheZoneAndShowItsEmptyContent_WhenItHoldsNoItem()
    {
        var cut = RenderDesk();

        var zone = cut.Find(".tb-drop-zone");
        Assert.Equal("group", zone.GetAttribute("role"));
        Assert.Equal("Cover", zone.GetAttribute("aria-label"));
        Assert.Contains("tb-drop-zone--empty", zone.ClassList);
        Assert.Equal("Drop a photo here", zone.QuerySelector("[data-part=empty]")!.TextContent);
        Assert.Null(zone.QuerySelector("[data-part=handle]"));
        Assert.Null(cut.Tb().DropZone("Cover").Item);
    }

    [Fact]
    public void Render_ShouldShowTheItemWithAHandleNamedForIt_WhenItHoldsOne()
    {
        var cut = RenderDesk(held: "Pine trail");

        var zone = cut.Find(".tb-drop-zone");
        var trigger = zone.QuerySelector("[data-part=item] [data-part=handle] [data-part=trigger]")!;
        Assert.DoesNotContain("tb-drop-zone--empty", zone.ClassList);
        Assert.Null(zone.QuerySelector("[data-part=empty]"));
        Assert.Equal("Pine trail", zone.QuerySelector(".tb-drop-zone__content")!.TextContent.Trim());
        Assert.Equal("Move Pine trail", trigger.GetAttribute("aria-label"));
        Assert.Equal("Enter opens a menu of moves.",
            cut.Find($"#{trigger.GetAttribute("aria-describedby")}").TextContent);
        Assert.Equal("Pine trail", cut.Tb().DropZone("Cover").Item);
    }

    [Fact]
    public void Render_ShouldNameWhatIsMissing_WhenGivenNoMoveGroup()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbDropZone<string>>(parameters => parameters
            .Add(zone => zone.Label, "Trash").Add(zone => zone.MoveListId, "trash")));

        Assert.Contains("needs a MoveGroup", error.Message);
    }

    [Fact]
    public async Task Drop_ShouldRaiseOnMoveWithWhereTheItemCameFromAndSaySo_WhenAnItemIsDroppedOnTheZone()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderDesk();

        var check = await cut.InvokeAsync(() => ListEvents().OnDragOverList(Key(cut, "Lake path"), "cover", null,
            TreeMovePosition.After));
        await cut.InvokeAsync(() => ListEvents().OnDropList(Key(cut, "Lake path"), "cover", null,
            TreeMovePosition.After));

        Assert.True(check.Allowed);
        Assert.Equal([new("Lake path", 1, 0) { FromList = "photos", ToList = "cover" }], _moves);
        Assert.Equal(["Ridge at dawn", "Old mill"], _photos);
        Assert.Equal("Lake path", cut.Tb().DropZone("Cover").Item);
        announcer.WaitForAssertion(() => Assert.Equal("Lake path moved to Cover.",
            announcer.FindAll("[role=status] p").Last().TextContent));
    }

    [Fact]
    public async Task Drop_ShouldShowAndSayWhyAndLeaveBoth_WhenAcceptsRefusesTheItem()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderDesk(accepts: photo => photo == "Old mill" ? MoveCheck.Refuse("Pick a photo of a trail.")
            : MoveCheck.Allow);

        // The script shows the reason it's handed under the zone while the item is over it.
        var check = await cut.InvokeAsync(() => ListEvents().OnDragOverList(Key(cut, "Old mill"), "cover", null,
            TreeMovePosition.After));
        await cut.InvokeAsync(() => ListEvents().OnDropList(Key(cut, "Old mill"), "cover", null,
            TreeMovePosition.After));

        Assert.Equal(MoveCheck.Refuse("Pick a photo of a trail."), check);
        Assert.Empty(_moves);
        Assert.Equal(["Ridge at dawn", "Lake path", "Old mill"], _photos);
        Assert.Null(cut.Tb().DropZone("Cover").Item);
        announcer.WaitForAssertion(() => Assert.Equal("Pick a photo of a trail.",
            announcer.FindAll("[role=status] p").Last().TextContent));
    }

    [Fact]
    public async Task Drop_ShouldBeRefused_WhenTheZoneIsDisabled()
    {
        var cut = RenderDesk(disabled: true);

        var check = await cut.InvokeAsync(() => ListEvents().OnDragOverList(Key(cut, "Lake path"), "cover", null,
            TreeMovePosition.After));
        await cut.InvokeAsync(() => ListEvents().OnDropList(Key(cut, "Lake path"), "cover", null,
            TreeMovePosition.After));

        Assert.False(check.Allowed);
        Assert.Empty(_moves);
        Assert.Equal("true", cut.Find(".tb-drop-zone").GetAttribute("aria-disabled"));
    }

    [Fact]
    public async Task Menu_ShouldOfferTheZoneByItsLabelAndMoveTheItemIntoIt_WhenChosen()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderDesk();
        var choice = cut.DrawMenus().FindAll(".tb-sortable [data-part=item]")[0].QuerySelectorAll("[role=menuitem]")
            .Single(item => item.GetAttribute("data-list") == "Cover");
        Assert.Equal("Move to Cover", choice.TextContent.Trim());

        await choice.ClickAsync(new MouseEventArgs { Detail = 1 });

        Assert.Equal([new("Ridge at dawn", 0, 0) { FromList = "photos", ToList = "cover" }], _moves);
        Assert.Equal("Ridge at dawn", cut.Tb().DropZone("Cover").Item);
        announcer.WaitForAssertion(() => Assert.Equal("Ridge at dawn moved to Cover.",
            announcer.FindAll("[role=status] p").Last().TextContent));
    }

    [Fact]
    public async Task Menu_ShouldSayWhyAndKeepTheItem_WhenAcceptsRefusesIt()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderDesk(accepts: _ => MoveCheck.Refuse("The cover is locked."));

        await cut.Tb().Sortable("Photos").MoveToListAsync("Lake path", "Cover");

        Assert.Empty(_moves);
        Assert.Equal(["Ridge at dawn", "Lake path", "Old mill"], _photos);
        announcer.WaitForAssertion(() => Assert.Equal("The cover is locked.",
            announcer.FindAll("[role=status] p").Last().TextContent));
    }

    [Fact]
    public async Task DragToList_ShouldMoveTheItemIntoTheZone_WhenTheSortablesHelperDragsItThere()
    {
        var cut = RenderDesk(held: "Pine trail");

        await cut.Tb().Sortable("Photos").DragToListAsync("Old mill", "Cover");

        Assert.Equal([new("Old mill", 2, 0) { FromList = "photos", ToList = "cover" }], _moves);
        // The app puts the item the zone held back at the end of the list.
        Assert.Equal(["Ridge at dawn", "Lake path", "Pine trail"], _photos);
        Assert.Equal("Old mill", cut.Tb().DropZone("Cover").Item);
    }

    [Fact]
    public async Task MoveCardToList_ShouldRaiseTheZonesOnMove_WhenAKanbanCardIsMovedToTheZonesLabel()
    {
        var cut = Render(builder =>
        {
            builder.OpenComponent<TbKanban<string>>(0);
            builder.AddComponentParameter(1, nameof(TbKanban<string>.AriaLabel), "Trail work");
            builder.AddComponentParameter(2, nameof(TbKanban<string>.Columns), (IReadOnlyList<KanbanColumn<string>>)
                [new("todo", "To do", ["Clear the ridge path"]), new("doing", "Doing", ["Fix the footbridge"])]);
            builder.AddComponentParameter(3, nameof(TbKanban<string>.CardTemplate),
                (RenderFragment<string>)(card => content => content.AddContent(0, card)));
            builder.AddComponentParameter(4, nameof(TbKanban<string>.OnMove),
                EventCallback.Factory.Create<SortableMove<string>>(this, _ => { }));
            builder.AddComponentParameter(5, nameof(TbKanban<string>.MoveGroup), "work");
            builder.AddComponentParameter(6, nameof(TbKanban<string>.MoveListId), "board");
            builder.CloseComponent();

            builder.OpenComponent<TbDropZone<string>>(10);
            builder.AddComponentParameter(11, nameof(TbDropZone<string>.Label), "Trash");
            builder.AddComponentParameter(12, nameof(TbDropZone<string>.MoveGroup), "work");
            builder.AddComponentParameter(13, nameof(TbDropZone<string>.MoveListId), "trash");
            builder.AddComponentParameter(14, nameof(TbDropZone<string>.OnMove),
                EventCallback.Factory.Create<SortableMove<string>>(this, _moves.Add));
            builder.CloseComponent();
        });

        await cut.Tb().Kanban().MoveCardToListAsync("Fix the footbridge", "Trash");

        Assert.Equal([new("Fix the footbridge", 0, 0) { FromList = "board/doing", ToList = "trash" }], _moves);
    }

    [Fact]
    public async Task MoveToList_ShouldRaiseTheListsOnMoveWithTheZoneAsWhereItCameFrom_WhenChosenFromTheHeldItem()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderDesk(held: "Pine trail");

        await cut.Tb().DropZone("Cover").MoveToListAsync("Photos");

        Assert.Equal([new("Pine trail", 0, 3) { FromList = "cover", ToList = "photos" }], _moves);
        Assert.Equal(["Ridge at dawn", "Lake path", "Old mill", "Pine trail"], _photos);
        Assert.Null(cut.Tb().DropZone("Cover").Item);
        announcer.WaitForAssertion(() => Assert.Equal("Pine trail moved to Photos, position 4 of 4.",
            announcer.FindAll("[role=status] p").Last().TextContent));
    }

    [Fact]
    public async Task DragToList_ShouldPutTheHeldItemBeforeTheItemDroppedOn_WhenDraggedOutOfTheZone()
    {
        var cut = RenderDesk(held: "Pine trail");

        await cut.Tb().DropZone("Cover").DragToListAsync("Photos", before: "Lake path");

        Assert.Equal([new("Pine trail", 0, 1) { FromList = "cover", ToList = "photos" }], _moves);
        Assert.Equal(["Ridge at dawn", "Pine trail", "Lake path", "Old mill"], _photos);
    }

    [Fact]
    public async Task Labels_ShouldWordTheAnnouncementAndTheHandle_WhenGiven()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderDesk(held: "Pine trail", labels: new()
        {
            Moved = "{1} now shows {0}.", Handle = "Drag {0}", Hint = "Opens the moves.", MoveToList = "Send to {0}",
        });
        var trigger = cut.Find(".tb-drop-zone [data-part=trigger]");
        Assert.Equal("Drag Pine trail", trigger.GetAttribute("aria-label"));
        Assert.Equal("Opens the moves.", cut.Find($"#{trigger.GetAttribute("aria-describedby")}").TextContent);
        Assert.Contains(cut.DrawMenus().FindAll(".tb-drop-zone [role=menuitem]"),
            item => item.TextContent.Trim() == "Send to Photos");

        await cut.Tb().Sortable("Photos").MoveToListAsync("Lake path", "Cover");

        announcer.WaitForAssertion(() => Assert.Equal("Cover now shows Lake path.",
            announcer.FindAll("[role=status] p").Last().TextContent));
    }

    [Fact]
    public async Task Telemetry_ShouldCountMovesInAndOutAndARefusal_WhenTheZoneHasATelemetryName()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderDesk(accepts: photo => photo == "Old mill" ? MoveCheck.Refuse("Pick a photo of a trail.")
            : MoveCheck.Allow, telemetryName: "cover");

        await cut.Tb().Sortable("Photos").DragToListAsync("Lake path", "Cover");
        await cut.Tb().Sortable("Photos").MoveToListAsync("Old mill", "Cover");
        // Hovering over the zone asks Accepts without counting a refusal.
        await cut.InvokeAsync(() => ListEvents().OnDragOverList(Key(cut, "Old mill"), "cover", null,
            TreeMovePosition.After));
        // A menu item chosen with Enter is a click with no count of presses.
        await cut.DrawMenus().Find(".tb-drop-zone [role=menuitem][data-list=Photos]")
            .ClickAsync(new MouseEventArgs { Detail = 0 });

        Assert.Equal([("move", "pointer"), ("refuse", null), ("move", "keyboard")],
            telemetry.Used("cover").Select(use => (use.Action, use.Input)));
    }

    private IRenderedComponent<Desk> RenderDesk(string? held = null, Func<string, MoveCheck>? accepts = null,
        bool disabled = false, DropZoneLabels? labels = null, string? telemetryName = null) =>
        Render<Desk>(parameters => parameters.Add(desk => desk.Photos, _photos).Add(desk => desk.Moves, _moves)
            .Add(desk => desk.Held, held).Add(desk => desk.Accepts, accepts).Add(desk => desk.Disabled, disabled)
            .Add(desk => desk.Labels, labels ?? new()).Add(desk => desk.TelemetryName, telemetryName));

    private static string Key(IRenderedComponent<Desk> cut, string photo) =>
        cut.FindAll(".tb-sortable [data-part=item]").Single(item => item.TextContent.Contains(photo))
            .GetAttribute("data-key")!;

    // The sortable list renders first, so its script attaches first.
    private SortableEvents ListEvents() =>
        ((DotNetObjectReference<SortableEvents>)JSInterop.Invocations["attachSortable"][0].Arguments[1]!).Value;

    // A list of photos and a cover slot that holds one of them. A photo that comes into the slot takes the place of
    // the one it held, which goes back to the end of the list.
    private sealed class Desk : ComponentBase
    {
        [Parameter]
        public List<string> Photos { get; set; } = [];

        [Parameter]
        public List<SortableMove<string>> Moves { get; set; } = [];

        [Parameter]
        public string? Held { get; set; }

        [Parameter]
        public Func<string, MoveCheck>? Accepts { get; set; }

        [Parameter]
        public bool Disabled { get; set; }

        [Parameter]
        public DropZoneLabels Labels { get; set; } = new();

        [Parameter]
        public string? TelemetryName { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbSortable<string>>(0);
            builder.AddComponentParameter(1, nameof(TbSortable<string>.Items), Photos);
            builder.AddComponentParameter(2, nameof(TbSortable<string>.Label), "Photos");
            builder.AddComponentParameter(3, nameof(TbSortable<string>.MoveGroup), "desk");
            builder.AddComponentParameter(4, nameof(TbSortable<string>.MoveListId), "photos");
            builder.AddComponentParameter(5, nameof(TbSortable<string>.ItemTemplate),
                (RenderFragment<string>)(photo => content => content.AddContent(0, photo)));
            builder.AddComponentParameter(6, nameof(TbSortable<string>.OnMove),
                EventCallback.Factory.Create<SortableMove<string>>(this, Move));
            builder.CloseComponent();

            builder.OpenComponent<TbDropZone<string>>(10);
            builder.AddComponentParameter(11, nameof(TbDropZone<string>.Label), "Cover");
            builder.AddComponentParameter(12, nameof(TbDropZone<string>.MoveGroup), "desk");
            builder.AddComponentParameter(13, nameof(TbDropZone<string>.MoveListId), "cover");
            builder.AddComponentParameter(14, nameof(TbDropZone<string>.Item), Held);
            builder.AddComponentParameter(15, nameof(TbDropZone<string>.Accepts), Accepts);
            builder.AddComponentParameter(16, nameof(TbDropZone<string>.Disabled), Disabled);
            builder.AddComponentParameter(17, nameof(TbDropZone<string>.Labels), Labels);
            builder.AddComponentParameter(18, nameof(TbDropZone<string>.TelemetryName), TelemetryName);
            builder.AddComponentParameter(19, nameof(TbDropZone<string>.EmptyContent),
                (RenderFragment)(content => content.AddContent(0, "Drop a photo here")));
            builder.AddComponentParameter(20, nameof(TbDropZone<string>.OnMove),
                EventCallback.Factory.Create<SortableMove<string>>(this, Move));
            builder.CloseComponent();
        }

        private void Move(SortableMove<string> move)
        {
            Moves.Add(move);
            if (move.ToList == "cover")
            {
                Photos.RemoveAt(move.From);
                if (Held is not null)
                {
                    Photos.Add(Held);
                }

                Held = move.Item;
                return;
            }

            Held = null;
            Photos.Insert(move.To, move.Item);
        }
    }
}
