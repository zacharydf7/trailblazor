using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The menus of events and slots with the app's own items, in a scheduler inside another context menu's area.
public class SchedulerMenuTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    private static ILocator Choir(IPage page) => page.Locator("[data-part=event][data-text=Choir]");

    private static ILocator Slot(IPage page, int slot) => page.Locator($"[role=gridcell][data-slot='{slot}']");

    private static ILocator Item(IPage page, string name) =>
        page.GetByRole(AriaRole.Menuitem, new() { Name = name, Exact = true });

    private async Task<IPage> OpenReadyAsync(string browser, BrowserNewContextOptions? options = null,
        string? slots = null)
    {
        var page = await OpenAsync(browser, $"/scheduler-menu{(slots is null ? "" : $"?slots={slots}")}", options);
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        await Expect(page.Locator(".tb-context-menu[data-ready]")).ToHaveCountAsync(2);
        return page;
    }

    // One menu is open, the one that holds this item, and Escape closes it.
    private static async Task OnlyAsync(IPage page, string item)
    {
        await Expect(Item(page, item)).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Menuitem)).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.GetByRole(AriaRole.Menuitem)).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldBeTheEventsOrTheOneAroundTheScheduler_WhenOpenedOnAnEventOrAnEmptySlot(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await Choir(page).ClickAsync(new() { Button = MouseButton.Right });
        await Expect(Item(page, "Delete Choir")).ToBeFocusedAsync();
        // A right-click on the event's own menu opens no other menu.
        await Item(page, "Delete Choir").ClickAsync(new() { Button = MouseButton.Right });
        await OnlyAsync(page, "Delete Choir");
        await Slot(page, 22).ClickAsync(new() { Button = MouseButton.Right });
        await OnlyAsync(page, "Print");
        await Slot(page, 22).FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await OnlyAsync(page, "Print");
        await Choir(page).FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Item(page, "Delete Choir").PressAsync("Enter");

        // The event is gone, so its slot takes focus.
        await Expect(Choir(page)).ToHaveCountAsync(0);
        await Expect(Slot(page, 18)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldGiveFocusToTheAgenda_WhenItsOnlyEventIsDeleted(string browser)
    {
        var page = await OpenAsync(browser, "/scheduler-menu?agenda=true");
        await Expect(page.Locator(".tb-context-menu[data-ready]")).ToHaveCountAsync(2);
        await Choir(page).FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Item(page, "Delete Choir").PressAsync("Enter");

        await Expect(page.Locator("[data-part=empty]")).ToBeVisibleAsync();
        await Expect(page.Locator("[data-part=agenda]")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task ContextMenu_ShouldOpenTheMenuAroundTheScheduler_WhenTheHelperIsGivenAnEmptySlot()
    {
        var page = await OpenReadyAsync("chromium");

        Assert.Equal(["Print"], await page.Tb().ContextMenu().On(Slot(page, 22)).ItemsAsync());
        Assert.Equal(["Delete Choir"], await page.Tb().ContextMenu().On(Choir(page)).ItemsAsync());
    }

    public static TheoryData<string, string, string, string> SlotMenus => new(
        from browser in AllBrowsers.Names
        from view in new[]
        {
            ("Day", "[data-slot='22']", "Book Jun 15 11:00 to 11:30"),
            ("Month", "[data-date='2026-06-18']", "Book Jun 18"),
            ("Timeline", "[data-date='2026-06-15'][data-slot='20'][data-resource='1']",
                "Book Jun 15 10:00 to 10:30 in Annex"),
        }
        select (browser, view.Item1, view.Item2, view.Item3));

    [Theory, MemberData(nameof(SlotMenus))]
    public async Task SlotMenu_ShouldGetItsSlot_WhenOpenedWithTheMouseOrTheKeys(string browser, string view,
        string cell, string item)
    {
        var page = await OpenReadyAsync(browser, slots: view);
        var slot = page.Locator($"[role=gridcell]{cell}");

        await slot.ClickAsync(new() { Button = MouseButton.Right });
        await OnlyAsync(page, item);
        await Expect(slot).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Expect(Item(page, item)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(slot.Locator("[data-part=event][data-text=Band]")).ToHaveCountAsync(1);
        await Expect(slot).ToBeFocusedAsync();
        // The choir's event has no menu of its own, so the one around the scheduler opens on it, not its slot's.
        await Choir(page).ClickAsync(new() { Button = MouseButton.Right });
        await OnlyAsync(page, "Print");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SlotMenu_ShouldGetEverySlotSelected_WhenOpenedOnOneOfThem(string browser)
    {
        var page = await OpenReadyAsync(browser, slots: "Day");
        var selected = page.Locator("[role=gridcell][aria-selected=true]");

        await Slot(page, 22).HoverAsync();
        await page.Mouse.DownAsync();
        await Slot(page, 25).HoverAsync();
        await page.Mouse.UpAsync();
        await Slot(page, 23).ClickAsync(new() { Button = MouseButton.Right });
        await OnlyAsync(page, "Book Jun 15 11:00 to 13:00");
        await Expect(selected).ToHaveCountAsync(4);
        // Focus that comes from anywhere else, such as a dialog, starts over.
        await Slot(page, 24).FocusAsync();
        await Expect(selected).ToHaveCountAsync(0);

        await Slot(page, 23).PressAsync("Shift+ArrowUp");
        await Slot(page, 26).ClickAsync(new() { Button = MouseButton.Right });
        await OnlyAsync(page, "Book Jun 15 13:00 to 13:30");
        await Expect(selected).ToHaveCountAsync(0);
        await Slot(page, 23).ClickAsync(new() { Button = MouseButton.Right });
        await OnlyAsync(page, "Book Jun 15 11:30 to 12:00");

        await page.Keyboard.PressAsync("Shift+ArrowDown");
        await page.Keyboard.PressAsync("Shift+F10");
        await OnlyAsync(page, "Book Jun 15 11:30 to 12:30");
        await Expect(selected).ToHaveCountAsync(2);
    }

    [Fact]
    public async Task SlotMenu_ShouldKeepTheResource_WhenTheKeysSelectSeveralSlotsOfTheTimeline()
    {
        var page = await OpenReadyAsync("chromium", slots: "Timeline");

        await page.Locator("[data-date='2026-06-15'][data-slot='20'][data-resource='1']")
            .PressAsync("Shift+ArrowRight");
        await page.Keyboard.PressAsync("Shift+F10");

        await OnlyAsync(page, "Book Jun 15 10:00 to 11:00 in Annex");
    }

    // Only Chromium can send a pen's events from Playwright.
    [Fact]
    public async Task SlotMenu_ShouldEndTheDrag_WhenARestingPenOpensIt()
    {
        var page = await OpenReadyAsync("chromium", slots: "Day");
        var pen = await page.Context.NewCDPSessionAsync(page);
        var from = (await Slot(page, 22).BoundingBoxAsync())!;
        var to = (await Slot(page, 25).BoundingBoxAsync())!;
        Task SendAsync(string type, float y) => pen.SendAsync("Input.dispatchMouseEvent", new()
        {
            ["type"] = type, ["pointerType"] = "pen", ["button"] = "left", ["buttons"] = 1, ["clickCount"] = 1,
            ["x"] = from.X + 20, ["y"] = y,
        });

        await SendAsync("mousePressed", from.Y + 5);
        await Expect(Item(page, "Book Jun 15 11:00 to 11:30")).ToBeFocusedAsync();
        await SendAsync("mouseMoved", to.Y + 5);
        await SendAsync("mouseReleased", to.Y + 5);

        await OnlyAsync(page, "Book Jun 15 11:00 to 11:30");
        await Expect(page.Locator("[role=gridcell][aria-selected=true]")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task SlotMenu_ShouldGetEverySlotSelected_WhenAPenRestsOnOneOfThem()
    {
        var page = await OpenReadyAsync("chromium", slots: "Day");
        var pen = await page.Context.NewCDPSessionAsync(page);
        await page.Tb().Scheduler("Hall bookings").SelectAsync(new(2026, 6, 15, 11, 0, 0), new(2026, 6, 15, 13, 0, 0));
        var slot = (await Slot(page, 23).BoundingBoxAsync())!;

        await pen.SendAsync("Input.dispatchMouseEvent", new()
        {
            ["type"] = "mousePressed", ["pointerType"] = "pen", ["button"] = "left", ["buttons"] = 1,
            ["clickCount"] = 1, ["x"] = slot.X + 20, ["y"] = slot.Y + 5,
        });

        await OnlyAsync(page, "Book Jun 15 11:00 to 13:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Selection_ShouldStartOver_WhenFocusComesBackAfterTabLeftTheSlotsMenu(string browser)
    {
        var page = await OpenReadyAsync(browser, slots: "Day");
        var selected = page.Locator("[role=gridcell][aria-selected=true]");
        await page.Tb().Scheduler("Hall bookings").SelectAsync(new(2026, 6, 15, 11, 0, 0), new(2026, 6, 15, 13, 0, 0));
        await Slot(page, 23).ClickAsync(new() { Button = MouseButton.Right });
        await Expect(Item(page, "Book Jun 15 11:00 to 13:00")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);
        await Expect(selected).ToHaveCountAsync(4);
        await Slot(page, 23).FocusAsync();

        await Expect(selected).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task ContextMenu_ShouldOpenTheSlotsMenu_WhenTheHelperIsGivenASlot()
    {
        var page = await OpenReadyAsync("chromium", slots: "Day");
        var menu = page.Tb().ContextMenu("Calendar actions");

        await page.Tb().Scheduler("Hall bookings").SelectAsync(new(2026, 6, 15, 11, 0, 0), new(2026, 6, 15, 12, 0, 0));
        await menu.On(Slot(page, 22)).ChooseAsync("Book Jun 15 11:00 to 12:00");

        Assert.Equal(["Choir", "Band"], await page.Tb().Scheduler("Hall bookings").EventsAsync());
        Assert.Equal(["Print"], await page.Tb().ContextMenu().On(Choir(page)).ItemsAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => menu.On(Choir(page)).ItemsAsync());
        // The bookings cover the middle of the slots they start in, and the band's covers all of its second one, which
        // is still selected.
        Assert.Equal(["Book Jun 15 09:00 to 09:30"], await menu.On(Slot(page, 18)).ItemsAsync());
        Assert.Equal(["Book Jun 15 11:00 to 12:00"], await menu.On(Slot(page, 23)).ItemsAsync());
    }

    // Only Chromium can drive touch from Playwright.
    [Theory]
    [InlineData("Delete Choir", null)]
    [InlineData("Print", null)]
    [InlineData("Book Jun 15 11:00 to 11:30", "Day")]
    public async Task LongPress_ShouldOpenTheMenuOfWhatItRestsOn_WhenAFingerRestsOnAnEventOrASlot(string item,
        string? slots)
    {
        var page = await OpenReadyAsync("chromium", new() { HasTouch = true }, slots);
        var touch = await page.Context.NewCDPSessionAsync(page);
        var box = (await (item == "Delete Choir" ? Choir(page) : Slot(page, 22)).BoundingBoxAsync())!;

        await DialogMoveAndResizeTests.TouchAsync(touch, "touchStart", box.X + box.Width / 2, box.Y + 5);
        await Expect(Item(page, item)).ToBeVisibleAsync();
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);

        await Expect(page.GetByRole(AriaRole.Menuitem)).ToHaveCountAsync(1);
    }
}
