using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class LeaveGuardTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldAskInTheApp_WhenALinkIsClickedWithUnsavedChanges(string browser)
    {
        var page = await OpenAsync(browser, "/leave-guard");
        await page.Tb().TextField("Trail").EnterAsync("Creek path");
        var link = page.GetByRole(AriaRole.Link, new() { Name = "Other page" });

        await link.ClickAsync();
        await page.Tb().Dialog("Leave this page?").ChooseAsync("Stay");
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Trail" })).ToHaveValueAsync("Creek path");
        await link.ClickAsync();
        await page.Tb().Dialog("Leave this page?").ChooseAsync("Leave");

        await Expect(page).ToHaveURLAsync(new Regex("/read-only$"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldAskThroughTheBrowser_WhenThePageClosesWithUnsavedChanges(string browser)
    {
        var page = await OpenAsync(browser, "/leave-guard");
        await page.Tb().TextField("Trail").EnterAsync("Creek path");

        // The page cancels the browser's leaving in every browser, once Blazor has turned its prompt on, though
        // Playwright's WebKit shows no prompt for it.
        await page.WaitForFunctionAsync("""
            () => {
                const leaving = new Event('beforeunload', { cancelable: true });
                window.dispatchEvent(leaving);
                return leaving.defaultPrevented;
            }
            """);
        Assert.SkipWhen(browser == "webkit", "Playwright's WebKit shows no beforeunload prompt on close or reload.");
        var asked = new TaskCompletionSource<string>();
        page.Dialog += (_, dialog) =>
        {
            asked.TrySetResult(dialog.Type);
            _ = dialog.DismissAsync();
        };
        _ = page.CloseAsync(new() { RunBeforeUnload = true });

        Assert.Equal("beforeunload", await asked.Task.WaitAsync(TimeSpan.FromSeconds(10),
            Xunit.TestContext.Current.CancellationToken));
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Trail" })).ToHaveValueAsync("Creek path");
    }
}
