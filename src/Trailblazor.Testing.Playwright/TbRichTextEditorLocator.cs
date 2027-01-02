using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbRichTextEditor</c>, found by its label or a locator.</summary>
public sealed class TbRichTextEditorLocator(ILocator scope, ILocator input) : TbFieldLocator
{
    private protected override ILocator Control => Input;

    /// <summary>The editing area, for typing into and reading its text.</summary>
    public ILocator Input => input.And(scope.Locator("[contenteditable]"));

    /// <summary>Replaces the editor's text with this HTML, as pasting it over everything does, and leaves the editor,
    /// which commits it, then waits until the app has it. The editor keeps only the formats it allows, as with any
    /// paste. Throws for a disabled or read-only editor, whose text a user can't change.</summary>
    public async Task EnterAsync(string html)
    {
        await UnlockedAsync();
        await Commit.WaitAsync(Input, () => PasteAsync(html));
    }

    /// <summary>The canonical HTML of the editor's text, typed or committed: only the formats the editor allows,
    /// written the same way whatever HTML put them in. Waits for the editor's script to attach.</summary>
    public async Task<string> HtmlAsync()
    {
        await FoundAsync();
        await Ready.MarkedAsync(Input);
        return await Input.EvaluateAsync<string>("editor => editor.tbHtml()");
    }

    /// <summary>How the paragraph with this text is aligned, read from <see cref="HtmlAsync"/>: a <c>'\n'</c> in the
    /// text is a line break. Throws when no paragraph, or more than one, has the text.</summary>
    public async Task<RichTextAlignment> AlignmentOfAsync(string paragraph) =>
        (await ParagraphWithAsync(paragraph)).Alignment;

    /// <summary>Which way the paragraph with this text runs, read from <see cref="HtmlAsync"/>: a <c>'\n'</c> in the
    /// text is a line break. A paragraph without a direction of its own is <see cref="RichTextDirection.Auto"/>.
    /// Throws when no paragraph, or more than one, has the text.</summary>
    public async Task<RichTextDirection> DirectionOfAsync(string paragraph) =>
        (await ParagraphWithAsync(paragraph)).Direction;

    /// <summary>The language of the paragraph with this text, as its BCP 47 tag, read from <see cref="HtmlAsync"/>: a
    /// <c>'\n'</c> in the text is a line break. Null for a paragraph without a language of its own. Throws when no
    /// paragraph, or more than one, has the text.</summary>
    public async Task<string?> LanguageOfAsync(string paragraph) => (await ParagraphWithAsync(paragraph)).Language;

    /// <summary>The language a run of the paragraph with this text is read in, as its BCP 47 tag, read from
    /// <see cref="HtmlAsync"/>: the run's own, such as a word in another language, else the paragraph's. The run is
    /// the stretch of text with one set of formats, link, color and language whose text is exactly
    /// <paramref name="run"/>. Null when neither has a language. Throws when no paragraph, or more than one, has the
    /// text <paramref name="paragraph"/>, or when no run of it, or more than one, has the text
    /// <paramref name="run"/>.</summary>
    public async Task<string?> LanguageOfAsync(string paragraph, string run)
    {
        var found = await ParagraphWithAsync(paragraph);
        var runs = found.Runs.Where(each => each.Text == run).ToList();
        return runs.Count == 1 ? runs[0].Language ?? found.Language : throw new InvalidOperationException(
            runs.Count == 0 ? $"The paragraph \"{paragraph}\" has no run \"{run}\"."
            : $"The paragraph \"{paragraph}\" has {runs.Count} runs \"{run}\", so which one to read is unclear.");
    }

