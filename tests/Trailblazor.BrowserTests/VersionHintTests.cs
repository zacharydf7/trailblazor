using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The hint comes from the kit and the page's markup, not the engine, so chromium alone checks it.
public class VersionHintTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Hint = "The page runs";

    private async Task<IPage> OpenAsVersionAsync(string? version, string example = "tabs")
    {
        var page = await OpenAsync("chromium", $"/examples/{example}");
        await page.Locator("[data-part=announcer]").First.EvaluateAsync(
            "(root, version) => version ? root.dataset.tbVersion = version : delete root.dataset.tbVersion", version);
        return page;
    }

    [Theory]
    [InlineData("0.9.0", "The page runs Trailblazor 0.9.0, and this test uses Trailblazor.Testing.Playwright ")]
    [InlineData(null, "The page runs an older Trailblazor, and this test uses Trailblazor.Testing.Playwright ")]
    public async Task Helper_ShouldNameBothVersions_WhenAWaitFailsOnAPageOfAnotherVersion(
        string? version, string expected)
    {
        var page = await OpenAsVersionAsync(version);

        await page.GetByRole(AriaRole.Tablist, new() { Name = "Report sections" })
            .EvaluateAsync("list => list.removeAttribute('data-ready')");

        var missing = await Assert.ThrowsAsync<TimeoutException>(() => page.Tb().Button("Launch").ClickAsync());
        var unmarked = await Assert.ThrowsAsync<PlaywrightException>(
            () => page.Tb().Tabs("Report sections").SelectAsync("Details"));

        Assert.StartsWith("No button named \"Launch\" appeared within 5 seconds.", missing.Message);
        Assert.Contains(expected, missing.Message);
        Assert.Contains(expected, unmarked.Message);
    }

    [Fact]
    public async Task Helper_ShouldNameTheVersionsOnce_WhenAWaitInsideAnotherFails()
    {
        var page = await OpenAsVersionAsync("0.9.0", "text-field");
        var name = page.Tb().TextField("Name");
        await Expect(name.Element).ToBeVisibleAsync();

        // The field leaves while the outer wait reads it, so the read's own wait for the field fails first.
        var reading = name.ExpectTextAsync("Ada");
        await page.WaitForTimeoutAsync(300);
        await name.Element.EvaluateAsync("field => field.remove()");
        var error = await Assert.ThrowsAsync<TimeoutException>(() => reading);

        Assert.Equal(2, error.Message.Split(Hint).Length);
    }

    [Fact]
    public async Task Helper_ShouldSayNothingOfVersions_WhenThePageRunsItsOwn()
    {
        var page = await OpenAsync("chromium", "/examples/tabs");

        var missing = await Assert.ThrowsAsync<TimeoutException>(() => page.Tb().Button("Launch").ClickAsync());

        Assert.DoesNotContain(Hint, missing.Message);
    }
}
