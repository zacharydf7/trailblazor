namespace Trailblazor.BrowserTests;

public class StaticRowsTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldPostEachItemsFields_WhenTheyAreBoundByIndex(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-rows");

        await page.GetByLabel("Find 1").FillAsync("creek");
        await page.GetByLabel("Find 2").FillAsync("ridge");
        await page.GetByLabel("Count 2").FillAsync("3");
        await page.GetByLabel("Whole 2").CheckAsync();
        await page.GetByLabel("Tag").FillAsync("steep");
        await page.GetByLabel("Note").FillAsync("windy");
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("creek 0 False; ridge 3 True; steep; windy");
        await Expect(page.GetByLabel("Find 2")).ToHaveValueAsync("ridge");
    }
}