    /// <summary>Gives the paragraph with this text a direction as its toolbar buttons do: puts the caret at the
    /// paragraph's end, presses Left-to-right or Right-to-left (for <see cref="RichTextDirection.Auto"/>, the pressed
    /// one, which takes the direction off), and leaves the editor, which commits it, then waits until the app has it.
    /// Does nothing when the paragraph has that direction already, and otherwise throws for a disabled or read-only
    /// editor. A <c>'\n'</c> in the text is a line break. The editor needs <c>AllowDirection</c> and its
    /// toolbar.</summary>
    public async Task SetDirectionAsync(string paragraph, RichTextDirection direction)
    {
        var found = await ParagraphWithAsync(paragraph);
        var current = found.Direction;
        var pressed = (direction == RichTextDirection.Auto ? current : direction) == RichTextDirection.RightToLeft
            ? "rtl" : "ltr";
        var button = Input.Locator("xpath=ancestor::*[@data-part='editor']")
            .Locator($"[data-part=toolbar] button[data-direction='{pressed}']");
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException("The editor has no direction buttons: it needs AllowDirection and its "
                + "toolbar.");
        }

        if (current == direction)
        {
            return;
        }

        ThrowIfFixed(found);
        await SelectInAsync(paragraph);
        await button.ClickAsync();
        await BlurAndWaitAsync();
    }

    /// <summary>Puts the paragraph with this text in a language as the toolbar's Language menu does: puts the caret
    /// at the paragraph's end, chooses the language with this BCP 47 tag (for null, Default, which takes the
    /// paragraph's language off), and leaves the editor, which commits it, then waits until the app has it. Text in
    /// another language inside the paragraph keeps its own. A <c>'\n'</c> in the text is a line break. The editor
    /// needs <c>AllowLanguage</c>, the language among its <c>Languages</c>, and its toolbar. A disabled or read-only
    /// editor throws.</summary>
    public Task SetLanguageAsync(string paragraph, string? language) => ChooseLanguageAsync(paragraph, null, language);

    /// <summary>Puts <paramref name="text"/>, in the paragraph with the text <paramref name="paragraph"/>, in a
    /// language as the toolbar's Language menu does: selects it, chooses the language with this BCP 47 tag (for null,
    /// Default, which takes the text's own language off, so it's read in the paragraph's), and leaves the editor,
    /// which commits it, then waits until the app has it. When <paramref name="text"/> is all of the paragraph's text,
    /// the paragraph itself takes the language. A <c>'\n'</c> in either text is a line break. Throws when the
    /// paragraph doesn't have the text, or has it more than once. The editor needs <c>AllowLanguage</c>, the language
    /// among its <c>Languages</c>, and its toolbar. A disabled or read-only editor throws.</summary>
    public Task SetLanguageAsync(string paragraph, string text, string? language)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        return ChooseLanguageAsync(paragraph, text, language);
    }

    private async Task ChooseLanguageAsync(string paragraph, string? text, string? language)
    {
        var menu = Input.Locator("xpath=ancestor::*[@data-part='editor']")
            .Locator("[data-part=toolbar] [data-part=language-menu]");
        if (await menu.CountAsync() == 0)
        {
            throw new InvalidOperationException("The editor has no Language menu: it needs AllowLanguage, Languages "
                + "and its toolbar.");
        }

        await SelectInAsync(paragraph, text);
        await menu.Locator(":scope > button").ClickAsync();
        var list = menu.Locator("[data-part=menu][data-open]");
        await Assertions.Expect(list).ToBeVisibleAsync();
        var item = list.Locator($"[data-language-command=\"{language?.Replace("\"", "\\\"") ?? ""}\"]");
        if (await item.CountAsync() == 0)
        {
            throw new InvalidOperationException($"The editor's Language menu has no language \"{language}\".");
        }

        await item.ClickAsync();
        await BlurAndWaitAsync();
    }

    private async Task<RichTextParagraph> ParagraphWithAsync(string text)
    {
        var found = RichTextDocument.Parse(await HtmlAsync(), Readable).Paragraphs
            .Where(each => each.Text == text).ToList();
        return found.Count == 1 ? found[0] : throw new InvalidOperationException(found.Count == 0
            ? $"The editor has no paragraph \"{text}\"."
            : $"The editor has {found.Count} paragraphs \"{text}\", so which one to read is unclear.");
    }

    /// <summary>Aligns the paragraph with this text as its toolbar button does: puts the caret at the paragraph's
    /// end, presses the button, and leaves the editor, which commits it, then waits until the app has it. A
    /// <c>'\n'</c> in the text is a line break. The editor needs <c>AllowAlignment</c> and its toolbar. A disabled or
    /// read-only editor throws.</summary>
    public async Task AlignAsync(string paragraph, RichTextAlignment alignment)
    {
        var button = Input.Locator("xpath=ancestor::*[@data-part='editor']")
            .Locator($"[data-part=toolbar] button[data-alignment='{alignment.ToString().ToLowerInvariant()}']");
        await FoundAsync();
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException("The editor has no alignment buttons: it needs AllowAlignment and "
                + "its toolbar.");
        }

        ThrowIfFixed(await ParagraphWithAsync(paragraph));
        await SelectInAsync(paragraph);
        await button.ClickAsync();
        await BlurAndWaitAsync();
    }

    // The alignment and direction buttons are off there, so a click would wait for one until it timed out.
    private static void ThrowIfFixed(RichTextParagraph paragraph)
    {
        if (paragraph.Cell is not null || paragraph.Kind is RichTextParagraphKind.BulletedItem
            or RichTextParagraphKind.NumberedItem or RichTextParagraphKind.CodeBlock)
        {
            throw new InvalidOperationException($"\"{paragraph.Text}\" is a list item, a table cell or a block of "
                + "code, which can't be aligned or given a direction.");
        }
    }

    /// <summary>Puts a page break after the paragraph with this text, as Ctrl+Enter (Cmd+Enter on macOS) at its end
    /// does, then leaves the editor, which commits it, and waits until the app has it. The editor starts an empty
    /// paragraph after the break, as word processors do. A <c>'\n'</c> in the text is a line break. The editor
    /// needs <c>RichTextBlocks.PageBreaks</c> in its <c>Blocks</c>; without it the key does nothing. A disabled or
    /// read-only editor throws.</summary>
    public async Task InsertPageBreakAsync(string paragraph)
    {
        await SelectInAsync(paragraph);
        await Input.PressAsync("ControlOrMeta+Enter");
        await BlurAndWaitAsync();
    }

    /// <summary>Takes back the last change with the toolbar's Undo button, then leaves the editor, which commits it,
    /// and waits until the app has it. Throws when there is nothing to undo, or no Undo button.</summary>
    public Task UndoAsync() => StepAsync("undo");

    /// <summary>Redoes the last undone change with the toolbar's Redo button, then leaves the editor, which commits it,
    /// and waits until the app has it. Throws when there is nothing to redo, or no Redo button.</summary>
    public Task RedoAsync() => StepAsync("redo");

    /// <summary>Whether the toolbar's Undo button is on, so there is a change to undo.</summary>
    public async Task<bool> IsUndoAvailableAsync() => await (await StepButtonAsync("undo")).IsEnabledAsync();

    /// <summary>Whether the toolbar's Redo button is on, so there is an undone change to redo.</summary>
    public async Task<bool> IsRedoAvailableAsync() => await (await StepButtonAsync("redo")).IsEnabledAsync();

    private async Task StepAsync(string step)
    {
        var button = await StepButtonAsync(step);
        if (!await button.IsEnabledAsync())
        {
            throw new InvalidOperationException($"The editor has nothing to {step}.");
        }

        await button.ClickAsync();
        await BlurAndWaitAsync();
    }

    private async Task<ILocator> StepButtonAsync(string step)
    {
        await FoundAsync();
        await Ready.MarkedAsync(Input);
        var button = Input.Locator("xpath=ancestor::*[@data-part='editor']")
            .Locator($"[data-part=toolbar] button[data-part={step}]");
        return await button.CountAsync() > 0 ? button : throw new InvalidOperationException(
            $"The editor has no button to {step}: it needs its toolbar and ShowUndo.");
    }

    // Keeps every kind of block, the alignment, the direction and the language; the HTML already holds only what the
    // editor allows.
    private static readonly RichTextSchema Readable = new()
    {
        Blocks = RichTextSchema.Default.Blocks | RichTextBlocks.Images | RichTextBlocks.Tables
            | RichTextBlocks.PageBreaks | RichTextBlocks.CodeBlocks,
        Alignment = true,
        Direction = true,
        Language = true,
    };

    // Puts the caret after the paragraph's own text, before its closing line break and any list nested in it, or,
    // given some of that text, selects it.
    private async Task SelectInAsync(string paragraph, string? text = null)
    {
        await UnlockedAsync();
        var found = await Input.EvaluateAsync<int>("""
            (editor, [text, part]) => {
                const nested = node => /^(UL|OL)$/.test(node.nodeName);
                const ownText = block => {
                    const walker = document.createTreeWalker(block, NodeFilter.SHOW_TEXT | NodeFilter.SHOW_ELEMENT,
                        { acceptNode: node => nested(node) ? 2 : 1 });
                    const nodes = [];
                    for (let node = walker.nextNode(); node; node = walker.nextNode()) nodes.push(node);
                    // A paragraph's last line break shows nothing, so it isn't part of the text.
                    const shown = nodes.at(-1)?.nodeName === 'BR' ? nodes.slice(0, -1) : nodes;
                    return { nodes, text: shown.map(node => node.nodeName === 'BR' ? '\n' : node.data ?? '').join('') };
                };
                const blocks = [...editor.querySelectorAll('p, h1, h2, h3, li, pre, td, th')]
                    .map(block => ({ block, ...ownText(block) })).filter(each => each.text === text);
                if (blocks.length !== 1) return blocks.length;
                const { block, nodes } = blocks[0];
                const range = document.createRange();
                if (part === null) {
                    const last = nodes.findLast(node => node.nodeType === Node.TEXT_NODE);
                    if (last) range.setStart(last, last.data.length);
                    else range.setStart(block, 0);
                } else {
                    const at = blocks[0].text.indexOf(part);
                    if (at < 0) return -1;
                    if (blocks[0].text.indexOf(part, at + 1) >= 0) return -2;
                    // The text node and offset at a place in the text, where a line break counts as one.
                    const place = offset => {
                        for (const node of nodes) {
                            const text = node.nodeType === Node.TEXT_NODE;
                            if (text && offset <= node.data.length) return [node, offset];
                            // Text that ends at a line break with no text after it ends before the break.
                            if (node.nodeName === 'BR' && offset === 0) {
                                return [node.parentNode, [...node.parentNode.childNodes].indexOf(node)];
                            }
                            offset -= text ? node.data.length : node.nodeName === 'BR' ? 1 : 0;
                        }
                    };
                    range.setStart(...place(at));
                    range.setEnd(...place(at + part.length));
                }
                editor.focus();
                getSelection().removeAllRanges();
                getSelection().addRange(range);
                return 1;
            }
            """, new object?[] { paragraph, text });
        if (found != 1)
        {
            throw new InvalidOperationException(found switch
            {
                0 => $"The editor has no paragraph \"{paragraph}\".",
                -1 => $"The paragraph \"{paragraph}\" has no text \"{text}\".",
                -2 => $"The paragraph \"{paragraph}\" has the text \"{text}\" more than once, so which to select "
                    + "is unclear.",
                _ => $"The editor has {found} paragraphs \"{paragraph}\", so which one to use is unclear.",
            });
        }
    }

    /// <summary>Mentions an item: types this text at the end of the editor's text, chooses the suggestion with this
    /// name, and leaves the editor, which commits it, then waits until the app has it. The text must end with a
    /// trigger and the start of the mention, such as <c>"Thanks @ad"</c>. A suggestion drawn by a
    /// <c>MentionItemTemplate</c> can also be found by its item's text. A disabled or read-only editor
    /// throws.</summary>
    public Task MentionAsync(string typed, string suggestion) => ChooseAsync(typed, suggestion);

    /// <summary>Runs a slash command, one of the editor's own or of the app's: types this text at the end of the
    /// editor's text, chooses the command with this name, waits until it has run, and leaves the editor, which
    /// commits the text, then waits until the app has it. The text must end with a slash and the start of the
    /// command's name or of one of its keywords, such as <c>" /pack"</c>. A disabled or read-only editor
    /// throws.</summary>
    public Task SlashCommandAsync(string typed, string command) => ChooseAsync(typed, command);

    private async Task ChooseAsync(string typed, string option)
    {
        await UnlockedAsync();
        // The list is there once the editor suggests mentions or has slash commands, and its script has attached.
        var list = Scope.Document(scope).Locator(
            $"[id='{await Input.GetAttributeAsync("aria-controls")}'][data-part=mention-list][data-ready]");
        await Assertions.Expect(list).ToBeAttachedAsync();
        await Input.EvaluateAsync("""
            editor => {
                editor.focus();
                // The caret goes at the end of the last paragraph's own content, since from a caret at the editor's
                // own end, after the last paragraph, Firefox types outside every paragraph. In a paragraph with
                // nothing but its line break, the caret goes before the break.
                let last = editor;
                while (last.lastChild && last.lastChild.nodeName !== 'BR') last = last.lastChild;
                const range = document.createRange();
                range.selectNodeContents(last);
                range.collapse(last.childNodes.length === 1 && last.lastChild.nodeName === 'BR');
                getSelection().removeAllRanges();
                getSelection().addRange(range);
            }
            """);
        await Input.PressSequentiallyAsync(typed);
        // The list may still show the suggestions for less of the text, and a click on one of those is ignored.
        await Assertions.Expect(list).Not.ToHaveAttributeAsync("aria-busy", "true");
        await (await Choices.NamedAsync(list, option)).ClickAsync();
        await Assertions.Expect(list).ToBeHiddenAsync();
        // One of the app's commands puts its HTML in and calls back only once .NET has heard of the choice.
        await Assertions.Expect(Input).Not.ToHaveAttributeAsync("data-running-command", "");
        await BlurAndWaitAsync();
    }

    // Until the script has attached, the editing area is plain markup. A locked editor ignores a paste, so without this
    // check EnterAsync would return as if it had worked.
    private async Task UnlockedAsync()
    {
        await FoundAsync();
        await Ready.MarkedAsync(Input);
        if (await Input.GetAttributeAsync("aria-disabled") == "true"
            || await Input.GetAttributeAsync("aria-readonly") == "true")
        {
            throw new InvalidOperationException("This editor is disabled or read-only, so its text can't be changed.");
        }
    }

    private async Task BlurAndWaitAsync()
    {
        await Input.BlurAsync();
        // An editor that updates as it is typed in sends its value several times on the way, so one commit isn't
        // the end. The editor counts the values it sent, and .NET the ones the app has finished with.
        await Assertions.Expect(Input).ToHaveAttributeAsync("data-sends-answered",
            await Input.GetAttributeAsync("data-sends") ?? "0");
    }

    // Says whether the paste changed the text, since leaving an editor whose text is the same commits nothing.
    private async Task<bool> PasteAsync(string html)
    {
        var before = await Input.InnerHTMLAsync();
        await Input.FocusAsync();
        await Input.PressAsync("ControlOrMeta+a");
        // Playwright can't write to the system clipboard in every browser, so the paste event carries its own data.
        await Input.EvaluateAsync("""
            (editor, html) => {
                const data = new DataTransfer();
                data.setData('text/html', html);
                data.setData('text/plain', new DOMParser().parseFromString(html, 'text/html').body.textContent);
                const event = new ClipboardEvent('paste', { bubbles: true, cancelable: true });
                Object.defineProperty(event, 'clipboardData', { value: data });
                editor.dispatchEvent(event);
            }
            """, html);
        // A paste the app transforms goes in once the app answers.
        await Assertions.Expect(Input).Not.ToHaveAttributeAsync("data-pasting", "");
        // A paste with nothing to keep, such as "", leaves the selection, so Delete removes the old text. After any
        // other paste the caret is at the end, where Delete does nothing.
        await Input.PressAsync("Delete");

        var changes = await Input.InnerHTMLAsync() != before;
        await Input.BlurAsync();
        return changes;
    }
}
