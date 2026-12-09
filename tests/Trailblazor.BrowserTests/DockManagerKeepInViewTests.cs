using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class DockManagerKeepInViewTests(BrowserFixture fixture) : DockManagerPage(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task KeepInView_ShouldKeepABlockingPanelHoldingTheApp_WhenTheUserTriesToCoverIt(string browser)
    {
        var page = await OpenAsync(browser, "/dock-keep-in-view");
        await Expect(page.Locator(".tb-dock")).ToHaveAttributeAsync("data-ready", "");
        var filling = page.Locator("[data-part=group][data-maximized]");
        await page.GetByRole(AriaRole.Button, new() { Name = "Start" }).ClickAsync();
        var finish = page.GetByRole(AriaRole.Button, new() { Name = "Finish" });
        await Expect(Panel(page, "Notes")).ToHaveAttributeAsync("data-tb-blocked", "");

        // The rows of tabs are usable, but neither another group nor another tab of its own covers the editor. A double
        // click counts as two selects and a maximize.
        await Tab(page, "Notes").DblClickAsync();
        await Expect(page.Locator(".tb-dock")).ToHaveAttributeAsync("data-commits", "3");
        await Expect(filling).ToHaveCountAsync(0);
        await ChangeAsync(page, () => Tab(page, "Draft").ClickAsync(new() { Force = true }));
        await Expect(Tab(page, "Editor")).ToHaveAttributeAsync("aria-selected", "true");
        // A helper says why it can't, where the click itself would wait until it timed out.
        var kept = "The dock doesn't allow this for \"{0}\", since it would take a panel with KeepInView out of view.";
        Assert.Equal(string.Format(kept, "Draft"), (await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Dock().SelectAsync("Draft"))).Message);
        Assert.Equal(string.Format(kept, "Notes"), (await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Dock().MaximizeAsync("Notes"))).Message);
        await ChangeAsync(page, () => Tab(page, "Map").ClickAsync());
        await Expect(Panel(page, "Map")).ToHaveAttributeAsync("data-tb-blocked", "");
        await page.GetByRole(AriaRole.Button, new() { Name = "Options for Map" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Maximize" })).ToBeDisabledAsync();
        await page.Keyboard.PressAsync("Escape");

        await finish.ClickAsync();
        await Tab(page, "Map").DblClickAsync();

        await Expect(filling).ToHaveCountAsync(1);
    }
}
