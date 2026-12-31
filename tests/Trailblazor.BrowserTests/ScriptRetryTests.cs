using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class ScriptRetryTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOpenOnceItsScriptArrives_WhenTheBrowserCouldntLoadItAtFirst(string browser)
    {
        // Over a circuit, an error that nothing handles would end the session.
        var page = await OpenAsync(browser, "/menu-on-use?mode=server");
        var asked = new List<string>();
        await page.RouteAsync(new Regex(@"/menu(\.\w+)?\.js"), route =>
        {
            asked.Add(new Uri(route.Request.Url).Query);
            return asked.Count < 3 ? route.FulfillAsync(new() { Status = 503 }) : route.ContinueAsync();
        });

        await page.Tb().Menu("More").ChooseAsync("Share");

        // An older browser never asks for a failed address again, so each try has its own.
        Assert.Equal(["", "?retry=1", "?retry=2"], asked);
    }

    public static TheoryData<string, string, string> LateScripts => new(from browser in AllBrowsers.Names
        from late in new[]
        {
            ("text-mask", "input.tb-field__input[data-ready]"), ("rich-text-editor", "[contenteditable][data-ready]"),
            ("dismissable-layer", ".tb-overlay[data-ready]"),
        }
        select (browser, late.Item1, late.Item2));

    [Theory, MemberData(nameof(LateScripts))]
    public async Task Component_ShouldLeaveThePageWorking_WhenItGoesBeforeItsScriptArrives(string browser,
        string script, string ready)
    {
        var (page, held) = await OpenWithAScriptHeldAsync(browser, "/late-scripts?mode=server", $"**/{script}*.js");
        var toggle = page.GetByRole(AriaRole.Button, new() { Name = "Show or hide" });

        await toggle.ClickAsync();
        await Expect(page.GetByLabel("Phone")).ToHaveCountAsync(0);
        await toggle.ClickAsync();
        held.SetResult();

        // The one shown again gets the script, and the session goes on.
        await Expect(page.Locator(ready)).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Button, new() { Name = "Count" }).ClickAsync();
        await Expect(page.GetByTestId("clicks")).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldShowItsItemsAfterAWhile_WhenItsScriptDoesntArrive(string browser)
    {
        var (page, _) = await OpenWithAScriptHeldAsync(browser, "/late-scripts?mode=server", "**/virtual-list*.js");
        var first = page.GetByText("Sighting 0", new() { Exact = true });

        await Expect(first).ToBeHiddenAsync();
        await Expect(first).ToBeVisibleAsync(new() { Timeout = 10_000 });
    }
}
