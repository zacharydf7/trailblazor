using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class TreeReorderTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    private const string Plan = "Trip plan";

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldMoveARowBeforeAnotherAndSaySo_WhenItIsDraggedOntoTheOthersTopEdge(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");

        await page.Tb().Tree(Plan).DragBeforeAsync(["Day 1", "Lake camp"], ["Day 1", "Pine Hollow"]);

        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Trailhead", "Lake camp", "Pine Hollow", "Day 2",
            "Eagle Ridge", "Summit Gate"]);
        await Expect(page.Locator("[data-part=announcer] [role=status] p"))
            .ToHaveTextAsync("Lake camp moved before Pine Hollow.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task IsMovableAsync_ShouldSayWhetherTheUserCanDragTheRow_WhenItemMovableAllowsSome(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");

        var tree = page.Tb().Tree("Packing order");

        Assert.Equal((false, true), (await tree.IsMovableAsync("Tent"), await tree.IsMovableAsync("Map")));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldMoveARowAfterTheBottomHalf_WhenOnlyBeforeAndAfterAreAllowed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Packing order" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        await tree.EvaluateAsync("tree => tree.scrollIntoView({ block: 'center' })");
        var from = (await tree.GetByRole(AriaRole.Treeitem, new() { Name = "Map" }).BoundingBoxAsync())!;
        var to = (await tree.GetByRole(AriaRole.Treeitem, new() { Name = "Tent" }).BoundingBoxAsync())!;

        // Below the middle but well above the bottom edge, which without Inside goes after the row.
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2 - 8, new() { Steps = 2 });
        await page.Mouse.MoveAsync(to.X + to.Width / 2, to.Y + to.Height * 0.7f, new() { Steps = 10 });
        await page.Mouse.UpAsync();

        await Expect(tree.Locator("[role=treeitem] .tb-tree__text"))
            .ToHaveTextAsync(["Tent", "Map", "Stove", "Water"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldFileARowIntoAnotherFromItsEdgeAndSaySo_WhenOnlyInsideIsAllowed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");

        await page.Tb().Tree("Trail files").DragBeforeAsync(["Maps", "Lake map"], ["Permits"]);

        await Expect(page.GetByRole(AriaRole.Tree, new() { Name = "Trail files" })
                .Locator("[role=treeitem] .tb-tree__text"))
            .ToHaveTextAsync(["Maps", "Ridge map", "Permits", "Fishing permit", "Lake map"]);
        await Expect(page.Locator("[data-part=announcer] [role=status] p"))
            .ToHaveTextAsync("Lake map filed under Permits.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldDropAfterAFileAndIntoAFolder_WhenItemMovePositionsTellThemApart(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Trip documents" });
        var rows = tree.Locator("[role=treeitem] .tb-tree__text");
        await Expect(rows).ToHaveTextAsync(["Maps", "Ridge map", "Budget", "Packing list", "Notes"]);

        // Just below a file's middle, where a folder would take the row into it.
        await DropAsync("Notes", "Budget", 0.6f);
        await Expect(rows).ToHaveTextAsync(["Maps", "Ridge map", "Budget", "Notes", "Packing list"]);

        await DropAsync("Notes", "Maps", 0.6f);
        await Expect(rows).ToHaveTextAsync(["Maps", "Ridge map", "Notes", "Budget", "Packing list"]);
        await Expect(tree.GetByRole(AriaRole.Treeitem, new() { Name = "Notes" })).ToHaveAttributeAsync("aria-level", "2");

        async Task DropAsync(string row, string onto, float at)
        {
            await Expect(tree).ToHaveAttributeAsync("data-ready", "");
            await tree.EvaluateAsync("tree => tree.scrollIntoView({ block: 'center' })");
            var from = (await tree.Locator($"[data-text='{row}']").BoundingBoxAsync())!;
            var to = (await tree.Locator($"[data-text='{onto}']").BoundingBoxAsync())!;
            await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2 - 8, new() { Steps = 2 });
            await page.Mouse.MoveAsync(to.X + to.Width / 2, to.Y + to.Height * at, new() { Steps = 10 });
            await page.Mouse.UpAsync();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldMoveARowWithinABranch_WhenDraggedByPathsInsideIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");

        await page.Tb().Tree(Plan).Branch("Day 1").DragBeforeAsync(["Lake camp"], ["Pine Hollow"]);

        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Trailhead", "Lake camp", "Pine Hollow", "Day 2",
            "Eagle Ridge", "Summit Gate"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldMoveARowIntoAnother_WhenItIsDraggedOntoTheOthersMiddle(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");

        await page.Tb().Tree(Plan).DragIntoAsync(["Day 1", "Trailhead"], ["Day 2"]);

        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Pine Hollow", "Lake camp", "Day 2", "Eagle Ridge",
            "Summit Gate", "Trailhead"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldMoveARowAboveTheFirstChild_WhenItIsDraggedOntoAnOpenRowsBottomEdge(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");

        await page.Tb().Tree(Plan).DragAfterAsync(["Day 1", "Lake camp"], ["Day 2"]);

        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Trailhead", "Pine Hollow", "Day 2", "Lake camp",
            "Eagle Ridge", "Summit Gate"]);
        await Expect(page.Locator("[data-part=announcer] [role=status] p"))
            .ToHaveTextAsync("Lake camp moved before Eagle Ridge.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldLetTheNextKeyAndClickThrough_WhenATouchDragEndsWithoutAClick(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        await PlanReadyAsync(page);

        // A finger holds still on Lake camp, then moves onto Trailhead's top edge and lifts; a touch sends no click.
        await Row(page, "Lake camp").EvaluateAsync("""
            async (row, target) => {
                const fire = (type, x, y) => document.elementFromPoint(x, y).dispatchEvent(new PointerEvent(type, {
                    bubbles: true, pointerId: 7, pointerType: 'touch', isPrimary: true, clientX: x, clientY: y,
                    button: type === 'pointermove' ? -1 : 0 }));
                const from = row.getBoundingClientRect();
                const to = target.getBoundingClientRect();
                const x = from.left + from.width / 2;
                fire('pointerdown', x, from.top + from.height / 2);
                await new Promise(resolve => setTimeout(resolve, 400));
                fire('pointermove', x, to.top + 2);
                await new Promise(resolve => setTimeout(resolve, 100));
                fire('pointerup', x, to.top + 2);
            }
            """, await Row(page, "Trailhead").ElementHandleAsync());
        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Lake camp", "Trailhead", "Pine Hollow", "Day 2",
            "Eagle Ridge", "Summit Gate"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Add a stop to Day 2 at 1" }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Lake camp", "Trailhead", "Pine Hollow", "Day 2",
            "Stop 8", "Eagle Ridge", "Summit Gate"]);
        await AddAsync(page, "Add a stop to Day 2 at 1");

        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Lake camp", "Trailhead", "Pine Hollow", "Day 2",
            "Stop 9", "Stop 8", "Eagle Ridge", "Summit Gate"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldSelectARowAndMoveNothing_WhenAFingerRestsOnItForAMomentBeforeLifting(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        await PlanReadyAsync(page);

        Assert.True(await SlowTapAsync(Row(page, "Lake camp"), "[role=treeitem]", "data-dragging"));

        // The tap selected the row, as a tap does, and the row was put down where it was.
        await Expect(Row(page, "Lake camp")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Row(page, "Lake camp")).Not.ToHaveAttributeAsync("data-dragging", "");
        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Trailhead", "Pine Hollow", "Lake camp", "Day 2",
            "Eagle Ridge", "Summit Gate"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldOpenAClosedRow_WhenADragRestsOnIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        await PlanReadyAsync(page);
        await Row(page, "Day 2").FocusAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Row(page, "Day 2")).ToHaveAttributeAsync("aria-expanded", "false");
        var from = (await Row(page, "Pine Hollow").BoundingBoxAsync())!;
        var to = (await Row(page, "Day 2").BoundingBoxAsync())!;

        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(to.X + to.Width / 2, to.Y + to.Height / 2, new() { Steps = 10 });

        await Expect(Row(page, "Day 2")).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldLeaveAClosedRowClosed_WhenADragOnlyPassesOverIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        await PlanReadyAsync(page);
        await Row(page, "Day 2").FocusAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Row(page, "Day 2")).ToHaveAttributeAsync("aria-expanded", "false");
        var from = (await Row(page, "Pine Hollow").BoundingBoxAsync())!;
        var to = (await Row(page, "Day 2").BoundingBoxAsync())!;

        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(to.X + to.Width / 2, to.Y + to.Height / 2, new() { Steps = 10 });
        await page.Mouse.MoveAsync(to.X + to.Width / 2, to.Y - to.Height, new() { Steps = 4 });
        await page.WaitForTimeoutAsync(800);

        Assert.Equal("false", await Row(page, "Day 2").GetAttributeAsync("aria-expanded"));
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldShowWhyAndMoveNothing_WhenARowIsDraggedIntoOneThatCantHoldIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        var tree = await PlanReadyAsync(page);
        var from = (await Row(page, "Pine Hollow").BoundingBoxAsync())!;
        var to = (await Row(page, "Trailhead").BoundingBoxAsync())!;

        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(to.X + to.Width / 2, to.Y + to.Height / 2, new() { Steps = 10 });

        await Expect(Row(page, "Trailhead")).ToHaveAttributeAsync("data-drop-refused", "");
        await Expect(tree.Locator("[data-part=drop-reason]")).ToHaveTextAsync("A stop can't hold stops.");
        await page.Mouse.UpAsync();
        await Expect(tree.Locator("[data-drop]")).ToHaveCountAsync(0);
        await Expect(page.Locator("[data-part=announcer] [role=status] p"))
            .ToHaveTextAsync("A stop can't hold stops.");
        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Trailhead", "Pine Hollow", "Lake camp", "Day 2",
            "Eagle Ridge", "Summit Gate"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldShowWhyAMoveIsRefused_WhenItHadNoRowsAsItsScriptAttached(string browser)
    {
        var page = await OpenAsync(browser, "/tree-starts-empty");
        await Expect(page.Locator(".tb-tree")).ToHaveAttributeAsync("data-ready", "");
        await page.GetByRole(AriaRole.Button, new() { Name = "Add stops" }).ClickAsync();
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Stops" });
        var from = (await tree.GetByRole(AriaRole.Treeitem, new() { Name = "Summit" }).BoundingBoxAsync())!;
        var to = (await tree.GetByRole(AriaRole.Treeitem, new() { Name = "Trailhead" }).BoundingBoxAsync())!;

        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(to.X + to.Width / 2, to.Y + to.Height / 2, new() { Steps = 10 });

        await Expect(tree.Locator("[data-part=drop-reason]")).ToHaveTextAsync("These stops stay put.");
        await page.Mouse.UpAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveMenu_ShouldTurnOffEveryMove_WhenCanMoveRefusesThemAll(string browser)
    {
        var page = await OpenAsync(browser, "/tree-starts-empty");
        await Expect(page.Locator(".tb-tree")).ToHaveAttributeAsync("data-ready", "");
        await page.GetByRole(AriaRole.Button, new() { Name = "Add stops" }).ClickAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Move Lake camp" }).ClickAsync();

        var moves = page.GetByRole(AriaRole.Menu).GetByRole(AriaRole.Menuitem);
        await Expect(moves).ToHaveCountAsync(4);
        foreach (var move in await moves.AllAsync())
        {
            await Expect(move).ToHaveAttributeAsync("aria-disabled", "true");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldDropOnTheRowUnderAnInsertSlot_WhenTheSlotsTakeThePointerAsOnATouchScreen(
        string browser)
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenAsync(browser, "/examples/tree-view");
        // A touch screen keeps the slots taking the pointer; a rule in the library's own layer stands in for it here.
        await page.AddStyleTagAsync(new()
        {
            Content = "@layer tb.components { .tb-tree__insert { opacity: 1; clip-path: none; } }",
        });
        await PlanReadyAsync(page);
        await Row(page, "Pine Hollow").EvaluateAsync("row => row.scrollIntoView({ block: 'center' })");
        var slot = (await page.GetByRole(AriaRole.Button, new() { Name = "Add a stop to Day 1 at 2" })
            .BoundingBoxAsync())!;
        var from = (await Row(page, "Lake camp").BoundingBoxAsync())!;
        var to = (await Row(page, "Pine Hollow").BoundingBoxAsync())!;

        // The slot below Trailhead lies over Pine Hollow's top edge, where the drag ends.
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(slot.X + slot.Width / 2, to.Y + 3, new() { Steps = 10 });
        await page.Mouse.UpAsync();

        await Expect(page.Locator("[data-part=announcer] [role=status] p").Last)
            .ToHaveTextAsync("Lake camp moved before Pine Hollow.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldDropNothing_WhenEscapeIsPressedDuringADrag(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        await PlanReadyAsync(page);
        var from = (await Row(page, "Lake camp").BoundingBoxAsync())!;
        var to = (await Row(page, "Trailhead").BoundingBoxAsync())!;

        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(to.X + to.Width / 2, to.Y + 2, new() { Steps = 10 });
        await Expect(Row(page, "Trailhead")).ToHaveAttributeAsync("data-drop", "before");
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        await Expect(page.Locator("[data-drop], [data-dragging]")).ToHaveCountAsync(0);
        // A later move the server applies after it shows the canceled drag never dropped.
        await page.Tb().Tree(Plan).DragIntoAsync(["Day 1", "Trailhead"], ["Day 2"]);

        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Pine Hollow", "Lake camp", "Day 2", "Eagle Ridge",
            "Summit Gate", "Trailhead"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldMoveTheFocusedRowAndKeepFocusOnIt_WhenAltShiftAndAnArrowArePressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        var pine = Row(page, "Pine Hollow");
        await PlanReadyAsync(page);
        await pine.FocusAsync();

        await page.Keyboard.PressAsync("Alt+Shift+ArrowDown");
        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Trailhead", "Lake camp", "Pine Hollow", "Day 2",
            "Eagle Ridge", "Summit Gate"]);
        await Expect(pine).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Alt+Shift+ArrowLeft");

        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Trailhead", "Lake camp", "Pine Hollow", "Day 2",
            "Eagle Ridge", "Summit Gate"]);
        await Expect(page.Locator("[data-part=announcer] [role=status] p").Last)
            .ToHaveTextAsync("A stop belongs in a day.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldMoveTheRowAndFocusIt_WhenAMoveIsChosenFromItsHandlesMenuWithTheKeyboard(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        var pine = Row(page, "Pine Hollow");
        await PlanReadyAsync(page);
        await pine.FocusAsync();

        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Move Pine Hollow" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Move up" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");

        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Trailhead", "Lake camp", "Pine Hollow", "Day 2",
            "Eagle Ridge", "Summit Gate"]);
        await Expect(pine).ToBeFocusedAsync();
        await Expect(page.Locator("[data-part=announcer] [role=status] p").Last)
            .ToHaveTextAsync("Pine Hollow moved after Lake camp.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TreeLocator_ShouldMoveARowAndLeaveTheSelection_WhenMoveUpIsChosenFromItsHandle(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        await PlanReadyAsync(page);

        await page.Tb().Tree(Plan).MoveUpAsync("Day 1", "Lake camp");

        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Trailhead", "Lake camp", "Pine Hollow", "Day 2",
            "Eagle Ridge", "Summit Gate"]);
        await Expect(Row(page, "Lake camp")).Not.ToHaveAttributeAsync("aria-selected", "true");
        await Expect(page.Locator("[data-part=announcer] [role=status] p").Last)
            .ToHaveTextAsync("Lake camp moved before Pine Hollow.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldMirrorTheArrowKeys_WhenItIsLaidOutRightToLeft(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        var tree = await PlanReadyAsync(page);
        await tree.EvaluateAsync("tree => tree.dir = 'rtl'");
        var day = Row(page, "Day 1");
        await day.FocusAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(day).ToHaveAttributeAsync("aria-expanded", "false");
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(day).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Row(page, "Trailhead")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(day).ToBeFocusedAsync();
        await Row(page, "Pine Hollow").FocusAsync();
        await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");

        await Expect(page.Locator("[data-part=announcer] [role=status] p").Last)
            .ToHaveTextAsync("A stop belongs in a day.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldKeepFocusOnTheMovedRow_WhenItLeavesThePageUntilItsNewParentLoadsAgain(string browser)
    {
        var page = await OpenAsync(browser, "/tree-load-move");
        var tree = page.Tb().Tree("Places");
        await tree.ExpandAsync("North");
        await tree.ExpandAsync("North", "Ridge");
        var rows = page.GetByRole(AriaRole.Tree, new() { Name = "Places" }).GetByRole(AriaRole.Treeitem);
        await rows.Filter(new() { HasText = "Summit" }).FocusAsync();

        await page.Keyboard.PressAsync("Alt+Shift+ArrowLeft");

        await Expect(rows).ToHaveTextAsync(["North", "Ridge", "Gate", "Pass"]);
        await Expect(rows).ToHaveTextAsync(["North", "Ridge", "Gate", "Summit", "Pass"]);
        await Expect(rows.Filter(new() { HasText = "Summit" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldLeaveFocusInAnotherField_WhenTheUserGoesThereWhileMovedAndRenamedRowsLoadAgain(
        string browser)
    {
        var page = await OpenAsync(browser, "/tree-load-move");
        var tree = page.Tb().Tree("Places");
        await tree.ExpandAsync("North");
        await tree.ExpandAsync("North", "Ridge");
        var rows = page.GetByRole(AriaRole.Tree, new() { Name = "Places" }).GetByRole(AriaRole.Treeitem);
        var notes = page.GetByLabel("Notes");
        await rows.Filter(new() { HasText = "Summit" }).FocusAsync();
        await page.Keyboard.PressAsync("Alt+Shift+ArrowLeft");
        await Expect(rows).ToHaveTextAsync(["North", "Ridge", "Gate", "Pass"]);

        await notes.ClickAsync();

        await Expect(rows).ToHaveTextAsync(["North", "Ridge", "Gate", "Summit", "Pass"]);
        await Expect(notes).ToBeFocusedAsync();
        await rows.Filter(new() { HasText = "Pass" }).FocusAsync();
        await page.Keyboard.PressAsync("F2");
        var box = rows.GetByRole(AriaRole.Textbox);
        await Expect(box).ToBeFocusedAsync();
        await box.FillAsync("Saddle");
        await box.PressAsync("Enter");

        await notes.ClickAsync();

        await Expect(rows).ToHaveTextAsync(["North", "Ridge", "Gate", "Summit", "Saddle"]);
        await Expect(notes).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldAddAStopWhereItsSlotSays_WhenTheSlotsButtonIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");

        await AddAsync(page, "Add a stop to Day 1 at 2");

        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Trailhead", "Stop 8", "Pine Hollow", "Lake camp",
            "Day 2", "Eagle Ridge", "Summit Gate"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldAddAfterAnOpenRow_WhenTheSlotForItsLevelBelowItsLastRowIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        await PlanReadyAsync(page);
        var day = page.GetByRole(AriaRole.Button, new() { Name = "Add a day at 2" });
        var stop = page.GetByRole(AriaRole.Button, new() { Name = "Add a stop to Day 1 at 4" });

        // The slot after the open day starts at the day's level, left of the one after its last stop.
        var dayBox = (await day.BoundingBoxAsync())!;
        var stopBox = (await stop.BoundingBoxAsync())!;
        Assert.True(dayBox.X + dayBox.Width <= stopBox.X, $"{dayBox.X}+{dayBox.Width} overlaps {stopBox.X}");
        await AddAsync(page, "Add a day at 2");

        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Trailhead", "Pine Hollow", "Lake camp", "Day 8", "Day 2",
            "Eagle Ridge", "Summit Gate"]);
        await Expect(Row(page, "Day 8")).ToHaveAttributeAsync("aria-level", "1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldDropAfterAnOpenRow_WhenDraggedOntoItsLastRowsBottomEdgeAtItsLevel(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");

        await page.Tb().Tree(Plan).DragAfterBranchAsync(["Day 1"], ["Day 2"]);

        await Expect(Rows(page)).ToHaveTextAsync(["Day 2", "Eagle Ridge", "Summit Gate", "Day 1", "Trailhead",
            "Pine Hollow", "Lake camp"]);
        await Expect(page.Locator("[data-part=announcer] [role=status] p"))
            .ToHaveTextAsync("Day 1 moved after Day 2.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldDropAfterTheMiddleOpenRow_WhenThePointerIsUnderItsIndentOnTheLastRow(string browser)
    {
        var page = await OpenAsync(browser, "/tree-drop-levels");
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Levels" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        var trailhead = tree.Locator("[role=treeitem][data-text='Trailhead']");
        var from = (await tree.Locator("[role=treeitem][data-text='Camp']").BoundingBoxAsync())!;
        var to = (await trailhead.BoundingBoxAsync())!;
        var indent = await trailhead.EvaluateAsync<float>(
            "row => parseFloat(getComputedStyle(row).paddingInlineStart) / 2");

        // In Day 1's indent band: past Trip's indent, short of Trailhead's.
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2 - 8, new() { Steps = 2 });
        await page.Mouse.MoveAsync(to.X + indent * 1.5f, to.Y + to.Height * 0.9f, new() { Steps = 10 });
        await Expect(trailhead).ToHaveAttributeAsync("data-drop-level", "1");
        await page.Mouse.UpAsync();

        await Expect(page.GetByTestId("moved")).ToHaveTextAsync("Camp After Day 1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragAfterBranchAsync_ShouldDropAfterTheMiddleOpenRow_WhenTheTreeRunsRightToLeft(string browser)
    {
        var page = await OpenAsync(browser, "/tree-drop-levels");
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");

        await page.Tb().Tree("Levels").DragAfterBranchAsync(["Camp"], ["Trip", "Day 1"]);

        await Expect(page.GetByTestId("moved")).ToHaveTextAsync("Camp After Day 1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldSelectTheRowAndAddNothing_WhenTheRowsTextIsClickedAtItsLowerEdge(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        await PlanReadyAsync(page);
        var text = (await Row(page, "Trailhead").Locator(".tb-tree__text").BoundingBoxAsync())!;

        // The slot below Trailhead starts where its text does.
        await page.Mouse.MoveAsync(text.X + 2, text.Y + text.Height / 2);
        await page.Mouse.ClickAsync(text.X + 2, text.Y + text.Height - 1);

        await Expect(Row(page, "Trailhead")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Trailhead", "Pine Hollow", "Lake camp", "Day 2",
            "Eagle Ridge", "Summit Gate"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldShowAnInsertSlotOnlyOnTheRowsEdge_WhenThePointerIsOverTheRow(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view", new() { ReducedMotion = ReducedMotion.Reduce });
        await PlanReadyAsync(page);
        var row = (await Row(page, "Trailhead").BoundingBoxAsync())!;
        var button = page.GetByRole(AriaRole.Button, new() { Name = "Add a stop to Day 1 at 2" });
        var slot = page.Locator("[data-part=insert]").Filter(new() { Has = button });
        var box = (await button.BoundingBoxAsync())!;
        var middle = box.X + box.Width / 2;
        var buttonTop = box.Y + 2;

        await page.Mouse.MoveAsync(middle, row.Y + row.Height / 2);
        Assert.False(await page.EvaluateAsync<bool>(FormattableString.Invariant(
            $"() => !!document.elementFromPoint({middle}, {buttonTop}).closest('[data-part=insert]')")),
            "Over the row, the hidden button's top shouldn't take the pointer.");
        await Expect(slot).ToHaveCSSAsync("opacity", "0");
        await page.Mouse.MoveAsync(middle, row.Y + row.Height);

        await Expect(slot).ToHaveCSSAsync("opacity", "1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldReachTheFirstChildsSlotWithTab_WhenAnEmptyParentIsOpen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view", new() { ReducedMotion = ReducedMotion.Reduce });
        await PlanReadyAsync(page);
        await AddAsync(page, "Add a day at 1");
        await Row(page, "Day 8").Locator("[data-part=toggle]").ClickAsync();
        await Expect(Row(page, "Day 8")).ToHaveAttributeAsync("aria-expanded", "true");
        var slot = page.GetByRole(AriaRole.Button, new() { Name = "Add a stop to Day 8 at 1" });

        // Tab from the row passes its move handle and the slot above the first row on the way.
        await Row(page, "Day 8").FocusAsync();
        for (var press = 0; press < 4 && !await slot.EvaluateAsync<bool>("button => button === document.activeElement");
            press++)
        {
            await page.Keyboard.PressAsync("Tab");
        }

        await Expect(slot).ToBeFocusedAsync();
        await Expect(page.Locator("[data-part=insert]").Filter(new() { Has = slot })).ToHaveCSSAsync("opacity", "1");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Rows(page)).ToHaveTextAsync(["Day 8", "Stop 9", "Day 1", "Trailhead", "Pine Hollow", "Lake camp",
            "Day 2", "Eagle Ridge", "Summit Gate"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldHideAnInsertSlot_WhenThePointerLeavesAfterItsButtonWasClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view", new() { ReducedMotion = ReducedMotion.Reduce });
        Assert.SkipWhen(await page.EvaluateAsync<bool>("() => matchMedia('(any-pointer: coarse)').matches"),
            "This machine has a touch screen, so the focused row's slots show.");
        await PlanReadyAsync(page);

        await AddAsync(page, "Add a stop to Day 1 at 2");
        await page.Mouse.MoveAsync(1, 1);

        await WaitForFadesAsync(page);
        Assert.Empty(await page.Locator("[data-part=insert]").EvaluateAllAsync<string[]>(
            "slots => slots.filter(slot => getComputedStyle(slot).opacity !== '0').map(slot => slot.textContent)"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldShowAnInsertSlot_WhenItsButtonHasKeyboardFocus(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view", new() { ReducedMotion = ReducedMotion.Reduce });
        await PlanReadyAsync(page);
        var button = page.GetByRole(AriaRole.Button, new() { Name = "Add a stop to Day 1 at 2" });

        // With no press on the page yet, a script's focus counts as keyboard focus.
        await button.FocusAsync();

        Assert.True(await button.EvaluateAsync<bool>("button => button.matches(':focus-visible')"));
        await Expect(page.Locator("[data-part=insert]").Filter(new() { Has = button })).ToHaveCSSAsync("opacity", "1");
    }

    [Fact]
    public async Task OwnMoveButton_ShouldKeepFocus_WhenItsStepReachesAnEnd()
    {
        var page = await OpenAsync("chromium", "/examples/tree-view/own-move-buttons");
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Hike plan" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        var up = tree.GetByRole(AriaRole.Button, new() { Name = "Move Cross the creek up" });
        await up.FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(tree.Locator("[role=treeitem] .tb-tree__text")).ToHaveTextAsync(["Cross the creek",
            "Park at the trailhead", "Climb to the saddle", "Rest"]);
        await Expect(up).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(up).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Tree_ShouldSelectTheRowAndAddNothing_WhenAHiddenSlotsEdgeIsTappedOnATouchScreen()
    {
        var page = await OpenAsync("chromium", "/examples/tree-view", new() { IsMobile = true, HasTouch = true });
        await PlanReadyAsync(page);
        var row = (await Row(page, "Trailhead").BoundingBoxAsync())!;
        var box = (await page.GetByRole(AriaRole.Button, new() { Name = "Add a stop to Day 1 at 2" })
            .BoundingBoxAsync())!;

        await page.Touchscreen.TapAsync(box.X + box.Width / 2, row.Y + row.Height - 2);

        await Expect(Row(page, "Trailhead")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Rows(page)).ToHaveTextAsync(["Day 1", "Trailhead", "Pine Hollow", "Lake camp", "Day 2",
            "Eagle Ridge", "Summit Gate"]);
    }

    private static Task AddAsync(IPage page, string slot) =>
        page.GetByRole(AriaRole.Button, new() { Name = slot }).ClickAsync();

    // The page holds every section, so the pointer has to bring this one into view to reach it.
    private static async Task<ILocator> PlanReadyAsync(IPage page)
    {
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = Plan });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        await tree.ScrollIntoViewIfNeededAsync();
        return tree;
    }

    private static ILocator Rows(IPage page) =>
        page.GetByRole(AriaRole.Tree, new() { Name = Plan }).Locator("[role=treeitem] .tb-tree__text");

    private static ILocator Row(IPage page, string text) =>
        page.GetByRole(AriaRole.Tree, new() { Name = Plan }).Locator($"[role=treeitem][data-text='{text}']");
}
