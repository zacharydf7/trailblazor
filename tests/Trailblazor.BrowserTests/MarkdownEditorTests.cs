using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class MarkdownEditorTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // Opens the editor with this text in it, all of it selected, once its toolbar works.
    private async Task<(IPage Page, ILocator Input)> OpenSelectedAsync(string browser, string text)
    {
        var page = await OpenAsync(browser, "/examples/markdown-editor");
        var editor = page.Tb().MarkdownEditor("Trail notes");
        await Expect(editor.Input.Locator("xpath=ancestor::*[@data-part='editor'][1]"))
            .ToHaveAttributeAsync("data-ready", "");
        await editor.Input.FillAsync(text);
        await editor.Input.SelectTextAsync();
        return (page, editor.Input);
    }

    private static Task<int[]> SelectionAsync(ILocator input) =>
        input.EvaluateAsync<int[]>("input => [input.selectionStart, input.selectionEnd]");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Shortcuts_ShouldPutMarksAroundTheSelectionAndTakeThemOff_WhenPressed(string browser)
    {
        var (page, input) = await OpenSelectedAsync(browser, "steep");

        await page.Keyboard.PressAsync("ControlOrMeta+b");
        await Expect(input).ToHaveValueAsync("**steep**");
        var selection = await SelectionAsync(input);
        Assert.Equal((2, 7), (selection[0], selection[1]));
        await page.Keyboard.PressAsync("ControlOrMeta+b");
        await Expect(input).ToHaveValueAsync("steep");
        await page.Keyboard.PressAsync("ControlOrMeta+i");
        await Expect(input).ToHaveValueAsync("*steep*");
        await page.Keyboard.PressAsync("ControlOrMeta+Shift+x");
        await Expect(input).ToHaveValueAsync("*~~steep~~*");
        await page.Keyboard.PressAsync("ControlOrMeta+e");

        await Expect(input).ToHaveValueAsync("*~~`steep`~~*");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Editor_ShouldChangeItsOwnText_WhenAnAiPromptIsInItsEnd(string browser)
    {
        var page = await OpenAsync(browser, "/examples/markdown-editor");
        var input = page.Tb().MarkdownEditor("Trip report").Input;
        var editor = input.Locator("xpath=ancestor::*[@data-part='editor'][1]");
        await Expect(editor).ToHaveAttributeAsync("data-ready", "");
        await input.FillAsync("lake");
        await input.SelectTextAsync();

        await editor.GetByRole(AriaRole.Button, new() { Name = "Bold" }).ClickAsync();
        await Expect(input).ToHaveValueAsync("**lake**");
        await page.Keyboard.PressAsync("ControlOrMeta+i");
        await Expect(input).ToHaveValueAsync("***lake***");

        // A press on the row's empty space focuses the text, not a field in the End.
        await editor.Locator("[data-part=end]").EvaluateAsync("""
            end => end.insertAdjacentHTML('beforeend',
                '<div data-part="control"><input class="tb-field__input" aria-label="In the end"></div>')
            """);
        await input.EvaluateAsync("input => input.blur()");
        await editor.Locator(".tb-markdown-editor__toolbar").DispatchEventAsync("mousedown");
        await Expect(input).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Shortcuts_ShouldTakeOffOnlyTheirOwnMarks_WhenTextIsBoldAndItalic(string browser)
    {
        var (page, input) = await OpenSelectedAsync(browser, "steep");

        foreach (var (key, value) in new[]
        {
            ("b", "**steep**"), ("i", "***steep***"), ("i", "**steep**"), ("b", "steep"),
            ("i", "*steep*"), ("b", "***steep***"), ("b", "*steep*"), ("i", "steep"),
        })
        {
            await page.Keyboard.PressAsync($"ControlOrMeta+{key}");
            await Expect(input).ToHaveValueAsync(value);
        }

        // With the marks selected too.
        await input.FillAsync("***steep***");
        await input.SelectTextAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+i");
        await Expect(input).ToHaveValueAsync("**steep**");
        await page.Keyboard.PressAsync("ControlOrMeta+i");
        await Expect(input).ToHaveValueAsync("***steep***");

        // With nothing selected, the marks on either side of the caret touch.
        await input.FillAsync("");
        foreach (var (key, value) in new[] { ("i", "**"), ("i", ""), ("b", "****"), ("i", "******"), ("i", "****") })
        {
            await page.Keyboard.PressAsync($"ControlOrMeta+{key}");
            await Expect(input).ToHaveValueAsync(value);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Shortcuts_ShouldPrefixTheSelectedLines_WhenPressed(string browser)
    {
        var (page, input) = await OpenSelectedAsync(browser, "Water\nMap");

        await page.Keyboard.PressAsync("ControlOrMeta+Shift+Digit8");
        await Expect(input).ToHaveValueAsync("- Water\n- Map");
        await page.Keyboard.PressAsync("ControlOrMeta+Shift+Digit7");
        await Expect(input).ToHaveValueAsync("1. Water\n2. Map");
        await page.Keyboard.PressAsync("ControlOrMeta+Alt+Digit2");
        await Expect(input).ToHaveValueAsync("## Water\n## Map");
        await page.Keyboard.PressAsync("ControlOrMeta+Alt+Digit2");
        await Expect(input).ToHaveValueAsync("Water\nMap");
        await page.Keyboard.PressAsync("ControlOrMeta+Shift+Digit9");

        await Expect(input).ToHaveValueAsync("> Water\n> Map");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Shortcuts_ShouldKeepIndentationAndPutFencesOnTheirOwnLines_WhenPressed(string browser)
    {
        var (page, input) = await OpenSelectedAsync(browser, "- a\n    - b\n- c\n    - d");

        await page.Keyboard.PressAsync("ControlOrMeta+Shift+Digit7");
        await Expect(input).ToHaveValueAsync("1. a\n    1. b\n2. c\n    1. d");
        await input.FillAsync("see a\nb\n");
        await input.EvaluateAsync("input => input.setSelectionRange(4, input.value.length)");
        await page.Keyboard.PressAsync("ControlOrMeta+e");

        await Expect(input).ToHaveValueAsync("see \n```\na\nb\n```\n");
    }

    // AltGr types characters such as # and ~ on many keyboards, and Windows reports it as Ctrl+Alt.
    [Fact]
    public async Task Shortcuts_ShouldLeaveAltGrAlone_WhenItTypesACharacter()
    {
        var (_, input) = await OpenSelectedAsync("chromium", "Water");

        var prevented = await input.EvaluateAsync<bool>("""
            input => !input.dispatchEvent(new KeyboardEvent('keydown', { key: '~', code: 'Digit2', ctrlKey: true,
                altKey: true, modifierAltGraph: true, bubbles: true, cancelable: true }))
            """);

        Assert.False(prevented);
        await Expect(input).ToHaveValueAsync("Water");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Link_ShouldKeepBracketsAndWaitForALabel_WhenPressed(string browser)
    {
        var (page, input) = await OpenSelectedAsync(browser, "a]b");

        await page.Keyboard.PressAsync("ControlOrMeta+k");
        await Expect(input).ToHaveValueAsync("[a\\]b](https://)");
        await input.FillAsync("the map here");
        await input.EvaluateAsync("input => input.setSelectionRange(4, 8)");
        await page.Keyboard.PressAsync("ControlOrMeta+k");
        await Expect(input).ToHaveValueAsync("the [map](https://) here");
        await input.FillAsync("");
        await page.Keyboard.PressAsync("ControlOrMeta+k");
        await page.Keyboard.TypeAsync("map");

        await Expect(input).ToHaveValueAsync("[map](https://)");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Shortcuts_ShouldDoNothing_WhenTheSchemaLeavesTheirMarkOut(string browser)
    {
        var page = await OpenAsync(browser, "/markdown-editor-schema");
        var input = page.Tb().MarkdownEditor("Summary").Input;
        await Expect(page.Locator("[data-part=editor]")).ToHaveAttributeAsync("data-ready", "");
        await input.FillAsync("steep");
        await input.SelectTextAsync();

        await page.Keyboard.PressAsync("ControlOrMeta+k");
        await page.Keyboard.PressAsync("ControlOrMeta+b");

        await Expect(input).ToHaveValueAsync("**steep**");
        await input.FillAsync("- steep");
        await page.Keyboard.PressAsync("Enter");
        await Expect(input).ToHaveValueAsync("- steep\n");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldStartTheNextItem_WhenTheCaretIsInAListOrQuote(string browser)
    {
        var (page, input) = await OpenSelectedAsync(browser, "");

        foreach (var (text, caret, value) in new[]
        {
            ("- steep", 7, "- steep\n- "), ("9. steep", 8, "9. steep\n10. "), ("- a\n  * steep", 13, "- a\n  * steep\n  * "),
            // A list in a quote is the quote's text to the preview.
            ("> steep", 7, "> steep\n> "), ("> - steep", 9, "> - steep\n> "),
            // Code between backticks on one line opens no fence.
            ("```a```\n- steep", 15, "```a```\n- steep\n- "),
            // From the middle of an item, the rest of it goes along.
            ("+ steep\ndry", 4, "+ st\n+ eep\ndry"),
        })
        {
            await EnterAtAsync(page, input, text, caret);
            await Expect(input).ToHaveValueAsync(value);
        }

        await page.Keyboard.TypeAsync("r");
        await Expect(input).ToHaveValueAsync("+ st\n+ reep\ndry");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldEndTheListOrMoveOut_WhenTheItemIsEmpty(string browser)
    {
        var (page, input) = await OpenSelectedAsync(browser, "");

        foreach (var (text, value) in new[]
        {
            ("- steep\n- ", "- steep\n\n"), ("> steep\n> ", "> steep\n\n"),
            ("2. a\n   - b\n   - ", "2. a\n   - b\n3. "), ("text\n  - ", "text\n\n"),
        })
        {
            await EnterAtAsync(page, input, text, text.Length);
            await Expect(input).ToHaveValueAsync(value);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldBreakTheLinePlainly_WhenTheLineIsNoItemOrShiftIsHeld(string browser)
    {
        var (page, input) = await OpenSelectedAsync(browser, "");

        foreach (var (text, caret, key, value) in new[]
        {
            ("steep", 5, "Enter", "steep\n"), ("**steep**", 9, "Enter", "**steep**\n"), ("- steep", 0, "Enter", "\n- steep"),
            ("```\n- steep", 11, "Enter", "```\n- steep\n"), ("- steep", 7, "Shift+Enter", "- steep\n"),
            // A rule, not an item.
            ("* * *", 5, "Enter", "* * *\n"),
        })
        {
            await EnterAtAsync(page, input, text, caret, key);
            await Expect(input).ToHaveValueAsync(value);
        }

        // There is room for the line break, but not for the next item's mark.
        await input.EvaluateAsync("input => input.maxLength = 9");
        await EnterAtAsync(page, input, "- steep", 7);
        await Expect(input).ToHaveValueAsync("- steep\n");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Undo_ShouldTakeANewItemOff_WhenPressedAfterEnter(string browser)
    {
        Assert.SkipWhen(UndoesEverythingAtOnce(browser), "This browser undoes the whole text at once.");
        var (page, input) = await OpenSelectedAsync(browser, "- steep");
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("Enter");
        await Expect(input).ToHaveValueAsync("- steep\n- ");

        await page.Keyboard.PressAsync("ControlOrMeta+z");

        await Expect(input).ToHaveValueAsync("- steep");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Buttons_ShouldPutInATableOrAnImage_WhenTheSchemaAllowsThem(string browser)
    {
        var page = await OpenAsync(browser, "/examples/markdown-editor/tables-and-images");
        var editor = page.Tb().MarkdownEditor("Gear guide");
        await editor.Input.FillAsync("the map");
        await editor.Input.SelectTextAsync();

        await editor.PressAsync("Image");
        await page.Keyboard.TypeAsync("https://example.com/map.png");
        await Expect(editor.Input).ToHaveValueAsync("![the map](https://example.com/map.png)");

        // With text beside the selection, the image goes in a block of its own, where the preview shows it.
        await editor.Input.FillAsync("See the map here");
        await editor.Input.EvaluateAsync("input => input.setSelectionRange(8, 11)");
        await editor.PressAsync("Image");
        await page.Keyboard.TypeAsync("https://example.com/map.png");
        await Expect(editor.Input).ToHaveValueAsync("See the \n\n![map](https://example.com/map.png)\n\n here");
        await Expect(editor.Preview.Locator("img")).ToHaveAttributeAsync("alt", "map");

        await editor.Input.FillAsync("Pack:");
        await editor.Input.SelectTextAsync();
        await editor.PressAsync("Table");
        await page.Keyboard.TypeAsync("Item");
        await Expect(editor.Input).ToHaveValueAsync("Pack:\n\n| Item |  |\n| --- | --- |\n|  |  |\n\n");
        await Expect(editor.Preview.Locator("th").First).ToHaveTextAsync("Item");
    }

    private static async Task EnterAtAsync(IPage page, ILocator input, string text, int caret, string key = "Enter")
    {
        await input.FillAsync(text);
        await input.EvaluateAsync("(input, caret) => input.setSelectionRange(caret, caret)", caret);
        await page.Keyboard.PressAsync(key);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Link_ShouldSelectTheAddress_WhenPressed(string browser)
    {
        var (page, input) = await OpenSelectedAsync(browser, "the map");

        await page.Keyboard.PressAsync("ControlOrMeta+k");
        await page.Keyboard.TypeAsync("example.com/map");

        await Expect(input).ToHaveValueAsync("[the map](example.com/map)");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Undo_ShouldTakeAMarkOff_WhenPressedAfterIt(string browser)
    {
        var (page, input) = await OpenSelectedAsync(browser, "steep");
        await page.Keyboard.PressAsync("ControlOrMeta+b");
        await Expect(input).ToHaveValueAsync("**steep**");

        await page.Keyboard.PressAsync("ControlOrMeta+z");

        await Expect(input).ToHaveValueAsync(UndoesEverythingAtOnce(browser)
            ? "## Pine Hollow loop\n\n**Muddy** after the rain. Bring:\n\n- Water\n- A map" : "steep");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Editor_ShouldFillItsFieldsBox_WhenShownWithOrWithoutThePreviewBeside(string browser)
    {
        var page = await OpenAsync(browser, "/examples/markdown-editor");

        foreach (var label in new[] { "Trail notes", "Trail description" })
        {
            var input = page.Tb().MarkdownEditor(label).Input;
            var editor = input.Locator("xpath=ancestor::*[@data-part='editor'][1]");
            // The editor's width, its box's width, and the tops of the first and last visible toolbar buttons.
            var sizes = await editor.EvaluateAsync<double[]>("""
                editor => {
                    const buttons = [...editor.querySelectorAll('[data-part=toolbar] button')]
                        .filter(button => button.offsetWidth > 0).map(button => button.getBoundingClientRect().top);
                    return [editor.getBoundingClientRect().width, editor.parentElement.clientWidth, buttons[0],
                        buttons.at(-1)];
                }
                """);

            // The box is far wider than the toolbar, so its buttons share one row.
            Assert.InRange(sizes[1], 400, 2000);
            Assert.Equal(sizes[1], sizes[0], 1.0);
            Assert.Equal(sizes[2], sizes[3], 1.0);
            Assert.InRange((await input.BoundingBoxAsync())!.Width, sizes[0] / 2 - 20, sizes[0]);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Editor_ShouldKeepItsToolbarOnOneRow_WhenItsFieldIsCentered(string browser)
    {
        var page = await OpenAsync(browser, "/examples/markdown-editor");

        // The editor with the preview behind a button, then the one with the preview beside the text.
        foreach (var label in new[] { "Trail notes", "Trail description" })
        {
            var input = page.Tb().MarkdownEditor(label).Input;
            await CenterFieldAsync(input);
            // The tops of the first and last toolbar buttons.
            var tops = await input.Locator("xpath=ancestor::*[@data-part='editor'][1]").EvaluateAsync<double[]>("""
                editor => {
                    const buttons = [...editor.querySelectorAll('[data-part=toolbar] button')]
                        .filter(button => button.offsetWidth > 0);
                    return [buttons[0], buttons.at(-1)].map(button => button.getBoundingClientRect().top);
                }
                """);

            Assert.Equal(tops[0], tops[1], 1.0);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Editor_ShouldFitItsParent_WhenACenteredColumnOrARowIsNarrowerThanItAsksFor(string browser)
    {
        var page = await OpenAsync(browser, "/examples/markdown-editor");
        var input = page.Tb().MarkdownEditor("Trail notes").Input;

        foreach (var layout in new object[]
        {
            new { display = "grid", justifyItems = "center", inlineSize = "20rem" },
            new { display = "flex", flexDirection = "row", inlineSize = "20rem" },
        })
        {
            await StyleFieldsParentAsync(input, layout);
            // The right edges of the field and of its parent.
            var edges = await input.EvaluateAsync<double[]>("""
                input => {
                    const field = input.closest('.tb-field');
                    return [field.getBoundingClientRect().right, field.parentElement.getBoundingClientRect().right];
                }
                """);

            Assert.True(edges[0] <= edges[1] + 1, $"The field ends {edges[0] - edges[1]}px past its parent.");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Preview_ShouldKeepTheEditorsWidth_WhenShownInACenteredField(string browser)
    {
        var page = await OpenAsync(browser, "/examples/markdown-editor");
        var editor = page.Tb().MarkdownEditor("Trail notes");
        await CenterFieldAsync(editor.Input);
        var paragraph = string.Join(' ', Enumerable.Repeat("A long day on the ridge with water every hour.", 8));
        await editor.EnterAsync(paragraph);
        var field = editor.Input.Locator("xpath=ancestor::*[contains(@class, 'tb-markdown-editor-field')][1]");
        var width = (await field.BoundingBoxAsync())!.Width;

        await editor.ShowPreviewAsync();

        Assert.Equal(width, (await field.BoundingBoxAsync())!.Width, 1.0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldPressAToolbarButtonAndReadThePreview_WhenFoundByLabel(string browser)
    {
        var page = await OpenAsync(browser, "/examples/markdown-editor");
        var editor = page.Tb().MarkdownEditor("Trail notes");

        await editor.EnterAsync("steep");
        await editor.Input.SelectTextAsync();
        await editor.PressAsync("Bold");
        await editor.ShowPreviewAsync();

        Assert.Equal("**steep**", await editor.TextAsync());
        Assert.Equal("<p><strong>steep</strong></p>", await editor.PreviewHtmlAsync());
        await Expect(page.GetByText("Value: **steep**")).ToBeVisibleAsync();
        await editor.HidePreviewAsync();
        Assert.Null(await editor.PreviewHtmlAsync());
    }
}
