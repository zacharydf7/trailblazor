using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Trailblazor.Internal.Events;

namespace Trailblazor.Testing;

/// <summary>A <c>TbRichTextEditor</c>, found by its label.</summary>
public sealed class TbRichTextEditorDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbRichTextEditorDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll,
        ScriptCalls scripts) : base(find) => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>Replaces the editor's text with this HTML and commits it, through the same event the editor's script
    /// raises in a browser, so the value keeps only the formats the editor allows. A disabled or read-only editor
    /// throws, since the user can't change it.</summary>
    public async Task EnterAsync(string html) =>
        await Unlocked().TriggerEventAsync("ontbrichtextchange", new RichTextChangeEventArgs { Html = html });

    /// <summary>Pastes this HTML, through the same event the editor's script raises in a browser, and returns the HTML
    /// the editor would put in at the caret: what the app's <c>TransformPaste</c> returns. bUnit runs no script, so the
    /// editor's text and value stay as they are. An editor without a <c>TransformPaste</c> throws, since a browser
    /// puts its paste in without it, and so does a disabled or read-only one, since the user can't change it.</summary>
    public async Task<string?> PasteAsync(string html)
    {
        if (!_scripts.RichTextTransformsPaste(_find().Id!))
        {
            throw new InvalidOperationException("The editor has no TransformPaste, so a browser puts a paste in "
                + "without the app; enter the HTML with EnterAsync to test what the editor keeps.");
        }

        return await _scripts.RichTextInsertAsync(() => Unlocked().TriggerEventAsync("ontbrichtextpaste",
            new RichTextChangeEventArgs { Html = html }), "insertPasted");
    }

    /// <summary>The canonical HTML of the editor's text: only the formats the editor allows, written the same way
    /// whatever HTML put them in.</summary>
    public string Html => _scripts.RichTextHtml(_find().Id!);

    /// <summary>How the paragraph with this text is aligned, read from <see cref="Html"/>: a <c>'\n'</c> in the text
    /// is a line break. Throws when no paragraph, or more than one, has the text.</summary>
    public RichTextAlignment AlignmentOf(string paragraph) => ParagraphWith(paragraph).Alignment;

    /// <summary>Which way the paragraph with this text runs, read from <see cref="Html"/>: a <c>'\n'</c> in the text
    /// is a line break. A paragraph without a direction of its own is <see cref="RichTextDirection.Auto"/>. Throws
    /// when no paragraph, or more than one, has the text.</summary>
    public RichTextDirection DirectionOf(string paragraph) => ParagraphWith(paragraph).Direction;

    /// <summary>The language of the paragraph with this text, as its BCP 47 tag, read from <see cref="Html"/>: a
    /// <c>'\n'</c> in the text is a line break. Null for a paragraph without a language of its own. Throws when no
    /// paragraph, or more than one, has the text.</summary>
    public string? LanguageOf(string paragraph) => ParagraphWith(paragraph).Language;

    /// <summary>The language a run of the paragraph with this text is read in, as its BCP 47 tag, read from
    /// <see cref="Html"/>: the run's own, such as a word in another language, else the paragraph's. The run is the
    /// stretch of text with one set of formats, link, color and language whose text is exactly
    /// <paramref name="run"/>. Null when neither has a language. Throws when no paragraph, or more than one, has the
    /// text <paramref name="paragraph"/>, or when no run of it, or more than one, has the text
    /// <paramref name="run"/>.</summary>
    public string? LanguageOf(string paragraph, string run)
    {
        var found = ParagraphWith(paragraph);
        var runs = found.Runs.Where(each => each.Text == run).ToList();
        return runs.Count == 1 ? runs[0].Language ?? found.Language : throw new InvalidOperationException(
            runs.Count == 0 ? $"The paragraph \"{paragraph}\" has no run \"{run}\"."
            : $"The paragraph \"{paragraph}\" has {runs.Count} runs \"{run}\", so which one to read is unclear.");
    }

    private RichTextParagraph ParagraphWith(string text)
    {
        var found = RichTextDocument.Parse(Html, Readable).Paragraphs.Where(each => each.Text == text).ToList();
        return found.Count == 1 ? found[0] : throw new InvalidOperationException(found.Count == 0
            ? $"The editor has no paragraph \"{text}\"."
            : $"The editor has {found.Count} paragraphs \"{text}\", so which one to read is unclear.");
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

    private IElement Unlocked()
    {
        var editor = _find();
        if (editor.GetAttribute("aria-disabled") == "true" || editor.GetAttribute("aria-readonly") == "true")
        {
            throw new InvalidOperationException("This editor is disabled or read-only, so its text can't be changed.");
        }

        return editor;
    }

    /// <summary>Mentions an item, as typing this text into an empty editor and choosing the suggestion with this
    /// name does. The text must end with a trigger and the start of the mention, such as <c>"Thanks @ad"</c>. The
    /// app's search runs for it, and the editor's text becomes the text before the trigger, the mention and a
    /// space. A suggestion drawn by a <c>MentionItemTemplate</c> can also be found by its item's text. A disabled or
    /// read-only editor throws.</summary>
    public async Task MentionAsync(string typed, string suggestion)
    {
        var editor = Unlocked();
        var events = _scripts.RichTextMentions(editor);
        var query = Typing.MentionAt(typed, editor.GetAttribute("data-triggers") ?? "")
            ?? throw new InvalidOperationException($"\"{typed}\" doesn't end with a mention being typed: one of "
                + "the editor's triggers at the start of a word, with no space after it.");
        var list = $"[id='{editor.GetAttribute("aria-controls")}']";
        var number = int.Parse(_findAll(list)[0].GetAttribute("data-results-for")!, CultureInfo.InvariantCulture) + 1;
        await _scripts.InvokeAsync(() => events.OnQuery(query.Trigger, query.Text, number));
        var options = _findAll($"{list} [role=option][data-part=option]").ToList();
        var option = Choices.Named(options, suggestion);
        var item = new MentionItem(option.GetAttribute("data-insert")![query.Trigger.Length..])
        {
            Id = option.GetAttribute("data-mention-id"),
        };
        await _scripts.InvokeAsync(() => events.OnChosen(options.IndexOf(option), number));
        var before = typed[..^(query.Trigger.Length + query.Text.Length)];
        await EnterAsync(new RichTextDocument(
            [new([new(before), new(new Mention(query.Trigger, item)), new(" ")])]).ToHtml());
    }

    /// <summary>Runs one of the app's slash commands, as typing this text into an empty editor and choosing the
    /// command with this name does. The text must end with a slash and the start of the command's name or of one
    /// of its keywords, such as <c>"Bring /pack"</c>. The command's <c>OnChosen</c> is called, and the editor's
    /// text becomes the text before the slash and then the command's HTML. Naming one of the editor's own commands,
    /// such as Heading 1, throws: only the editor's script changes a block, so give <see cref="EnterAsync"/> the HTML
    /// instead. A disabled or read-only editor throws.</summary>
    public async Task SlashCommandAsync(string typed, string command)
    {
        var editor = Unlocked();
        var query = Typing.MentionAt(typed, "/")
            ?? throw new InvalidOperationException($"\"{typed}\" doesn't end with a slash command being typed: a "
                + "slash at the start of a word, with no space after it.");
        if (!editor.HasAttribute("data-slash-commands"))
        {
            throw new InvalidOperationException("The editor has no slash commands: it needs SlashCommands, and its "
                + "script attaches once it renders interactively.");
        }

        var events = _scripts.RichTextMentions(editor);
        var list = $"[id='{editor.GetAttribute("aria-controls")}']";
        var number = int.Parse(_findAll(list)[0].GetAttribute("data-results-for")!, CultureInfo.InvariantCulture) + 1;
        await _scripts.InvokeAsync(() => events.OnQuery(query.Trigger, query.Text, number, "paragraph"));
        var options = _findAll($"{list} [role=option][data-part=option]").ToList();
        if (options.Count == 0)
        {
            throw new InvalidOperationException($"The editor lists no command for \"/{query.Text}\": it needs "
                + "SlashCommands, and a command with that text in its name or keywords.");
        }

        var option = Choices.Named(options, command);
        var id = option.GetAttribute("data-mention-id") ?? "";
        if (!id.StartsWith(RichTextCommand.IdPrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"\"{command}\" is one of the editor's own commands, which only its "
                + "script runs. Give EnterAsync the HTML it would make instead.");
        }

        await _scripts.InvokeAsync(() => events.OnChosen(options.IndexOf(option), number));
        var html = await _scripts.RichTextInsertAsync(() => events.OnCommand(id));
        var put = RichTextDocument.Parse(html, events.Schema ?? RichTextSchema.Default).Paragraphs;
        var before = typed[..^(query.Trigger.Length + query.Text.Length)];
        var line = new RichTextParagraph([new(before)]);
        // As the script puts the HTML in: text joins the line being typed, keeping its alignment, direction and
        // language only when nothing was typed, and otherwise keeping its language as its runs'; a heading, quote or
        // list starts under it, or in its place when nothing was typed; and a rule, page break, image or table stands
        // apart, with a paragraph after it when it comes last.
        IEnumerable<RichTextParagraph> text = put switch
        {
            [{ Kind: RichTextParagraphKind.Paragraph } first, ..] =>
            [
                new([.. line.Runs, .. first.Runs.Select(run => run with { Language = run.Language ?? first.Language })])
                {
                    Alignment = before.Length == 0 ? first.Alignment : default,
                    Direction = before.Length == 0 ? first.Direction : default,
                    Language = before.Length == 0 ? first.Language : null,
                },
                .. put.Skip(1),
            ],
            [var first, ..] when before.Length == 0 && HoldsText(first) => put,
            _ => [line, .. put],
        };
        await EnterAsync(new RichTextDocument(HoldsText(put[^1]) ? text : [.. text, new([])]).ToHtml());
    }

    private static bool HoldsText(RichTextParagraph paragraph) => paragraph.Kind is not (RichTextParagraphKind.Rule
        or RichTextParagraphKind.PageBreak or RichTextParagraphKind.Image or RichTextParagraphKind.TableCell);
}
