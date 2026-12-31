namespace Trailblazor.BrowserTests;

// Text typed in one direction on a page that runs in the other. No script can ask where a letter is drawn in a text box,
// so each box is compared with how it looks once it's told outright which way its text runs.
public class TextDirectionTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Arabic = "مرحبا بالعالم!";
    private const string English = "Hello, trail!";
    private const string Phone = "+966 12 345-6.";

    private async Task<IPage> OpenAsync(string browser, bool rightToLeft)
    {
        var page = await OpenAsync(browser, "/text-direction");
        await page.EvaluateAsync("dir => document.documentElement.dir = dir", rightToLeft ? "rtl" : "ltr");
        return page;
    }

    // A text area's resize corner and uneven padding change sides with its dir attribute, so both looks go without.
    private static async Task<byte[]> LookAsync(ILocator input, string style = "", string? dir = null)
    {
        await input.EvaluateAsync("""
            (input, [style, dir]) => {
                input.blur();
                input.style.cssText = `resize: none; padding: 4px; ${style}`;
                if (dir) input.dir = dir; else input.removeAttribute('dir');
            }
            """, new[] { style, dir });
        return await input.ScreenshotAsync();
    }

    public static TheoryData<string, string, bool, string, string, string> Texts => new(
        from browser in AllBrowsers.Names
        from text in new[]
        {
            // On a left-to-right page, right-to-left text starts on the right.
            ("Note", false, Arabic, "rtl", "text-align: right"),
            ("Story", false, Arabic, "rtl", "text-align: right"),
            // On a right-to-left page, everything keeps to the right, digits included.
            ("Note", true, English, "ltr", "text-align: right"),
            ("Story", true, English, "ltr", "text-align: right"),
            ("Note", true, Phone, "ltr", "text-align: right"),
            // The app's alignment goes by the page.
            ("Code", false, Arabic, "rtl", "text-align: right"),
            ("Code", true, Phone, "ltr", "text-align: left"),
        }
        select (browser, text.Item1, text.Item2, text.Item3, text.Item4, text.Item5));

    [Theory, MemberData(nameof(Texts))]
    public async Task Text_ShouldRunTheWayItsFirstLetterDoes_WhenThePageRunsTheOtherWay(string browser, string label,
        bool rightToLeft, string text, string direction, string alignment)
    {
        var page = await OpenAsync(browser, rightToLeft);
        var input = page.GetByLabel(label);
        await input.FillAsync(text);

        var look = await LookAsync(input);

        Assert.Equal(await LookAsync(input, alignment, direction), look);
        Assert.NotEqual(await LookAsync(input, "unicode-bidi: normal"), look);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Placeholder_ShouldStillShow_WhenAnEmptyFieldIsOnARightToLeftPage(string browser)
    {
        var page = await OpenAsync(browser, rightToLeft: true);
        var input = page.GetByLabel("Place");

        var look = await LookAsync(input);

        Assert.Equal(await LookAsync(input, "unicode-bidi: normal"), look);
        await input.EvaluateAsync("input => input.placeholder = ''");
        Assert.NotEqual(await LookAsync(input), look);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Text_ShouldRunTheAppsWay_WhenTheFieldHasADirectionOfItsOwn(string browser)
    {
        var page = await OpenAsync(browser, rightToLeft: true);
        var input = page.GetByLabel("Path");
        await input.FillAsync(Arabic);

        Assert.Equal(await LookAsync(input, "unicode-bidi: normal"), await LookAsync(input));
    }
}
