using Deque.AxeCore.Playwright;
using Trailblazor.Testing.Playwright;
using static Trailblazor.BrowserTests.RichTextEditorTests;

namespace Trailblazor.BrowserTests;

public class RichTextEditorCodeTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Build = "<pre><code>dotnet build\ndotnet test</code></pre>";

    // Opens the page with the notes set to this HTML.
    private async Task<(IPage Page, ILocator Notes)> StartAsync(string browser, string html, string text)
    {
        var page = await OpenAsync(browser, "/rich-text-code");
        return (page, await SetAsync(page, html, text));
    }

    // Compares the value whole, since a text assertion reads a line break as a space.
    private static async Task HoldsAsync(ILocator editor, string html) =>
        Assert.Equal(html, await editor.EvaluateAsync<string>("editor => editor.tbHtml()"));

    private static Task<string> SelectedAsync(IPage page) =>
        page.EvaluateAsync<string>("() => getSelection().toString().replaceAll('\\r', '')");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Code_ShouldStartTakeLinesAndEnd_WhenBackticksAndEnterAreTyped(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-code");
        var notes = Editor(page, "Notes");
        await CaretAsync(notes, 0, 0);

        await page.Keyboard.TypeAsync("```sh");
        await page.Keyboard.PressAsync("Enter");
        await HoldsAsync(notes, "<pre><code></code></pre>");
        await page.Tb().Announcements.ExpectAnnouncedAsync("Code block");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await HoldsAsync(notes, "<p>```sh</p>");
        await page.Keyboard.PressAsync("ControlOrMeta+Shift+z");

        await page.Keyboard.TypeAsync("if a < b");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("  run");
        await page.Keyboard.PressAsync("Enter");
        await HoldsAsync(notes, "<pre><code>if a &lt; b\n  run\n\n</code></pre>");
        await page.Keyboard.PressAsync("Enter");
        await page.Tb().Announcements.ExpectAnnouncedAsync("Paragraph");
        await page.Keyboard.TypeAsync("Done");

        const string value = "<pre><code>if a &lt; b\n  run</code></pre><p>Done</p>";
        await HoldsAsync(notes, value);
        await Expect(page.GetByTestId("notes")).ToHaveJSPropertyAsync("textContent", value);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Text_ShouldGoAboveAndBelowCode_WhenUpOrDownIsPressedAtTheEdgeOfTheText(string browser)
    {
        var (page, notes) = await StartAsync(browser, Build, "dotnet build");
        await CaretAsync(notes, 0, Build.Length - "<pre><code></code></pre>".Length);

        await page.Keyboard.PressAsync("ArrowUp");
        await HoldsAsync(notes, Build);
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.TypeAsync("up");
        await HoldsAsync(notes, $"<p>up</p>{Build}");

        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        await HoldsAsync(notes, $"<p>up</p>{Build}");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.TypeAsync("down");
        await HoldsAsync(notes, $"<p>up</p>{Build}<p>down</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task UpAndDown_ShouldMoveThroughTheLinesOfWrappedCode_WhenItIsAllTheText(string browser)
    {
        var line = string.Join(' ', Enumerable.Repeat("dotnet", 60));
        var (page, notes) = await StartAsync(browser, $"<pre><code>{line}</code></pre>", "dotnet");

        // Down from the start goes to the start of the second line, which is also the first one's end.
        await CaretAsync(notes, 0, 0);
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowUp");
        await CaretAsync(notes, 0, line.Length);
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("ArrowDown");

        await HoldsAsync(notes, $"<pre><code>{line}</code></pre>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToolbarButtons_ShouldLookOff_WhenTheyDoNothingWhereTheCaretIs(string browser)
    {
        var (_, notes) = await StartAsync(browser,
            "<ul><li>item</li></ul><table><tbody><tr><td>cell</td></tr></tbody></table><p>text</p>", "text");
        string[] quote = ["Quote", "Bulleted list"], indent = ["Indent", "Outdent"];

        await CaretAsync(notes, 1, 1);
        foreach (var name in quote.Concat(indent)) await OffAsync(name, off: true);
        await CaretAsync(notes, 2, 1);
        foreach (var name in quote) await OffAsync(name, off: false);
        foreach (var name in indent) await OffAsync(name, off: true);
        await CaretAsync(notes, 0, 1);
        foreach (var name in quote.Concat(indent)) await OffAsync(name, off: false);

        Task OffAsync(string name, bool off) => off
            ? Expect(Tool(notes, name)).ToHaveAttributeAsync("aria-disabled", "true")
            : Expect(Tool(notes, name)).Not.ToHaveAttributeAsync("aria-disabled", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Code_ShouldTakeEachParagraphAsALineAndGiveThemBack_WhenItsButtonIsPressedTwice(string browser)
    {
        const string start = "<h2>one</h2><p><strong>tw</strong>o</p><p>three</p>";
        var (page, notes) = await StartAsync(browser, start, "three");
        await SelectAsync(notes, 0, 1, 1, 2);

        await Tool(notes, "Code block").ClickAsync();

        await HoldsAsync(notes, "<pre><code>one\ntwo</code></pre><p>three</p>");
        await Expect(Tool(notes, "Code block")).ToHaveAttributeAsync("aria-pressed", "true");
        Assert.Equal("ne\ntw", await SelectedAsync(page));

        await Tool(notes, "Code block").ClickAsync();

        await HoldsAsync(notes, "<p>one</p><p>two</p><p>three</p>");
        Assert.Matches("^ne\n+tw$", await SelectedAsync(page));
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await HoldsAsync(notes, start);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Code_ShouldLeaveTheNextBlockOut_WhenTheSelectionEndsAtItsStart(string browser)
    {
        var (page, notes) = await StartAsync(browser, "<p>Run this</p><p>a <b>b</b></p><h2>c</h2>", "a b");
        await SelectAsync(notes, 0, 0, 1, 0);

        await Tool(notes, "Code block").ClickAsync();

        const string code = "<pre><code>Run this</code></pre><p>a <strong>b</strong></p><h2>c</h2>";
        await HoldsAsync(notes, code);
        Assert.Matches("^Run this\n+$", await SelectedAsync(page));
        await Expect(Tool(notes, "Code block")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Tool(notes, "Bold")).ToHaveAttributeAsync("aria-disabled", "true");
        // As code turns into a paragraph for each line, the selection's end stays at the block it was at.
        await CaretAsync(notes, 0, 3);
        await page.Keyboard.PressAsync("Enter");
        await SelectAsync(notes, 0, 0, 1, 0);
        await Tool(notes, "Code block").ClickAsync();
        await HoldsAsync(notes, "<p>Run</p><p>&nbsp;this</p><p>a <strong>b</strong></p><h2>c</h2>");
        Assert.Matches("^Run\n+\\sthis\n+$", await SelectedAsync(page));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Code_ShouldStayCode_WhenTheTextAboveItIsSelectedAndDeleted(string browser)
    {
        var (page, notes) = await StartAsync(browser, $"<p>Then</p><p>Run this</p>{Build}", "Run this");
        await SelectAsync(notes, 0, 0, 2, 0);

        await page.Keyboard.PressAsync("Delete");

        await HoldsAsync(notes, Build);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Selection_ShouldShowTheLinkAndColorOfItsOtherText_WhenItReachesIntoCode(string browser)
    {
        var (page, notes) = await StartAsync(browser, "<p><a href=\"https://example.com/a\">"
            + $"<span data-tb-color=\"danger\">Guide</span></a></p>{Build}", "Guide");
        await SelectAsync(notes, 0, 0, 1, 6);
        var toolbar = page.GetByRole(AriaRole.Toolbar, new() { Name = "Formatting", Exact = true });

        await toolbar.GetByRole(AriaRole.Button, new() { Name = "Text color" }).ClickAsync();
        await Expect(page.Locator("[data-color-command][aria-checked=true]")).ToHaveTextAsync("Red");
        await page.Keyboard.PressAsync("Escape");
        await toolbar.GetByRole(AriaRole.Button, new() { Name = "Link", Exact = true }).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveAccessibleNameAsync("Edit link");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InsertHtmlAsync_ShouldPutInPlainLines_WhenTheCaretIsInCode(string browser)
    {
        var (page, notes) = await StartAsync(browser, Build, "dotnet test");
        await CaretAsync(notes, 0, 12);

        await page.GetByRole(AriaRole.Button, new() { Name = "Insert steps" }).ClickAsync();

        await Expect(page.GetByTestId("notes")).ToHaveJSPropertyAsync("textContent",
            "<pre><code>dotnet buildSteps\none two\ndotnet test</code></pre>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Code_ShouldBreakItsLineOrGiveWay_WhenEnterIsPressedInsideItOrWithNoText(string browser)
    {
        var (page, notes) = await StartAsync(browser, "<pre><code>onetwo\n\nthree</code></pre>", "three");

        await CaretAsync(notes, 0, 3);
        await page.Keyboard.PressAsync("Enter");
        // An empty line before the last one doesn't end the code.
        await CaretAsync(notes, 0, 8);
        await page.Keyboard.PressAsync("Enter");
        await HoldsAsync(notes, "<pre><code>one\ntwo\n\n\nthree</code></pre>");

        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.PressAsync("Backspace");
        await HoldsAsync(notes, "<pre><code></code></pre>");
        await page.Keyboard.PressAsync("Enter");
        await HoldsAsync(notes, "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Code_ShouldBecomeAParagraphForEachLine_WhenBackspaceIsPressedAtItsStart(string browser)
    {
        var (page, notes) = await StartAsync(browser, $"<p><br></p>{Build}", "dotnet test");

        // An empty paragraph above the code goes, and the code stays.
        await CaretAsync(notes, 0, 0);
        await page.Keyboard.PressAsync("Delete");
        await HoldsAsync(notes, Build);
        await CaretAsync(notes, 0, 0);
        await page.Keyboard.PressAsync("Backspace");

        await HoldsAsync(notes, "<p>dotnet build</p><p>dotnet test</p>");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await HoldsAsync(notes, Build);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Code_ShouldTakeNoFormatLinkMentionOrCommand_WhenTheCaretOrSelectionIsInIt(string browser)
    {
        var (page, notes) = await StartAsync(browser, $"<p>Run this</p>{Build}", "dotnet test");
        await Expect(page.Locator("[data-part=mention-list][data-ready]")).ToHaveCountAsync(1);
        // The toolbar over the selection has some of the same buttons.
        var toolbar = page.GetByRole(AriaRole.Toolbar, new() { Name = "Formatting", Exact = true });
        ILocator Button(string name) => toolbar.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
        string[] off = ["Bold", "Code", "Link", "Clear formatting", "Text color"];

        await CaretAsync(notes, 1, 24);
        foreach (var name in off)
        {
            await Expect(Button(name)).ToHaveAttributeAsync("aria-disabled", "true");
        }

        await page.Keyboard.PressAsync("ControlOrMeta+b");
        // .NET answers a mention or a slash command with its list, so each is looked for once .NET has the text.
        await page.Keyboard.TypeAsync(" @an");
        await Expect(page.GetByTestId("notes")).ToHaveJSPropertyAsync("textContent",
            "<p>Run this</p><pre><code>dotnet build\ndotnet test @an</code></pre>");
        await Expect(page.GetByRole(AriaRole.Listbox)).ToHaveCountAsync(0);
        await page.Keyboard.TypeAsync(" /h");
        await Expect(page.GetByTestId("notes")).ToHaveJSPropertyAsync("textContent",
            "<p>Run this</p><pre><code>dotnet build\ndotnet test @an /h</code></pre>");
        await Expect(page.GetByRole(AriaRole.Listbox)).ToHaveCountAsync(0);
        await page.Keyboard.PressAsync("ControlOrMeta+k");
        await HoldsAsync(notes, "<p>Run this</p><pre><code>dotnet build\ndotnet test @an /h</code></pre>");
        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
        await Button("Text color").ClickAsync(new() { Force = true });
        await Expect(page.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);

        // A selection that reaches outside the code formats what is outside it.
        await SelectAsync(notes, 0, 4, 1, 6);
        foreach (var name in off)
        {
            await Expect(Button(name)).Not.ToHaveAttributeAsync("aria-disabled", "true");
        }

        await page.Keyboard.PressAsync("ControlOrMeta+b");
        await HoldsAsync(notes, "<p>Run <strong>this</strong></p>"
            + "<pre><code>dotnet build\ndotnet test @an /h</code></pre>");
        await Expect(Button("Bold")).ToHaveAttributeAsync("aria-pressed", "true");
        var floating = page.GetByRole(AriaRole.Toolbar, new() { Name = "Selection formatting" });
        await Expect(floating).ToBeVisibleAsync();
        await SelectAsync(notes, 1, 0, 1, 6);
        await Expect(floating).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldGoInAsPlainText_WhenPastedIntoCode(string browser)
    {
        var (_, notes) = await StartAsync(browser, "<pre><code>a\nd</code></pre>", "a");
        await CaretAsync(notes, 0, 2);

        await PasteAsync(notes, "<h1>ignored</h1>", "b\n\tc\n");
        await HoldsAsync(notes, "<pre><code>a\nb\n    c\nd</code></pre>");

        // With no plain text, the HTML's text goes in, and a rule splits the code where the caret is.
        await CaretAsync(notes, 0, 3);
        await PasteAsync(notes, "<p><b>x</b></p><p>y</p><hr>", "");
        await HoldsAsync(notes, "<pre><code>a\nbx\ny</code></pre><hr><pre><code>    c\nd</code></pre>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldKeepCodeApartFromTheText_WhenItsLinesArePastedIntoAParagraph(string browser)
    {
        var (_, notes) = await StartAsync(browser, "<p>Run this</p>", "Run this");
        await CaretAsync(notes, 0, 4);

        await PasteAsync(notes, "<pre lang=\"fr\">une ligne</pre>", "ignored");
        await HoldsAsync(notes, "<p>Run <span lang=\"fr\">une ligne</span>this</p>");
        await PasteAsync(notes, Build, "ignored");
        await HoldsAsync(notes, $"<p>Run <span lang=\"fr\">une ligne</span></p>{Build}<p>this</p>");
        // The caret is at the end of the pasted code.
        await PasteAsync(notes, null, "!");
        await HoldsAsync(notes, "<p>Run <span lang=\"fr\">une ligne</span></p>"
            + "<pre><code>dotnet build\ndotnet test!</code></pre><p>this</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Rule_ShouldSplitTheCodeBetweenTwoLines_WhenPutInAtTheEndOfOne(string browser)
    {
        var (page, notes) = await StartAsync(browser, Build, "dotnet test");
        await CaretAsync(notes, 0, 12);

        await Tool(notes, "Horizontal line").ClickAsync();
        await HoldsAsync(notes, "<pre><code>dotnet build</code></pre><hr><pre><code>dotnet test</code></pre>");

        // At the code's end, a plain paragraph follows the rule.
        await CaretAsync(notes, 2, 11);
        await Tool(notes, "Horizontal line").ClickAsync();
        await HoldsAsync(notes, "<pre><code>dotnet build</code></pre><hr><pre><code>dotnet test</code></pre><hr>"
            + "<p><br></p>");

        // A rule stays between two blocks as the text around it becomes code.
        await page.Keyboard.TypeAsync("exit");
        await SelectAsync(notes, 2, 0, 4, 4);
        await Tool(notes, "Code block").ClickAsync();
        await HoldsAsync(notes, "<pre><code>dotnet build</code></pre><hr><pre><code>dotnet test</code></pre><hr>"
            + "<pre><code>exit</code></pre>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Language_ShouldGoOnTheWholeBlock_WhenChosenWithSomeOfItsTextSelected(string browser)
    {
        var (page, notes) = await StartAsync(browser, Build, "dotnet test");
        await SelectAsync(notes, 0, 0, 0, 6);

        await Tool(notes, "Language").ClickAsync();
        await page.GetByRole(AriaRole.Menuitemradio, new() { Name = "French" }).ClickAsync();

        await HoldsAsync(notes, "<pre lang=\"fr\"><code>dotnet build\ndotnet test</code></pre>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Code_ShouldWrapItsLinesAndLetTabLeave_WhenALineIsWiderThanTheEditor(string browser)
    {
        var (page, notes) = await StartAsync(browser, $"<pre><code>{new string('x', 400)}\nend</code></pre>", "end");
        var code = notes.Locator("pre");

        Assert.True(await code.EvaluateAsync<bool>("code => code.scrollWidth <= code.clientWidth"));
        await Expect(code).ToHaveAttributeAsync("role", "code");
        Assert.Empty((await page.RunAxe(AxeTests.WcagAA)).Violations.Select(violation => violation.Id));

        await CaretAsync(notes, 0, 404);
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByLabel("Source")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(notes).ToBeFocusedAsync();
    }

    public static TheoryData<string, string> CodeCorpusSamples => new(AllBrowsers.Names.SelectMany(browser =>
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "RichTextCorpus"), "*.html")
            .Where(path => !path.EndsWith(".expected.html", StringComparison.Ordinal)
                && File.ReadAllText(path).Contains("<pre", StringComparison.OrdinalIgnoreCase))
            .Select(path => (browser, Path.GetFileNameWithoutExtension(path)))));

    // Where code is allowed, the engine reads each block of it as the .NET reader does.
    [Theory, MemberData(nameof(CodeCorpusSamples))]
    public async Task Paste_ShouldReadCodeAsDotNetDoes_WhenACorpusSampleIsPastedWhereCodeIsAllowed(string browser,
        string sample)
    {
        var page = await OpenAsync(browser, "/rich-text-code");
        var notes = Editor(page, "Notes");
        var html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "RichTextCorpus", $"{sample}.html"));
        var expected = RichTextDocument.Parse(html, new RichTextSchema
        {
            Blocks = RichTextSchema.Default.Blocks | RichTextBlocks.Tables | RichTextBlocks.CodeBlocks,
            Mentions = true, Language = true,
        }).ToHtml();

        await CaretAsync(notes, 0, 0);
        await PasteAsync(notes, html, "ignored");

        await HoldsAsync(notes, expected);
    }
}
