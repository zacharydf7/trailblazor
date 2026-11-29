using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class CopyButtonScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InstallCommand_ShouldReachTheClipboard_WhenCopied(string browser)
    {
        var page = await OpenAsync(browser, "/examples/copy-button/basic");
        // UseFakeBrowserAsync stands in for the clipboard from the next load on, so copying needs no permission.
        await page.UseFakeBrowserAsync();
        await page.ReloadAsync();
        var copy = page.Tb().CopyButton();

        // CopyAsync presses the button and returns the text it copied.
        Assert.Equal("dotnet add package Trailblazor", await copy.CopyAsync());

        Assert.Equal(["dotnet add package Trailblazor"], await page.Tb().Browser.CopiedAsync());
        await Expect(copy.Element).ToHaveTextAsync("Copied");
    }
}
