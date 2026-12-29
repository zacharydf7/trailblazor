using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class ToneTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToneAsync_ShouldReadEachComponentsTone_WhenAskedByItsHelper(string browser)
    {
        var page = await OpenAsync(browser, "/tones");
        var tb = page.Tb();
        await tb.Button("Delete").ClickAsync();

        Assert.Equal(Tone.Success, await tb.Chip("Open").ToneAsync());
        Assert.Equal(Tone.Danger, await tb.Button("Delete").ToneAsync());
        Assert.Equal(Tone.Secondary, await tb.Button("Export").ToneAsync());
        Assert.Equal(Tone.Danger, await tb.Alert("Bridge out").ToneAsync());
        Assert.Equal(Tone.Warning, await tb.Banner("Maintenance").ToneAsync());
        Assert.Equal(Tone.Info, await tb.Badge("Inbox").ToneAsync());
        Assert.Null(await tb.Badge("Drafts").ToneAsync());
        Assert.Equal(Tone.Warning, await tb.Toasts.ToneAsync("Trail deleted"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Text_ShouldFindPlainTextAndReadItsColor_WhenItIsNeverCut(string browser)
    {
        var page = await OpenAsync(browser, "/tones");
        var updated = page.Tb().Text("Updated today");
        var closed = page.Tb().Text("Closed for repairs");
        var cut = page.Tb().Text("Cedar Flats loop");

        Assert.Equal((true, null), (await updated.IsMutedAsync(), await updated.ToneAsync()));
        Assert.Equal((false, Tone.Danger), (await closed.IsMutedAsync(), await closed.ToneAsync()));
        Assert.Equal((true, true), (await cut.IsMutedAsync(), await cut.IsCutAsync()));
        Assert.False(await updated.IsCutAsync());
        Assert.True(await page.Tb().Text("Pine Hollow by the old mill").IsCutAsync());
        Assert.False(await page.Tb().Text("Creek").IsCutAsync());
        Assert.Equal("Updated today", await updated.FullTextAsync());
        Assert.Equal("Updated today", await updated.ShownTextAsync());
    }
}
