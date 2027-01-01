import { isComposing } from './composing.js';
import { callDotNet } from './dotnet-call.js';
import { viewOf } from './pages.js';
import { isApple } from './platform.js';
import { createMentionSuggestions, longestMention } from './mention-suggestions.js';
import { createFind, scrollToRange } from './rich-text-find.js';
import { createFloatingToolbar } from './rich-text-floating-toolbar.js';
import { keepHandle } from './handles.js';
// The rich text editor's engine. The browser types, composes and spellchecks natively and the engine reads the result
// back; every other edit the engine makes on its own model and renders. It never uses document.execCommand.
// A paragraph is { kind, level, runs }, never changed in place; a run is { text, marks in MARKS order, link or null };
// '\n' is a line break, and offsets count UTF-16 code units. A table cell is a paragraph of kind 'cell' with a
// cell: { row, column, header }; neighboring cells make one table, and a cell at row 0, column 0 starts the next.
// A block of code, of kind 'codeblock', holds its text as one run without marks, with '\n' between its lines.

const MARKS = ['bold', 'italic', 'underline', 'strikethrough', 'subscript', 'superscript', 'code', 'highlight'];
const MARK_TAGS = {
    bold: 'strong', italic: 'em', underline: 'u', strikethrough: 's', subscript: 'sub', superscript: 'sup',
    code: 'code', highlight: 'mark',
};
// A text color is a mark too, so it is kept, merged, typed on and cleared as the others are: 'color:' and one of the
// design system's tones. It comes first among a run's marks, since its <span> goes around the format tags.
const COLOR = 'color:';
const COLORS = ['primary', 'secondary', 'neutral', 'success', 'warning', 'danger', 'info'];
const isColor = mark => mark.startsWith(COLOR);
// Text in a language other than its paragraph's has a mark too, 'lang:' and its tag, so it's kept and merged as the
// others are, though text typed at either end stays outside it and clearing formats leaves it. It comes before a color,
// since its <span> goes around the color's.
const LANG = 'lang:';
const isLanguage = mark => mark.startsWith(LANG);
// The format that allows a mark: its own name, or 'color' for a color.
const formatOf = mark => isColor(mark) ? 'color' : mark;
const TAG_MARKS = {
    b: 'bold', strong: 'bold', i: 'italic', em: 'italic', u: 'underline', ins: 'underline',
    s: 'strikethrough', strike: 'strikethrough', del: 'strikethrough', sub: 'subscript', sup: 'superscript',
    code: 'code', kbd: 'code', samp: 'code', tt: 'code', mark: 'highlight',
};
// An app's own marks, which the editor learns of by name. One of these names is written as its own element, and
// any other as a span that names it, as RichTextMark writes them.
const MARK_ELEMENTS = ['cite', 'dfn', 'kbd', 'q', 'samp', 'var'];
// The tag a mark's text goes in: what follows '<' to open it, and the name that closes it.
// Only the editor's own names are looked up in MARK_TAGS, where a name such as 'constructor' would find something.
const markOpen = mark => MARKS.includes(mark) ? MARK_TAGS[mark]
    : MARK_ELEMENTS.includes(mark) ? mark : `span data-tb-mark="${mark}"`;
const markClose = mark => MARKS.includes(mark) ? MARK_TAGS[mark] : MARK_ELEMENTS.includes(mark) ? mark : 'span';
// The keys for each of an app's marks and blocks, one to a line: its name, then each way to press it, written as
// aria-keyshortcuts are, such as 'kbd Control+Shift+K Meta+Shift+K'.
const MODIFIERS = ['Control', 'Meta', 'Alt', 'Shift'];
const parseShortcuts = text => text.split('\n').flatMap(entry => {
    const [name, ...ways] = entry.split(' ').filter(Boolean);
    return ways.map(way => {
        const parts = way.split('+');
        // The plus key comes after the plus that joins it on, as in 'Control++'.
        const key = way.endsWith('++') ? '+' : parts.at(-1).toLowerCase();
        return { name, key, held: MODIFIERS.map(modifier => parts.includes(modifier)) };
    });
});
const FORMAT_INPUTS = {
    formatBold: 'bold', formatItalic: 'italic', formatUnderline: 'underline', formatStrikeThrough: 'strikethrough',
    formatSubscript: 'subscript', formatSuperscript: 'superscript',
};
// Ctrl or Cmd with these keys, as in word processors. With Shift too, X is strikethrough, as in most web editors,
// and H is highlight.
const SHORTCUTS = { b: 'bold', i: 'italic', u: 'underline', ',': 'subscript', '.': 'superscript', e: 'code' };
const SHIFT_SHORTCUTS = { x: 'strikethrough', h: 'highlight' };
// Ctrl+Alt with a digit and Ctrl+Shift with 7, 8 or 9, by key position, as in Google Docs; Cmd on a Mac.
const ALT_BLOCK_KEYS = { Digit0: 'paragraph', Digit1: 'heading1', Digit2: 'heading2', Digit3: 'heading3' };
const SHIFT_BLOCK_KEYS = { Digit7: 'number', Digit8: 'bullet', Digit9: 'quote' };
// Typed at the start of a plain paragraph and followed by a space, these start a block, as in Markdown. So does a number
// with a period, such as "2.".
const MARKDOWN_STARTS = new Map([['#', 'heading1'], ['##', 'heading2'], ['###', 'heading3'], ['>', 'quote'],
    ['-', 'bullet'], ['*', 'bullet']]);
// Typed on both sides of some text, these give it a format when the app turns Markdown shortcuts on.
const MARKDOWN_MARKS = new Map([['**', 'bold'], ['__', 'bold'], ['*', 'italic'], ['_', 'italic'],
    ['~~', 'strikethrough'], ['`', 'code']]);
// A mark opens after anything but a letter, a digit, a backslash or its own character, so snake_case_name and 2*3*4
// stay text. Neither mark has a space on its inner side, and a backslash keeps the closing one from counting too.
const MARKED_TEXT = /(?<![\p{L}\p{N}\\])((?<!\*)\*\*?|(?<!_)__?|(?<!~)~~|(?<!`)`)(?!\s)(?:(?!\1).)+(?<![\s\\])\1$/u;
// Text after a backtick that could still be closed.
const OPEN_CODE = /(?<![\p{L}\p{N}`\\])`(?!\s)[^`]*$/u;
const STARTS_IN_WORD = /^[\p{L}\p{N}]/u;
// Which way each key moves the caret, in left-to-right text.
const CARET_MOVES = { ArrowLeft: -1, ArrowUp: -1, Home: -1, PageUp: -1, ArrowRight: 1, ArrowDown: 1, End: 1, PageDown: 1 };
const KINDS = ['paragraph', 'heading1', 'heading2', 'heading3', 'quote', 'bullet', 'number', 'codeblock', 'rule',
    'table', 'pagebreak'];
const HEADING_TAGS = { heading1: 'h1', heading2: 'h2', heading3: 'h3' };
// A kind of block of the app's own, which the editor learns of by name: a paragraph with the name in data-tb-block,
// as RichTextDocument writes it.
const isOwnBlock = kind => !KINDS.includes(kind) && kind !== 'image' && kind !== 'cell';
// Only the editor's own kinds are looked up in HEADING_TAGS, where a name such as 'constructor' would find something.
const headingTag = kind => Object.hasOwn(HEADING_TAGS, kind) ? HEADING_TAGS[kind] : undefined;
const BLOCKS = new Set(['address', 'article', 'aside', 'blockquote', 'caption', 'center', 'dd', 'details', 'dialog',
    'dir', 'div', 'dl', 'dt', 'fieldset', 'figcaption', 'figure', 'footer', 'form', 'h1', 'h2', 'h3', 'h4', 'h5', 'h6',
    'header', 'hgroup', 'legend', 'li', 'listing', 'main', 'menu', 'nav', 'ol', 'p', 'plaintext', 'pre', 'search',
    'section', 'summary', 'table', 'td', 'th', 'tr', 'ul', 'xmp']);
const SKIPPED = new Set(['head', 'iframe', 'math', 'noembed', 'noframes', 'noscript', 'object', 'script', 'select',
    'style', 'svg', 'template', 'textarea', 'title']);
const PREFORMATTED = new Set(['pre', 'listing', 'xmp', 'plaintext']);
const LISTS = new Set(['ul', 'ol', 'menu', 'dir']);
// The elements that hold one paragraph's own text in the editor, and rules and images, which hold none.
const BLOCK_ELEMENTS = 'p, h1, h2, h3, li, pre, hr, img, td, th';
const TYPING_PAUSE = 1000;
// Keeps each part's text, in the event's JSON, under Blazor Server's default 32 KB message limit, with room for the rest
// of the message.
const MAX_PART_BYTES = 24000;
// The most bytes a UTF-16 unit can take in UTF-8 JSON. A quote mark or backslash takes 2, a control character 6, and so
// does a surrogate half, which JSON escapes when it stands alone.
const jsonBytes = code => code < 0x20 || (code >= 0xd800 && code <= 0xdfff) ? 6 : code === 0x22 || code === 0x5c ? 2
    : code < 0x80 ? 1 : code < 0x800 ? 2 : 3;

// Where the part of a value that begins at start ends. It never ends between the two halves of a surrogate pair, which
// JSON can't carry apart.
function partEnd(html, start) {
    let end = start;
    for (let bytes = 0; end < html.length && bytes + jsonBytes(html.charCodeAt(end)) <= MAX_PART_BYTES; end++) {
        bytes += jsonBytes(html.charCodeAt(end));
    }
    return end < html.length && /[\ud800-\udbff]/.test(html[end - 1]) ? end - 1 : end;
}

// options: { formats, blocks, links, images, mentions, align, direction, language, pageBreak, print, counts, slash,
// markdown, uploads, transformsPaste, readOnly, updateOnInput, updateDelay, splitsValue }, with formats as mark
// names, blocks as kinds, and links and images as URL schemes split by spaces, links null where links aren't
// allowed, images null where images aren't, mentions as the characters that start a mention, null where mentions
// aren't kept, align true where paragraphs can be aligned, direction true where they can have a direction, language
// true where they keep their language, pageBreak the name a page break shows, print the @page rule the text prints
// under, empty for the browser's default page and null where the editor doesn't print, counts true where telemetry
// counts the editor's commands, slash true where a typed slash opens commands, markdown true where marks typed
// around text format it, uploads true where .NET can store an image file, updateDelay in milliseconds, and
// splitsValue false where a value can go to .NET in one event.
export function attachRichTextEditor(root, value, options) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!root) {
        return null;
    }

    const label = root.ownerDocument.getElementById(root.getAttribute('aria-labelledby') ?? '');
    const editor = new Editor(root, label, value, options);
    // Read by the Playwright helper, since the editing area's markup isn't the canonical HTML.
    root.tbHtml = () => editor.value();
    return keepHandle(root, {
        setValue: html => editor.setValue(html),
        setOptions: changed => editor.setOptions(changed),
        setLink: (url, text) => editor.setLink(url, text),
        insertImage: (source, alt) => editor.insertImage(source, alt),
        imageState: () => editor.imageState(),
        setImage: (source, alt) => editor.setImage(source, alt),
        chooseImage: input => editor.chooseImage(input),
        insertHtml: html => editor.insertHtml(html),
        tableState: () => editor.tableState(),
        colorState: () => editor.colorState(),
        languageState: () => editor.languageState(),
        insertPasted: html => editor.insertPasted(html),
        insertCommand: html => editor.insertCommand(html),
        // What an inline AI prompt in the editor's End uses: the editing area and the selection's box, which its panel
        // opens against, the selection's text, and the suggestion the user accepts, in place of that selection.
        area: root,
        holdSelection: () => editor.holdSelection(),
        heldBox: () => editor.heldBox(),
        replaceHeld: text => editor.replaceHeld(text),
        // Hands over the list that shows mention suggestions and the .NET object that searches for them; a null list
        // stops suggesting.
        setMentions: (listbox, events) => editor.setMentions(listbox, events),
        // Sends the value now, as a change event that reaches .NET before this call returns.
        flush: () => editor.send(),
        dispose: () => editor.dispose(),
    });
}

class Editor {
    constructor(root, label, value, options) {
        this.root = root;
        this.selection = null;
        this.storedMarks = null;
        this.undoStack = [];
        this.redoStack = [];
        this.lastEdit = null;
        this.composing = false;
        this.plainPaste = false;
        this.tabLeaves = false;
        this.caretMove = 0;
        this.linkTarget = null;
        // Where the image dialog's image is and what it was, and the pasted or dropped file the dialog is opening for.
        this.imageTarget = null;
        this.imageFile = null;
        this.restoreSelection = false;
        this.dragged = null;
        this.pendingBlocks = new Map();
        this.pendingAll = false;
        // The paragraphs the editing area shows, as of the last render, or null when it must be compared whole.
        this.shown = null;
        this.sendTimer = 0;
        // How many values the editor has sent, which .NET answers in data-sends-answered once the app has them all.
        this.sends = 0;
        this.mentions = null;
        this.commandPlace = null;
        // Takes away what a print put on the page, while one is under way.
        this.endPrint = null;
        this.abort = new AbortController();
        this.setOptions(options);
        this.observer = new MutationObserver(records => {
            this.note(records);
            if (!this.composing) this.readBack();
        });

        const on = (target, type, handler, capture = false) =>
            target?.addEventListener(type, handler, { signal: this.abort.signal, capture });
        on(root, 'beforeinput', event => this.onBeforeInput(event));
        on(root, 'keydown', event => this.onKeyDown(event));
        on(root, 'keyup', () => this.plainPaste = false);
        on(root, 'pointerdown', () => this.caretMove = 0);
        on(root, 'paste', event => this.onPaste(event));
        on(root, 'dragstart', event => {
            // An image dragged by itself would drop a copy, since no range of the document is selected.
            if (event.target.localName === 'img') {
                event.preventDefault();
                return;
            }
            this.selection = this.readSelection() ?? this.selection;
            this.dragged = this.hasRange() ? this.range() : null;
            // Deleting a range that starts or ends in a table empties cells or takes the whole table, which a move
            // can't put back as it was, so such a selection can't be dragged; cut and paste moves it instead.
            const ends = this.dragged
                ? [this.dragged.from, endBeforeBlock(this.doc, this.dragged.from, this.dragged.to)] : [];
            if (ends.some(end => isCell(this.doc[end.block]))) {
                event.preventDefault();
                this.dragged = null;
            }
        });
        on(root, 'dragend', () => this.dragged = null);
        // Without this, some browsers open a dropped file in place of the page.
        on(root, 'dragover', event => {
            const types = event.dataTransfer?.types ?? [];
            if (!this.uploads || this.readOnly || !types.includes('Files') || types.includes('text/html')) return;
            event.preventDefault();
            event.dataTransfer.dropEffect = 'copy';
        });
        on(root, 'drop', event => this.onDrop(event));
        on(root, 'compositionstart', () => this.onCompositionStart());
        on(root, 'compositionend', () => {
            this.composing = false;
            this.readBack();
        });
        this.scope = root.closest('.tb-rich-text-editor');
        on(root, 'focusout', () => this.tabLeaves = false);
        // Moving to either toolbar isn't leaving the editor, but the app's own content there may read the value.
        on(this.scope, 'focusout', event => {
            const next = event.relatedTarget;
            if (!root.contains(next) && !next?.closest('[data-part="floating-toolbar"]')
                && (!this.toolbar?.contains(next) || next.closest('[data-part="toolbar-content"]'))) this.send();
        });
        // Focus coming back from the link or image dialog brings back the selection it was opened on.
        on(root, 'focus', () => {
            if (!this.restoreSelection) return;
            this.restoreSelection = false;
            this.writeSelection();
        });
        // A click on an image selects it whole, as word processors do, so Delete or typing replaces it; browsers would
        // put the caret beside it, outside the editor or nowhere. Shift+click extends the selection over the image.
        on(root, 'click', event => {
            const block = event.target.localName === 'img' ? this.blockElements().indexOf(event.target) : -1;
            if (block < 0) return;
            const anchor = event.shiftKey && this.selection ? this.selection.anchor : { block, offset: 0 };
            const head = anchor.block > block ? { block, offset: 0 } : { block: block + 1, offset: 0 };
            this.selection = { anchor, head };
            this.writeSelection();
            this.updateToolbar();
        });
        // A click on a link places the caret and mustn't follow it, which Blazor's router would do for a link in the
        // app; Ctrl+click (Cmd+click on a Mac) opens it in a new tab, as word processors do.
        on(root, 'click', event => {
            const anchor = event.target.closest?.('a[href]');
            if (!anchor || !root.contains(anchor)) return;
            event.preventDefault();
            // The editor's own window opens it: a browser only lets the window the click was in open another.
            if (isApple() ? event.metaKey : event.ctrlKey) viewOf(root).open(anchor.href, '_blank', 'noopener');
        });
        on(document, 'selectionchange', () => this.onSelectionChange());
        // The label names the editor without a for attribute, so a click on it doesn't focus the editor by itself.
        on(label, 'click', () => {
            // While the HTML source shows, the click goes to it instead.
            const source = root.hidden ? root.parentElement.querySelector('[data-part="source"]') : null;
            if (root.getAttribute('aria-disabled') !== 'true') (source ?? root).focus();
        });
        // The app can show the toolbar later, so its events are heard on the editor around it.
        const onToolbar = (type, handler, capture = false) => on(this.scope, type, event => {
            if (this.toolbar?.contains(event.target)) handler(event);
        }, capture);
        // Pressing a toolbar button must not take the selection out of the editor.
        onToolbar('mousedown', event => {
            if (event.target.closest('[data-format], [data-block], [data-alignment], [data-direction], '
                + '[data-command]')) {
                event.preventDefault();
            }
        });
        // A table menu command runs before the menu closes and moves focus into the editor, so the menu doesn't
        // return focus to its button. A disabled item does nothing, and tableCommand also refuses a command that
        // doesn't fit, since the menu's states can lag a moment behind the caret.
        onToolbar('click', event => {
            const item = event.target.closest('[data-table-command]');
            if (item && item.getAttribute('aria-disabled') !== 'true') this.tableCommand(item.dataset.tableCommand);
        }, true);
        // The script turns the color menu's button off in code, where the browser would still open its menu.
        onToolbar('click', event => {
            if (event.target.closest('[data-part="color-menu"] > [aria-disabled="true"]')) event.preventDefault();
        }, true);
        // The color menu's choice runs the same way; its Default item has no color.
        onToolbar('click', event => {
            const item = event.target.closest('[data-color-command]');
            if (item && item.getAttribute('aria-disabled') !== 'true') this.setColor(item.dataset.colorCommand || null);
        }, true);
        // So does the language menu's; its Default item takes a language off.
        onToolbar('click', event => {
            const item = event.target.closest('[data-language-command]');
            if (item && item.getAttribute('aria-disabled') !== 'true') {
                this.setLanguage(item.dataset.languageCommand || null);
            }
        }, true);
        onToolbar('click', event => {
            const button = event.target
                .closest('[data-format], [data-block], [data-alignment], [data-direction], [data-command]');
            if (!button || button.disabled || button.getAttribute('aria-disabled') === 'true') return;
            if (button.dataset.command === 'find') this.find.toggle();
            else if (button.dataset.command === 'print') this.print();
            else this.runTool(button);
        });

        this.floating = createFloatingToolbar(this.scope, {
            selectionBox: () => this.selectionBox(),
            run: button => this.runTool(button),
            focus: () => this.focusFrom(),
        }, this.abort.signal);
        this.find = createFind(this.scope, {
            texts: () => this.searchTexts(),
            ranges: matches => this.rangesOf(matches),
            caret: () => this.range().from,
            selectedText: () => this.selectedText(),
            focus: match => this.focusFrom(match),
            replace: (matches, text) => this.replaceMatches(matches, text),
            readOnly: () => this.readOnly,
        }, this.abort.signal);
        this.load(value);
        this.observer.observe(root, { childList: true, characterData: true, subtree: true });
        // A button added later, such as Undo when the app turns it on, has no state until this gives it one, and .NET
        // takes the state off the buttons it turns on again, as when the HTML source closes.
        this.toolbarObserver = new MutationObserver(() => {
            this.watchToolbar();
            this.updateToolbar();
        });
        this.watchToolbar();
    }

    get toolbar() {
        return this.scope.querySelector(':scope > .tb-rich-text-editor__toolbar > [data-part="toolbar"]');
    }

    // Watches the toolbar's buttons, and the editor itself for a toolbar that comes later.
    watchToolbar() {
        this.toolbarObserver.disconnect();
        this.toolbarObserver.observe(this.scope, { childList: true });
        if (this.toolbar) {
            this.toolbarObserver.observe(this.toolbar,
                { childList: true, subtree: true, attributeFilter: ['data-disabled'] });
        }
    }

    setOptions(options) {
        // The name of an app's mark or block goes into the editor's HTML as a tag or an attribute, so only a plain
        // name counts.
        const plain = name => /^[a-z][a-z0-9-]*$/.test(name);
        const own = (options.marks ?? '').split(' ')
            .filter(mark => plain(mark) && !MARKS.includes(mark) && mark !== 'color');
        const blocks = options.blocks.split(' ')
            .filter(kind => KINDS.includes(kind) || (plain(kind) && isOwnBlock(kind)));
        this.ownShortcuts = parseShortcuts(options.shortcuts ?? '')
            .filter(each => own.includes(each.name) || (blocks.includes(each.name) && isOwnBlock(each.name)));
        this.schema = {
            formats: new Set([
                ...options.formats.split(' ').filter(mark => MARKS.includes(mark) || mark === 'color'), ...own]),
            marks: new Set(own),
            blocks: new Set(blocks),
            links: options.links === null ? null : options.links.toLowerCase().split(' ').filter(Boolean),
            images: options.images === null ? null : options.images.toLowerCase().split(' ').filter(Boolean),
            mentions: !!options.mentions,
            align: options.align === true,
            direction: options.direction === true,
            language: options.language === true,
        };
        // A paragraph without a direction shows as dir="auto" only where paragraphs can have one.
        const relabeled = (options.pageBreak ?? '') !== this.pageBreakLabel || this.schema.direction !== this.directs;
        this.directs = this.schema.direction;
        this.pageBreakLabel = options.pageBreak ?? '';
        this.pageRule = options.print ?? null;
        this.counts = options.counts === true;
        this.mentionTriggers = options.mentions ?? '';
        this.slash = options.slash === true;
        this.markdown = options.markdown === true;
        this.languages = (options.languages ?? '').split(' ').filter(Boolean);
        this.uploads = options.uploads === true;
        this.transformsPaste = !!options.transformsPaste;
        this.readOnly = !!options.readOnly;
        this.updateOnInput = !!options.updateOnInput;
        this.updateDelay = options.updateDelay ?? 0;
        this.splitsValue = options.splitsValue !== false;
        if (this.doc && relabeled) {
            this.shown = null;
            this.render();
        }
        if (this.doc) this.updateToolbar();
    }

    value() {
        return toHtml(this.doc);
    }

    setValue(html) {
        if (html !== this.value()) this.load(html);
    }

    load(html) {
        this.doc = parseHtml(html, this.schema);
        this.undoStack = [];
        this.redoStack = [];
        this.lastEdit = null;
        this.storedMarks = null;
        this.lastSent = this.value();
        this.selection = null;
        this.shown = null;
        this.render();
        if (this.root.ownerDocument.activeElement === this.root) {
            this.selection = this.endSelection();
            this.writeSelection();
        }
        this.updateToolbar();
        this.find.refresh();
    }

    // The suggestions that mention-suggestions.js runs: the editor finds the mention being typed, places the mark the
    // list opens under, and puts the chosen one in.
    setMentions(listbox, events) {
        this.mentions?.dispose();
        this.mentions = null;
        if (!listbox) return;
        const caret = listbox.parentElement.querySelector('[data-part="mention-caret"]');
        this.mentions = createMentionSuggestions(this.root, listbox, caret, events, {
            find: () => this.mentionQuery(),
            holds: query => this.typedPast(query) !== null,
            placeCaret: query => this.placeMentionCaret(caret, query),
            // The option carries what the mention shows, after its trigger, and its item's id.
            insert: (query, option) => this.slash && query.trigger === '/'
                ? this.runSlashCommand(query, option.dataset.mentionId, events)
                : this.insertMention(query, option.dataset.mentionId ?? null,
                    option.dataset.insert.slice(query.trigger.length)),
        });
        // Marks that the suggestions work, which tests wait for.
        listbox.dataset.ready = '';
    }

    // The trigger and text before the caret, when a trigger starts a word there with no space or mention after it.
    mentionQuery() {
        if (this.readOnly || this.composing || !this.selection || this.hasRange()
            || this.root.ownerDocument.activeElement !== this.root) return null;
        const { block, offset } = this.selection.head;
        if (isCode(this.doc[block])) return null;
        const runs = this.doc[block].runs;
        const text = textOf(runs);
        // The search for a trigger stops at the last mention before the caret.
        let floor = 0;
        let end = 0;
        for (const run of runs) {
            end += run.text.length;
            if (run.mention && end <= offset) floor = end;
        }
        // With slash commands, a slash starts a query as a mention's trigger does.
        const triggers = this.slash ? `${this.mentionTriggers}/` : this.mentionTriggers;
        for (let start = offset - 1; start >= floor && offset - start <= longestMention; start--) {
            if (/\s/.test(text[start])) return null;
            if (triggers.includes(text[start]) && (start === 0 || /[\s([{"']/.test(text[start - 1]))) {
                return { trigger: text[start], place: `${block}:${start}`, block, start, end: offset,
                    text: text.slice(start + 1, offset), kind: this.doc[block].kind,
                    now: this.slash && text[start] === '/' };
            }
        }
        return null;
    }

    // How much was typed after a query since it was found, with its trigger and text still in place and the caret
    // after them in their paragraph. Null when they aren't, or the caret is elsewhere.
    typedPast(query) {
        if (!this.selection || this.hasRange()) return null;
        const { block, offset } = this.selection.head;
        return block === query.block && offset >= query.end
            && textOf(this.doc[block].runs).slice(query.start, query.end) === query.trigger + query.text
            ? offset - query.end : null;
    }

    // Moves the mark the suggestions open under to where the query's trigger is drawn.
    placeMentionCaret(caret, query) {
        const element = this.blockElements()[query.block];
        const range = this.root.ownerDocument.createRange();
        range.setStart(...pointAt(element, query.start));
        range.setEnd(...pointAt(element, query.start + 1));
        const box = range.getBoundingClientRect();
        const frame = caret.offsetParent.getBoundingClientRect();
        const edge = getComputedStyle(element).direction === 'rtl' ? box.right : box.left;
        caret.style.left = `${edge - frame.left + caret.offsetParent.scrollLeft}px`;
        caret.style.top = `${box.top - frame.top + caret.offsetParent.scrollTop}px`;
        caret.style.height = `${box.height}px`;
    }

    // Puts a chosen mention in place of the trigger and the text typed after it, with a space after it to type on.
    // Its text is cleaned as RichTextRun cleans a mention's.
    insertMention(query, id, text) {
        // Text typed since Enter or Tab was pressed stays after the mention, with the caret still after that text;
        // the space that follows the mention stands in for a space typed first.
        const past = this.typedPast(query) ?? 0;
        this.edit(() => {
            const target = this.doc[query.block];
            const space = past > 0 && /[ \xa0]/.test(textOf(target.runs)[query.end]) ? 1 : 0;
            const marks = slice(target.runs, query.start, query.start + 1)[0]?.marks ?? [];
            const mention = { text: query.trigger + text.replace(/[\t\n\r\f\xa0]/g, ' '), marks, link: null,
                mention: { id: id || null, trigger: query.trigger } };
            this.doc[query.block] = { ...target,
                runs: replace(target.runs, query.start, query.end + space,
                    [mention, { text: ' ', marks, link: null }]) };
            const caret = { block: query.block, offset: query.start + mention.text.length + 1 + past - space };
            this.selection = { anchor: caret, head: caret };
        });
    }

    // Takes out the slash and the text typed after it, then runs the command chosen when it is one of the editor's
    // own: a kind of block, a plain paragraph, a rule, a page break or a table. One of the app's own runs in .NET,
    // which is told only now, so what it puts in lands where the slash was.
    runSlashCommand(query, command, events) {
        // Text typed since Enter or Tab was pressed counts as typed after the command, since keys count in the order
        // pressed: it stays, with the caret after it.
        const past = this.typedPast(query) ?? 0;
        const place = { block: query.block, offset: query.start };
        let typed = [];
        this.edit(() => {
            const target = this.doc[query.block];
            this.doc[query.block] = { ...target, runs: replace(target.runs, query.start, query.end, []) };
            const caret = { block: query.block, offset: query.start + past };
            this.selection = { anchor: caret, head: caret };
            // A rule, page break or table goes in at the caret, so that text comes out first and goes back in after it.
            if (['rule', 'pagebreak', 'table'].includes(command)) typed = this.takeTypedSince(place);
        });
        if (command === 'rule' || command === 'pagebreak') this.insertRule(command);
        else if (command === 'table') this.insertTable();
        else if (command === 'paragraph' || this.schema.blocks.has(command)) this.setBlock(command);
        else {
            // What the app's command puts in goes where the slash was, before what is typed until .NET answers.
            this.commandPlace = place;
            // The mark is there until .NET has run the command, for tests to wait on before they leave the editor.
            this.root.dataset.runningCommand = '';
            callDotNet(events, 'OnCommand', command).finally(() => {
                if (this.commandPlace === place) this.commandPlace = null;
                delete this.root.dataset.runningCommand;
            });
        }
        if (typed.length) this.edit(() => this.insertParagraphs([paragraph(typed)]));
    }

    // Takes out the text between a place and the caret after it in the same paragraph, which was typed since a
    // command was chosen there, and leaves the caret at the place. Takes nothing when the caret is elsewhere.
    takeTypedSince(place) {
        const head = this.selection?.head;
        if (!place || !head || this.hasRange() || head.block !== place.block || head.offset <= place.offset) return [];
        const target = this.doc[place.block];
        const typed = slice(target.runs, place.offset, head.offset);
        this.doc[place.block] = { ...target, runs: replace(target.runs, place.offset, head.offset, []) };
        this.selection = { anchor: place, head: place };
        return typed;
    }

    // Does what a button of the toolbar, or of the toolbar over a selection, stands for. The editor takes the focus
    // first, so the link dialog hands it back to the editor when it closes.
    runTool(button) {
        this.root.focus();
        if (button.dataset.format) this.toggleMark(button.dataset.format);
        else if (button.dataset.block) this.setBlock(button.dataset.block);
        else if (button.dataset.alignment) this.setAlign(button.dataset.alignment);
        else if (button.dataset.direction) this.setDirection(button.dataset.direction);
        else if (button.dataset.command === 'link') this.requestLink();
        else if (button.dataset.command === 'rule' || button.dataset.command === 'pagebreak') {
            this.insertRule(button.dataset.command);
        }
        else if (button.dataset.command === 'table') this.insertTable();
        else if (button.dataset.command === 'clear') this.clearFormatting();
        else if (button.dataset.command === 'undo') this.undo();
        else if (button.dataset.command === 'redo') this.redo();
        else this.indent(button.dataset.command === 'indent' ? 1 : -1);
        this.writeSelection();
    }

    // The selected text's box in the window, which the toolbar over a selection is placed by. Null when it
    // shouldn't show: nothing is selected, only code is, the selection is scrolled out of view, the editor is
    // read-only, text is being composed, or the focus is neither in the text nor in that toolbar.
    selectionBox() {
        const page = this.root.ownerDocument;
        const inToolbar = this.scope.contains(page.activeElement)
            && !!page.activeElement.closest('[data-part="floating-toolbar"]');
        if ((page.activeElement !== this.root && !inToolbar) || this.readOnly || this.composing
            || !this.hasRange() || this.onlyCode()) return null;
        const { from, to } = this.range();
        const elements = this.blockElements();
        const range = page.createRange();
        range.setStart(...pointAt(elements[from.block], from.offset));
        range.setEnd(...pointAt(elements[to.block], to.offset));
        const box = range.getBoundingClientRect();
        // The toolbar is drawn over everything, so it goes when the selection is scrolled out of the editing area,
        // or out of anything that scrolls the editor, such as a dialog.
        for (let frame = this.root; frame; frame = frame.parentElement) {
            if (frame !== this.root && viewOf(frame).getComputedStyle(frame).overflow === 'visible') continue;
            const edges = frame.getBoundingClientRect();
            if (box.bottom < edges.top || box.top > edges.bottom) return null;
        }
        return box;
    }

    // What rich-text-find.js asks of the editor.

    // Each block's text to search, or null for a rule or an image.
    searchTexts() {
        return this.doc.map(target => isAtom(target) ? null : textWithoutMentions(target.runs));
    }

    rangesOf(matches) {
        const elements = this.blockElements();
        return matches.map(match => {
            const range = this.root.ownerDocument.createRange();
            range.setStart(...pointAt(elements[match.block], match.start));
            range.setEnd(...pointAt(elements[match.block], match.end));
            return range;
        });
    }

    // The text selected within one block, which the find bar opens with.
    selectedText() {
        const { from, to } = this.range();
        return from.block === to.block ? textOf(slice(this.doc[from.block].runs, from.offset, to.offset)) : '';
    }

    // The find bar hands the focus back as it closes: with its current match selected, or else with the selection
    // the editor had, which the browser wouldn't put back by itself.
    focusFrom(match) {
        if (match) {
            this.selection = { anchor: { block: match.block, offset: match.start },
                head: { block: match.block, offset: match.end } };
        }
        this.root.focus();
        this.writeSelection();
    }

    // An inline AI prompt works on the selection it opened on, which the editor keeps while the focus is in the
    // prompt. Its text is plain, with a line break between paragraphs.
    holdSelection() {
        this.readBack();
        this.held = this.range();
        return this.paragraphsIn(this.held.from, this.held.to)
            .map(target => isAtom(target) ? '' : textOf(target.runs)).join('\n');
    }

    heldBox() {
        const { from, to } = this.held ?? this.range();
        const elements = this.blockElements();
        const range = this.root.ownerDocument.createRange();
        range.setStart(...pointAt(elements[from.block], from.offset));
        range.setEnd(...pointAt(elements[to.block], to.offset));
        const box = range.getBoundingClientRect();
        // A caret in an empty paragraph has no box, so the prompt opens against the editing area.
        return box.height ? box : this.root.getBoundingClientRect();
    }

    // Puts the accepted text in place of the held selection, in its style, as one step to undo, and sends the value,
    // since the focus was in the prompt.
    replaceHeld(text) {
        if (this.readOnly || !this.held) return;
        const { from, to } = this.held;
        this.held = null;
        const paragraphs = plainParagraphs(isCode(this.doc[from.block]) ? spacesForTabs(text) : text,
            this.marksForReplacing(from, to), this.linkForReplacing(from, to));
        this.root.focus();
        this.selection = { anchor: from, head: to };
        this.edit(() => this.insertParagraphs(paragraphs));
        this.send();
    }

    // Replaces each match with the text, in the style of the match's first character, as one step to undo. Later
    // matches go first, so the offsets of earlier ones in the same paragraph still hold.
    replaceMatches(matches, text) {
        if (this.readOnly) return;
        this.edit(() => {
            for (const match of [...matches].reverse()) {
                const target = this.doc[match.block];
                const first = slice(target.runs, match.start, match.start + 1)[0];
                const inserted = text ? [{ text, marks: first.marks, link: first.link }] : [];
                this.doc[match.block] = { ...target, runs: replace(target.runs, match.start, match.end, inserted) };
            }
            const caret = { block: matches[0].block, offset: matches[0].start + text.length };
            this.selection = { anchor: caret, head: caret };
        });
        // The find bar has the focus, so nothing sends the value when the editor is left.
        this.send();
    }

    dispose() {
        this.endPrint?.();
        this.find.dispose();
        this.mentions?.dispose();
        this.abort.abort();
        this.observer.disconnect();
        this.toolbarObserver.disconnect();
        clearTimeout(this.sendTimer);
    }

    // Edits the browser performs itself (typing, composition, spellcheck) are read back from the DOM.

    note(records) {
        for (const record of records) {
            const block = this.blockOf(record.target);
            // Items moved between lists nested in an item, as an extension or execCommand can, change more than it.
            if (block < 0 || (record.type === 'childList' && LISTS.has(record.target.localName))) {
                this.pendingAll = true;
                continue;
            }

            const nodes = this.pendingBlocks.get(block) ?? new Set();
            if (record.type === 'characterData') nodes.add(record.target);
            this.pendingBlocks.set(block, nodes);
        }
    }

    readBack() {
        this.note(this.observer.takeRecords());
        if (!this.pendingAll && !this.pendingBlocks.size) return;
        const pending = [...this.pendingBlocks];
        const elements = this.blockElements();
        const readAll = this.pendingAll || elements.length !== this.doc.length
            || pending.some(([block]) => !elements[block] || this.readOwn(elements[block]).length > 1);
        this.pendingAll = false;
        this.pendingBlocks.clear();
        // A read-only editor puts back whatever an input method or extension changed.
        if (this.readOnly) {
            this.shown = null;
            this.render();
            this.writeSelection();
            return;
        }

        const selection = this.readSelection();
        if (readAll) {
            // The browser changed the paragraphs themselves, so the DOM's own marks and blocks are taken as they are.
            this.checkpoint('type', '');
            this.doc = this.readDocument();
            this.shown = null;
        } else {
            for (const [block, nodes] of pending) {
                const own = this.readOwn(elements[block], this.doc[block].lang)[0]?.runs ?? [];
                const read = isCode(this.doc[block]) ? codeRuns(own) : own;
                // Changes in several text nodes at once can't be told apart, so their marks come from the DOM.
                if (nodes.size > 1) {
                    if (textOf(read) !== textOf(this.doc[block].runs) || !sameRuns(read, this.doc[block].runs)) {
                        this.checkpoint('type', '');
                        this.doc[block] = { ...this.doc[block], runs: read };
                    }
                    continue;
                }

                const caret = selection?.head.block === block ? selection.head.offset : null;
                this.readText(block, textOf(read), caret);
            }
        }

        this.selection = selection ?? this.selection;
        this.render(readAll ? [] : pending.map(([block]) => block));
        this.writeSelection();
        this.changed();
    }

    readDocument() {
        return withText(normalizeTables(normalizeBlocks(readBlocks(this.root, false, this.schema))));
    }

    // A list item's own text, without the lists nested inside it; a clone loses the lang around it, so it's given.
    readOwn(element, lang = undefined) {
        const own = element.cloneNode(true);
        for (const nested of own.querySelectorAll(':scope > ul, :scope > ol')) nested.remove();
        return readBlocks(own, false, this.schema, lang);
    }

    // Applies the browser's change to one paragraph's text; the engine, not the DOM, decides the new text's marks.
    readText(block, after, caret) {
        const runs = this.doc[block].runs;
        const before = textOf(runs);
        if (before === after) return;
        const { start, endBefore, endAfter } = diff(before, after, caret);
        const inserted = after.slice(start, endAfter);
        const replaced = endBefore > start ? slice(runs, start, start + 1)[0] : null;
        const marks = isCode(this.doc[block]) ? [] : this.storedMarks ?? replaced?.marks ?? marksAt(runs, start);
        const link = replaced ? replaced.link : linkInside(runs, start);
        this.checkpoint('type', inserted);
        this.doc[block] = {
            ...this.doc[block], runs: replace(runs, start, endBefore, [{ text: inserted, marks, link }]),
        };
        if (inserted) this.storedMarks = null;
    }

    // Everything else is a cancelable beforeinput that the engine performs on the model.

    onBeforeInput(event) {
        if (this.composing || event.isComposing) return;
        const type = event.inputType;
        const handle = action => {
            event.preventDefault();
            action();
        };

        if (this.readOnly) return handle(() => {});
        if (FORMAT_INPUTS[type]) return handle(() => this.toggleMark(FORMAT_INPUTS[type]));
        if (type === 'formatIndent') return handle(() => this.indent(1));
        if (type === 'formatOutdent') return handle(() => this.indent(-1));
        if (type === 'historyUndo') return handle(() => this.undo());
        if (type === 'historyRedo') return handle(() => this.redo());

        this.readBack();
        this.selection = this.readSelection() ?? this.selection;
        const { from, to } = this.range();
        const collapsed = compare(from, to) === 0;
        const spans = !collapsed && this.spansBlocks(from, to);

        if (type === 'insertParagraph') return handle(() => this.edit(() => this.splitBlock()));
        if (type === 'insertLineBreak') return handle(() => this.edit(() => this.insertText('\n')));
        const start = type === 'insertText' && event.data === ' ' && collapsed ? this.markdownStart(from) : null;
        if (start) return handle(() => this.startBlock(from, start));
        const marked = type === 'insertText' && event.data && collapsed ? this.markedText(from, event.data) : null;
        if (marked) return handle(() => this.formatMarked(from, event.data, marked));
        // The browser types at its own caret, which can sit beside a rule or image until selectionchange moves it.
        if (type === 'insertText' && (this.spansBlocks(from, to) || this.browserCaretBesideAtom())) {
            // What's typed next joins this step, as it does when the browser handles the typing.
            const text = event.data ?? '';
            return handle(() => this.edit(() => this.insertText(text), 'type', text));
        }
        if (type === 'insertText' || type === 'insertReplacementText') return;
        // Drops are handled whole in onDrop.
        if (type === 'deleteByDrag' || type === 'insertFromDrop') return handle(() => {});
        if (type.startsWith('delete')) {
            if (spans) return handle(() => this.edit(() => this.deleteRange(from, endOfLastLine(this.doc, from, to))));
            if (collapsed && from.offset === 0 && type.endsWith('Backward')) {
                return handle(() => this.backspaceAtStart(from.block));
            }
            // Cells never merge, with each other or with the text around their table.
            if (collapsed && from.offset === length(this.doc[from.block].runs) && type.endsWith('Forward')) {
                return handle(() => from.block < this.doc.length - 1 && !isCell(this.doc[from.block])
                    && !isCell(this.doc[from.block + 1]) && this.edit(() => this.join(from.block)));
            }
            return;
        }
        // Other inputs, such as the browser's own links or raw HTML, have no place in this model.
        event.preventDefault();
    }

    onKeyDown(event) {
        if (isComposing(event)) return;
        // A key acts on the browser's own selection, and a key pressed inside a mention would do nothing, so the
        // selection leaves the mention first; the selectionchange that moves it out may not have run yet.
        if (this.browserSelectionInMention()) {
            this.selection = this.readSelection() ?? this.selection;
            this.writeSelection();
        }
        // While suggestions show, Up, Down, Enter, Tab and Escape are the list's.
        if (this.mentions?.onKeyDown(event)) return;
        const move = CARET_MOVES[event.key];
        if (move) {
            // Left and Right follow the paragraph the caret is in, which can run the other way from the editor.
            const focus = this.root.ownerDocument.getSelection()?.focusNode;
            const at = focus?.nodeType === Node.TEXT_NODE ? focus.parentElement : focus;
            const flips = ['ArrowLeft', 'ArrowRight'].includes(event.key)
                && getComputedStyle(this.root.contains(at) ? at : this.root).direction === 'rtl';
            this.caretMove = flips ? -move : move;
        }
        // The keys of an app's mark or block are matched by the character typed, whatever the keyboard's layout. Alt
        // on a Mac and Shift with a digit type another character, so there the key's place on the keyboard stands
        // in. AltGr, which reads as Control with Alt, types a letter and never matches them.
        const held = [event.ctrlKey, event.metaKey, event.altKey, event.shiftKey];
        const byPlace = (event.altKey && isApple()) || (event.shiftKey && /^Digit\d$/.test(event.code));
        const typed = (byPlace ? event.code.replace(/^(Key|Digit)/, '') : event.key).toLowerCase();
        const shortcut = isApple() || !event.getModifierState('AltGraph')
            ? this.ownShortcuts.find(each => each.key === typed
                && each.held.every((modifier, at) => modifier === held[at]))
            : undefined;
        if (shortcut) {
            event.preventDefault();
            this.selection = this.readSelection() ?? this.selection;
            if (this.schema.marks.has(shortcut.name)) this.toggleMark(shortcut.name);
            else this.setBlock(shortcut.name);
            return;
        }

        // Alt+F10 moves to the toolbar over the selection, whose buttons are out of the tab order.
        if (event.key === 'F10' && event.altKey && this.floating.focus()) {
            event.preventDefault();
            return;
        }

        // In a list item or a table, Escape lets the next Tab leave the editor, so a keyboard user is never held in it.
        // The first Escape is marked defaultPrevented so a surrounding dialog stays open; a second one closes it.
        if (event.key === 'Escape') {
            // The toolbar over the selection goes first, until the selection changes.
            if (this.floating.dismiss()) {
                event.preventDefault();
                return;
            }
            if (!this.tabLeaves && this.caretIn(target => isListItem(target.kind) || isCell(target))) {
                event.preventDefault();
                this.tabLeaves = true;
            }
            return;
        }

        if (event.key !== 'Tab' && event.key !== 'Shift') this.tabLeaves = false;
        const mod = isApple() ? event.metaKey : event.ctrlKey;
        // Many keyboards type characters with AltGr, which Windows reports as Ctrl+Alt.
        const altGraph = !isApple() && event.getModifierState('AltGraph');
        const kind = mod && event.altKey && !event.shiftKey && !altGraph ? ALT_BLOCK_KEYS[event.code]
            : mod && event.shiftKey && !event.altKey ? SHIFT_BLOCK_KEYS[event.code] : undefined;
        if (kind) {
            event.preventDefault();
            this.selection = this.readSelection() ?? this.selection;
            this.setBlock(kind);
            return;
        }

        if (event.altKey) return;
        if (event.key === 'Tab' && !event.ctrlKey && !event.metaKey) {
            if (this.tabLeaves) return;
            if (this.caretIn(isCell)) {
                event.preventDefault();
                this.moveToCell(event.shiftKey ? -1 : 1);
                return;
            }
            if (!this.caretIn(target => isListItem(target.kind))) return;
            event.preventDefault();
            this.indent(event.shiftKey ? -1 : 1);
            return;
        }

        const up = event.key === 'ArrowUp';
        if ((up || event.key === 'ArrowDown') && !event.shiftKey && !event.ctrlKey && !event.metaKey
            && this.caretIn(isCode) && this.writeBeyond(up)) {
            event.preventDefault();
            return;
        }

        // Ctrl+Enter (Cmd+Enter on macOS) breaks the page, as in word processors, where page breaks are allowed;
        // elsewhere it does nothing, rather than letting the browser start a paragraph.
        if (event.key === 'Enter' && mod && !event.shiftKey) {
            event.preventDefault();
            if (!this.schema.blocks.has('pagebreak')) return;
            this.selection = this.readSelection() ?? this.selection;
            this.insertRule('pagebreak');
            return;
        }

        // WebKit reports Shift+Enter as a new paragraph, so Enter is handled here; beforeinput covers soft keyboards.
        if (event.key === 'Enter' && !event.ctrlKey && !event.metaKey) {
            event.preventDefault();
            if (this.readOnly) return;
            this.readBack();
            this.selection = this.readSelection() ?? this.selection;
            this.edit(() => event.shiftKey ? this.insertText('\n') : this.splitBlock());
            return;
        }

        // WebKit sends no beforeinput for Backspace at the very start of the editor.
        if (event.key === 'Backspace') {
            if (!this.caretIn(() => true)) return;
            const { to } = this.range();
            if (to.block > 0 || to.offset > 0) return;
            event.preventDefault();
            this.backspaceAtStart(0);
            return;
        }

        if (!mod) return;
        const key = event.key.toLowerCase();
        const mark = (event.shiftKey ? SHIFT_SHORTCUTS : SHORTCUTS)[key];
        if (mark) {
            event.preventDefault();
            // WebKit can report a selection made just before the key only after the key.
            this.selection = this.readSelection() ?? this.selection;
            this.toggleMark(mark);
        } else if (key === 'z') {
            event.preventDefault();
            if (event.shiftKey) this.redo();
            else this.undo();
        } else if (key === 'y' && !event.shiftKey) {
            event.preventDefault();
            this.redo();
        } else if (key === '\\' && !event.shiftKey) {
            event.preventDefault();
            this.selection = this.readSelection() ?? this.selection;
            this.clearFormatting();
        } else if (key === 'k' && !event.shiftKey && !this.readOnly && this.schema.links !== null) {
            event.preventDefault();
            this.requestLink();
        } else if (key === 'f' && !event.shiftKey && this.find.available()) {
            event.preventDefault();
            this.selection = this.readSelection() ?? this.selection;
            this.find.open();
        } else if (key === 'p' && !event.shiftKey && this.pageRule !== null) {
            event.preventDefault();
            this.print();
        } else if (key === 'v' && event.shiftKey) {
            this.plainPaste = true;
        }
    }

    caretIn(test) {
        this.readBack();
        this.selection = this.readSelection() ?? this.selection;
        return !this.readOnly && test(this.doc[this.range().from.block]);
    }

    // Up in the first line of code that starts the text, or Down in the last line of code that ends it, adds an empty
    // paragraph there, since the caret has nowhere else to go.
    writeBeyond(up) {
        const { from } = this.range();
        const outermost = up ? 0 : this.doc.length - 1;
        if (from.block !== outermost || this.hasRange() || !this.onEdgeLine(from, up)) return false;
        this.edit(() => {
            const block = up ? 0 : this.doc.length;
            this.doc.splice(block, 0, paragraph([]));
            this.selection = { anchor: { block, offset: 0 }, head: { block, offset: 0 } };
        });
        return true;
    }

    // Whether the caret is on the first or last line its block shows, counting each line that long text wraps to.
    onEdgeLine({ block, offset }, first) {
        const text = textOf(this.doc[block].runs);
        if ((first ? text.slice(0, offset) : text.slice(offset)).includes('\n')) return false;
        // Where a line wraps, the caret can show at the end of one line or the start of the next. The character after
        // it rules out the first line, and the one before it the last.
        const beside = (first ? [offset, offset - 1] : [offset - 1, offset]).find(at => text[at] && text[at] !== '\n');
        if (beside === undefined) return true;
        const element = this.blockElements()[block];
        const boxOf = at => {
            const range = this.root.ownerDocument.createRange();
            range.setStart(...pointAt(element, at));
            range.setEnd(...pointAt(element, at + 1));
            return range.getBoundingClientRect();
        };
        const [caret, edge] = [boxOf(beside), boxOf(first ? 0 : text.length - 1)];
        return Math.abs(caret.top - edge.top) < caret.height / 2;
    }

    // Tab selects the next cell's text, or adds a row from the last cell, and Shift+Tab selects the previous cell's.
    moveToCell(direction) {
        const { from } = this.range();
        const { first, end } = tableAt(this.doc, from.block);
        const block = from.block + direction;
        if (block < first) return;
        if (block >= end) {
            // The new row's first cell; normalizeTables fills the row out.
            const row = this.doc[end - 1].cell.row + 1;
            this.edit(() => {
                this.doc.splice(end, 0, { kind: 'cell', level: 0, runs: [], cell: { row, column: 0, header: false } });
                this.selection = { anchor: { block: end, offset: 0 }, head: { block: end, offset: 0 } };
            });
            return;
        }
        this.selection = { anchor: { block, offset: 0 }, head: { block, offset: length(this.doc[block].runs) } };
        this.storedMarks = null;
        this.writeSelection();
        this.updateToolbar();
    }

    onPaste(event) {
        event.preventDefault();
        const plain = this.plainPaste;
        this.plainPaste = false;
        if (this.readOnly) return;
        this.readBack();
        this.selection = this.readSelection() ?? this.selection;
        this.insertTransfer(event.clipboardData, plain);
    }

    onDrop(event) {
        event.preventDefault();
        const dragged = this.dragged;
        this.dragged = null;
        if (this.readOnly) return;
        const page = this.root.ownerDocument;
        const point = page.caretPositionFromPoint?.(event.clientX, event.clientY);
        const range = point ? null : page.caretRangeFromPoint?.(event.clientX, event.clientY);
        // WebKit on Linux finds no caret over a page break, so the drop goes by the element under the pointer.
        const node = point?.offsetNode ?? range?.startContainer ?? page.elementFromPoint(event.clientX, event.clientY);
        if (!node || !this.root.contains(node)) return;
        this.readBack();
        let target = this.positionOf(node, point?.offset ?? range?.startOffset ?? 0);
        if (isAtom(this.doc[target.block])) target = this.outOfAtom(target, false);
        const copy = isApple() ? event.altKey : event.ctrlKey;
        if (!dragged || copy) {
            this.root.focus();
            this.selection = { anchor: target, head: target };
            // Move the page's caret too, or the selectionchange from focus() would undo it before a paste transform
            // answers.
            this.writeSelection();
            this.insertTransfer(event.dataTransfer, false);
            return;
        }

        const { from } = dragged;
        const end = endOfLastLine(this.doc, from, dragged.to);
        const to = endBeforeBlock(this.doc, from, end);
        if (compare(target, from) >= 0 && compare(target, to) <= 0) return;
        this.edit(() => {
            const moved = this.paragraphsIn(from, to);
            this.deleteRange(from, end);
            if (compare(target, to) > 0) {
                target = target.block === to.block
                    ? { block: from.block, offset: from.offset + target.offset - to.offset }
                    : { block: target.block - (to.block - from.block), offset: target.offset };
            }
            this.selection = { anchor: target, head: target };
            this.insertParagraphs(moved);
        });
        this.root.focus();
        this.writeSelection();
    }

    onCompositionStart() {
        this.composing = true;
        if (this.readOnly) return;
        this.readBack();
        this.selection = this.readSelection() ?? this.selection;
        // A composition over paragraphs would let the browser merge them its own way, so the engine does it first.
        const { from, to } = this.range();
        if (!this.spansBlocks(from, to)) return;
        if (this.hasRange()) {
            this.edit(() => this.deleteForReplacing(from, to), 'type');
            // The composed text joins this step, however long composing takes.
            this.lastEdit.time = Infinity;
        } else {
            this.writeSelection();
        }
    }

    onSelectionChange() {
        if (this.composing || this.root.ownerDocument.activeElement !== this.root) return;
        const selection = this.readSelection();
        if (!selection) return;
        if (!sameSelection(selection, this.selection)) {
            this.selection = selection;
            this.storedMarks = null;
        }
        // If readSelection moved the caret off a rule or image, or out of a mention, move it on the page too.
        if (this.browserCaretBesideAtom() || this.browserSelectionInMention()) this.writeSelection();
        this.updateToolbar();
        this.mentions?.update(false);
        this.floating.selectionChanged();
    }

    // Whether either end of the browser's selection is inside a mention, where no key would reach the editor.
    browserSelectionInMention() {
        const dom = this.root.ownerDocument.getSelection();
        return [dom.anchorNode, dom.focusNode].some(node => node && this.root.contains(node)
            && (node.nodeType === Node.ELEMENT_NODE ? node : node.parentElement).closest('[data-mention]'));
    }

    browserCaretBesideAtom() {
        const dom = this.root.ownerDocument.getSelection();
        return dom.isCollapsed && this.root.contains(dom.focusNode) && this.besideAtom(dom.focusNode, dom.focusOffset);
    }

    // Whether the browser would replace blocks or a line break along with the selected text, or type outside a block.
    // Firefox's Select all starts outside an only block, even an empty one, and its triple-click selects a line's
    // nodes, where typing takes the line break before them too.
    spansBlocks(from, to) {
        const { anchorNode, focusNode, isCollapsed } = this.root.ownerDocument.getSelection();
        return from.block !== to.block || endBeforeBreak(this.doc, from, to) !== to
            || [anchorNode, focusNode].some(node => node
                && (this.blockOf(node) < 0 || (!isCollapsed && node.nodeType !== Node.TEXT_NODE)));
    }

    // Whether a point is on a rule or image, or between paragraphs beside one, where a caret crossing it lands.
    besideAtom(node, offset) {
        if (['hr', 'img'].includes((node.nodeType === Node.ELEMENT_NODE ? node : node.parentElement)?.localName)) {
            return true;
        }
        if (this.blockOf(node) >= 0) return false;
        const position = this.positionOf(node, offset);
        return isAtom(this.doc[position.block]) || (position.offset === 0 && isAtom(this.doc[position.block - 1]));
    }

    // Paste and drop: HTML keeps its formats and blocks, and plain text takes those of where it goes. A block of code
    // takes the plain text, where there is any. An image file goes to the image dialog, unless there is HTML to put in.
    insertTransfer(data, plain) {
        const copied = data?.getData('text/plain') ?? '';
        const inCode = isCode(this.doc[this.range().from.block]);
        const text = inCode ? spacesForTabs(copied) : copied;
        plain ||= inCode && !!text;
        const html = plain ? '' : data?.getData('text/html') ?? '';
        const pasted = html ? readBlocks(parseDocument(html), true, this.schema) : null;
        const file = plain || pasted?.length || !this.uploads ? undefined
            : [...data?.files ?? []].find(each => each.type.startsWith('image/'));
        if (file) return this.requestImage(file);
        if (pasted?.length === 0 || (!pasted && !text)) return;
        const { from, to } = this.range();
        const marks = this.storedMarks ?? this.marksForReplacing(from, to);
        const link = this.linkForReplacing(from, to);
        const paragraphs = pasted ?? plainParagraphs(text, marks, link);
        if (this.transformsPaste) {
            // Marks a paste that's waiting on the app's transform; test helpers wait for the mark to clear.
            this.root.dataset.pasting = '';
            this.dispatchInParts('tb-rich-text-paste', toHtml(paragraphs));
        } else {
            this.edit(() => this.insertParagraphs(paragraphs));
        }
    }

    // What the app's paste transform returned goes in at the caret.
    insertPasted(html) {
        delete this.root.dataset.pasting;
        const pasted = readBlocks(parseDocument(html), true, this.schema);
        if (this.readOnly || !pasted.length) return;
        this.readBack();
        this.edit(() => this.insertParagraphs(pasted));
    }

    // Puts in the HTML of one of the app's slash commands.
    insertCommand(html) {
        const blocks = readBlocks(parseDocument(html), true, this.schema);
        if (this.readOnly || !blocks.length) return;
        this.readBack();
        this.edit(() => {
            // What was typed since the command was chosen comes out first, and goes back in after what it puts in.
            const typed = this.takeTypedSince(this.commandPlace);
            this.commandPlace = null;
            this.insertBlocks(blocks);
            if (typed.length) this.insertParagraphs([paragraph(typed)]);
        });
    }

    // Puts in the app's HTML where the caret is, or was before the focus left, or at the end if the editor never had
    // it, and sends the value. Says whether anything went in.
    insertHtml(html) {
        const blocks = readBlocks(parseDocument(html), true, this.schema);
        if (this.readOnly || this.composing || !blocks.length) return false;
        this.readBack();
        this.selection ??= this.endSelection();
        this.restoreSelection = false;
        this.root.focus();
        this.edit(() => {
            // A cell takes only text, so a rule or image alone goes in after the table, as from the toolbar.
            if (blocks.every(isAtom)) this.leaveTable();
            this.insertBlocks(blocks);
        });
        this.send();
        return true;
    }

    // Text joins the line the caret is in, as pasted text does, but a heading, quote, list or block of code goes
    // between what is before the caret and what is after it, where a paste would make its first and last blocks part of
    // that line.
    insertBlocks(blocks) {
        const { from, to } = this.range();
        const apart = this.deleteForReplacing(from, to);
        if (!isCode(this.doc[this.selection.anchor.block])) {
            this.makeRoom(blocks, inserted => holdsText(inserted) && inserted.kind !== 'paragraph');
        }
        this.insertParagraphs(blocks, apart);
    }

    // Splits the paragraph at the caret, so a first or last block that stands alone doesn't join its text, and leaves
    // the caret where the blocks go in.
    makeRoom(blocks, standsAlone) {
        const { block, offset } = this.selection.anchor;
        const target = this.doc[block];
        if (!holdsText(target)) return;
        const after = slice(target.runs, offset);
        const above = standsAlone(blocks.at(-1)) && after.length ? [{ ...target, runs: after }] : [];
        const under = offset > 0 && standsAlone(blocks[0]) ? [paragraph(above.length ? [] : after)] : [];
        const line = above.length || under.length ? slice(target.runs, 0, offset) : target.runs;
        this.doc.splice(block, 1, { ...target, runs: line }, ...under, ...above);
        if (under.length) {
            const caret = { block: block + 1, offset: 0 };
            this.selection = { anchor: caret, head: caret };
        }
    }

    // Model edits.

    edit(change, kind = 'edit', text = '') {
        this.checkpoint(kind, text);
        change();
        this.doc = normalizeTables(normalizeBlocks(this.doc));
        this.render();
        this.writeSelection();
        if (!this.hasRange()) this.showCaret();
        this.changed();
    }

    // A range inside one table empties the cells it covers and keeps the table; one that reaches outside a table takes
    // the whole table.
    deleteRange(from, to) {
        to = endBeforeBlock(this.doc, from, to);
        from = startAfterTable(this.doc, from, to);
        if (from.block !== to.block && isCell(this.doc[from.block]) && isCell(this.doc[to.block])
            && tableAt(this.doc, from.block).first === tableAt(this.doc, to.block).first) {
            for (let block = from.block; block <= to.block; block++) {
                const runs = this.doc[block].runs;
                this.doc[block] = { ...this.doc[block], runs: normalize([
                    ...(block === from.block ? slice(runs, 0, from.offset) : []),
                    ...(block === to.block ? slice(runs, to.offset) : [])]) };
            }
            this.selection = { anchor: from, head: from };
            return;
        }
        if (from.block !== to.block && isCell(this.doc[from.block])) {
            from = { block: tableAt(this.doc, from.block).first, offset: 0 };
        }
        if (from.block !== to.block && isCell(this.doc[to.block])) {
            const last = tableAt(this.doc, to.block).end - 1;
            to = { block: last, offset: length(this.doc[last].runs) };
        }
        // A range that starts on a rule, image or table takes it along: what's left takes the kind of the block it ends
        // in, or is plain. A range inside one cell keeps the cell.
        const keeps = target => !isAtom(target) && (!isCell(target) || from.block === to.block);
        const [first, last] = [this.doc[from.block], this.doc[to.block]];
        // A block keeps its kind when all that goes is whole blocks above it.
        const above = from.block !== to.block && !from.offset && !to.offset && !isAllText(this.doc, from, to);
        const kept = keeps(first) && !above ? first : keeps(last) ? last : paragraph([]);
        const merged = normalize([...spokenIn(slice(first.runs, 0, from.offset), first.lang, kept.lang),
            ...spokenIn(slice(last.runs, to.offset), last.lang, kept.lang)]);
        joinLists(this.doc, kept, to.block);
        this.doc.splice(from.block, to.block - from.block + 1, { ...kept, runs: merged });
        this.selection = { anchor: from, head: from };
    }

    // Deletes a range to put something in its place, and says whether it left out the block the range ends at the start
    // of. In Chromium and WebKit a triple-click on a line selects up to that block, as a click on an image does in any
    // browser, and what goes in would join it. All of the text can end that way too, in an empty paragraph, which goes.
    deleteForReplacing(from, to) {
        if (isAllText(this.doc, from, to)) {
            this.deleteRange(from, to);
            return false;
        }
        to = endBeforeBreak(this.doc, from, to);
        const above = this.doc[to.block - 1];
        // When the last thing selected is a rule, image or table, the blocks are deleted whole, and what's left of the
        // first one, or an empty paragraph, takes their place.
        if (from.block < to.block - 1 && !to.offset && !holdsText(above) && holdsText(this.doc[to.block])) {
            const first = this.doc[from.block];
            const place = holdsText(first) ? { ...first, runs: slice(first.runs, 0, from.offset) } : paragraph([]);
            this.deleteRange({ block: from.block, offset: 0 }, to);
            const caret = { block: this.selection.anchor.block, offset: length(place.runs) };
            this.doc.splice(caret.block, 0, place);
            this.selection = { anchor: caret, head: caret };
            return true;
        }
        const apart = from.block < to.block && !to.offset && startsLine(this.doc[from.block], from.offset)
            && (holdsText(above) || from.block === to.block - 1);
        this.deleteRange(from, apart ? { block: to.block - 1, offset: length(above.runs) } : to);
        return apart;
    }

    paragraphsIn(from, to) {
        const paragraphs = [];
        for (let block = from.block; block <= to.block; block++) {
            paragraphs.push({ ...this.doc[block], runs: slice(this.doc[block].runs,
                block === from.block ? from.offset : 0, block === to.block ? to.offset : Infinity) });
        }
        return paragraphs;
    }

    insertText(text) {
        const { from: start, to } = this.range();
        const marks = this.storedMarks ?? this.marksForReplacing(start, to);
        const link = this.linkForReplacing(start, to);
        this.deleteForReplacing(start, to);
        const from = this.selection.anchor;
        const target = this.doc[from.block];
        this.doc[from.block] = {
            ...target, runs: replace(target.runs, from.offset, from.offset, [{ text, marks, link }]),
        };
        const caret = { block: from.block, offset: from.offset + text.length };
        this.selection = { anchor: caret, head: caret };
        this.storedMarks = null;
    }

    // Pasted plain paragraphs take the kind of the one at the caret, and so does the first unless the caret starts it.
    // The first also takes the caret paragraph's alignment, direction and language unless the caret starts it; the
    // others keep their own, or take the caret paragraph's when they have none. Text that joins a paragraph in another
    // language keeps its own as a run's language. A pasted rule, page break or image leaves the text around it in
    // paragraphs of their own. One pasted last gets a paragraph after it for the caret (a plain one, in the same
    // direction and language, at the end of a heading or of code), and one pasted at the document's start gets one
    // before it. In a block of code, pasted text becomes lines of the code. Code pasted among other text stands apart
    // from it, unless it's a single line, which joins it.
    // What takes the place of whole blocks needs no empty line after it, so there an empty last paragraph is left out.
    insertParagraphs(paragraphs, replaced = false) {
        const { from: start, to } = this.range();
        const apart = this.deleteForReplacing(start, to) || replaced;
        const final = paragraphs.at(-1);
        if (apart && paragraphs.length > 1 && holdsText(final) && !final.runs.length) {
            paragraphs = paragraphs.slice(0, -1);
        }
        const place = this.doc[this.selection.anchor.block];
        if (isCode(place)) paragraphs = asCode(paragraphs);
        else if (place.runs.length && paragraphs.length === 1 && isCode(paragraphs[0])
            && !textOf(paragraphs[0].runs).includes('\n')) paragraphs = [{ ...paragraphs[0], kind: 'paragraph' }];
        else this.makeRoom(paragraphs, isCode);
        const from = this.selection.anchor;
        const target = this.doc[from.block];
        // In a cell, the pasted blocks become lines of its text, without rules and images.
        if (isCell(target)) {
            const inserted = paragraphs.filter(pasted => !isAtom(pasted)).flatMap((pasted, i) => {
                const runs = spokenIn(pasted.runs, pasted.lang, target.lang);
                return i ? [{ text: '\n', marks: [], link: null }, ...runs] : runs;
            });
            this.doc[from.block] = { ...target, runs: replace(target.runs, from.offset, from.offset, inserted) };
            const caret = { block: from.block, offset: from.offset + length(inserted) };
            this.selection = { anchor: caret, head: caret };
            this.storedMarks = null;
            return;
        }
        // A rule, image or table that goes into a block of code takes the place of a line break on either side of it.
        const text = textOf(target.runs);
        const replaces = (pasted, at) => isCode(target) && !holdsText(pasted) && text[at] === '\n' ? 1 : 0;
        const before = slice(target.runs, 0, from.offset - replaces(paragraphs[0], from.offset - 1));
        const after = slice(target.runs, from.offset + replaces(paragraphs.at(-1), from.offset));
        const plain = paragraph([], 'paragraph', 0, undefined, target.dir, target.lang);
        const last = paragraphs.length - 1;
        // The first list pasted goes on with the list it's pasted into, or else with the one above when it starts at
        // that one's next number.
        const numbered = target.kind === 'number';
        const isItem = ({ kind, level }) => kind === 'number' && level === (numbered ? target.level : 0);
        // Items dragged from this document leave their lists, as copied ones do. An item read at a level it doesn't go in
        // at gets its list from where it lands.
        const lists = normalizeBlocks(paragraphs.map(pasted => ({ ...pasted, list: undefined })))
            .map(({ list, level }, i) => level === paragraphs[i].level ? list : undefined);
        const pastedList = lists[paragraphs.findIndex(isItem)];
        const above = numbered ? target.list : this.doc.slice(0, from.block).findLast(isItem)?.list;
        const next = above?.first + this.doc.slice(0, from.block).filter(({ list }) => list === above).length;
        const goesOn = pastedList && (numbered || next === pastedList.first);
        const blocks = paragraphs.flatMap((pasted, i) => {
            const head = i === 0 ? before : [];
            const tail = i === last ? after : [];
            if (isAtom(pasted) || isCell(pasted)) {
                const needsHead = i === 0 && (from.block === 0 || needsRoom(this.doc[from.block - 1], pasted));
                return [...(head.length ? [{ ...target, runs: head }]
                    : needsHead ? [isCode(target) ? plain : { ...target, runs: [] }] : []), pasted,
                    ...(i === last ? [(headingTag(target.kind) || isCode(target)) && !tail.length ? plain
                        : { ...target, runs: tail }] : [])];
            }
            const joins = i === 0 && from.offset > 0;
            const kind = joins || pasted.kind === 'paragraph' ? target : pasted;
            const align = joins ? target.align : pasted.align ?? target.align;
            const dir = joins ? target.dir : pasted.dir ?? target.dir;
            const lang = joins ? target.lang : pasted.lang ?? target.lang;
            const runs = [...spokenIn(head, target.lang, lang), ...spokenIn(pasted.runs, pasted.lang, lang),
                ...spokenIn(tail, target.lang, lang)];
            return [{ ...paragraph(normalize(runs), kind.kind, kind.level, align, dir, lang), start: kind.start,
                list: kind === target ? target.list : goesOn && lists[i] === pastedList ? above : lists[i] }];
        });
        const spaced = withRoomBetweenTables(blocks);
        // After a rule, image or table, the caret can go to the next block when that one holds text.
        const below = this.doc[from.block + 1];
        const goesToNext = apart && !holdsText(paragraphs.at(-1)) && below && holdsText(below);
        if (goesToNext) spaced.pop();
        this.doc.splice(from.block, 1, ...spaced);
        const end = from.block + spaced.length - 1;
        const caret = goesToNext ? { block: end + 1, offset: 0 }
            : { block: end, offset: length(blocks.at(-1).runs) - length(after) };
        this.selection = { anchor: caret, head: caret };
        this.storedMarks = null;
    }

    // Enter moves an empty list item or quote out a level, and a heading split at its end goes on as a paragraph in
    // the heading's direction and language. In code it adds a line, or on an empty last line, leaves the code.
    splitBlock() {
        const { from: start, to } = this.range();
        const marks = this.storedMarks ?? this.marksForReplacing(start, to);
        this.deleteForReplacing(start, to);
        const from = this.selection.anchor;
        const target = this.doc[from.block];
        // A cell holds no paragraphs, so Enter breaks its line.
        if (isCell(target)) {
            this.insertText('\n');
            return;
        }
        if (!target.runs.length && target.kind !== 'paragraph' && !headingTag(target.kind)) {
            this.doc[from.block] = outdented(target);
            this.sayKind(from.block, target.kind);
            return;
        }

        if (isCode(target)) {
            if (from.offset < length(target.runs) || !textOf(target.runs).endsWith('\n')) {
                this.insertText('\n');
                return;
            }
            this.doc.splice(from.block, 1, { ...target, runs: slice(target.runs, 0, from.offset - 1) },
                paragraph([], 'paragraph', 0, undefined, undefined, target.lang));
            const caret = { block: from.block + 1, offset: 0 };
            this.selection = { anchor: caret, head: caret };
            this.say('paragraph');
            return;
        }

        // A plain paragraph of "```" starts a block of code, as in Markdown, with or without the name of the code's
        // language, which isn't kept.
        if (target.kind === 'paragraph' && from.offset === length(target.runs)
            && /^```[\w+#.-]*$/.test(textOf(target.runs)) && this.schema.blocks.has('codeblock')) {
            this.doc[from.block] = paragraph([], 'codeblock', 0, undefined, undefined, target.lang);
            this.selection = { anchor: { block: from.block, offset: 0 }, head: { block: from.block, offset: 0 } };
            this.storedMarks = null;
            this.say('codeblock');
            return;
        }

        // A plain paragraph of "---" becomes a rule, as in Markdown.
        if (target.kind === 'paragraph' && textOf(target.runs) === '---' && this.schema.blocks.has('rule')) {
            this.doc[from.block] = paragraph([]);
            this.selection = { anchor: { block: from.block, offset: 0 }, head: { block: from.block, offset: 0 } };
            this.insertParagraphs([paragraph([], 'rule')]);
            return;
        }

        const after = slice(target.runs, from.offset);
        const next = headingTag(target.kind) && !after.length
            ? paragraph([], 'paragraph', 0, undefined, target.dir, target.lang) : { ...target, runs: after };
        this.doc.splice(from.block, 1, { ...target, runs: slice(target.runs, 0, from.offset) }, next);
        const caret = { block: from.block + 1, offset: 0 };
        this.selection = { anchor: caret, head: caret };
        // A new empty paragraph keeps the formatting the caret had, as word processors do.
        this.storedMarks = after.length ? null : marks;
    }

    // Backspace at the start of a list item or quote takes its list or quote away first, as word processors do. It
    // turns a heading that starts the text into a paragraph, and code into a paragraph for each line.
    // At a cell's start it does nothing, and just after a table it moves into the last cell, since cells never merge.
    backspaceAtStart(block) {
        const target = this.doc[block];
        if (isCell(target)) return;
        if (target.kind === 'quote' || isListItem(target.kind) || isOwnBlock(target.kind)
            || (block === 0 && headingTag(target.kind))) {
            this.edit(() => this.doc[block] = outdented(target));
            this.sayKind(block, target.kind);
        } else if (isCode(target)) {
            this.edit(() => this.doc.splice(block, 1, ...linesOf(target)));
            this.sayKind(block, target.kind);
        } else if (block > 0 && isCell(this.doc[block - 1])) {
            const caret = { block: block - 1, offset: length(this.doc[block - 1].runs) };
            this.selection = { anchor: caret, head: caret };
            this.writeSelection();
            this.updateToolbar();
        } else if (block > 0 && isAtom(this.doc[block - 1])) {
            this.edit(() => {
                this.doc.splice(block - 1, 1);
                this.selection = { anchor: { block: block - 1, offset: 0 }, head: { block: block - 1, offset: 0 } };
            });
        } else if (block > 0) {
            this.edit(() => this.join(block - 1));
        }
    }

    join(block) {
        const offset = length(this.doc[block].runs);
        const next = this.doc[block + 1];
        // Code stays code when an empty paragraph above it goes.
        if (!offset && isCode(next)) {
            this.doc.splice(block, 1);
            this.selection = { anchor: { block, offset }, head: { block, offset } };
            return;
        }
        const runs = normalize([...this.doc[block].runs, ...spokenIn(next.runs, next.lang, this.doc[block].lang)]);
        joinLists(this.doc, this.doc[block], block + 1);
        this.doc.splice(block, 2, { ...this.doc[block], runs });
        this.selection = { anchor: { block, offset }, head: { block, offset } };
    }

    // The first selected block and the one after the last, as slice takes them. A selection that ends at the start of a
    // block, as Shift+Down from the start of a line makes, leaves that block out.
    selectedBlocks() {
        const { from, to } = this.range();
        return [from.block, to.block > from.block && !to.offset ? to.block : to.block + 1];
    }

    // Whether the selection, or the caret, is only in blocks of code, which take no formats or links.
    onlyCode() {
        return this.doc.slice(...this.selectedBlocks()).every(isCode);
    }

    toggleMark(mark) {
        if (this.readOnly || !this.schema.formats.has(mark)) return;
        this.readBack();
        if (this.onlyCode()) return;
        const { from, to } = this.range();
        if (compare(from, to) === 0) {
            const current = this.storedMarks ?? marksAt(this.doc[from.block].runs, from.offset);
            this.storedMarks = current.includes(mark) ? current.filter(m => m !== mark) : withMark(current, mark);
            this.updateToolbar();
            this.say(mark, this.storedMarks.includes(mark));
            return;
        }
        const before = this.markState(mark);
        const add = before !== 'on';
        this.edit(() => {
            for (let block = from.block; block <= to.block; block++) {
                const start = block === from.block ? from.offset : 0;
                const end = block === to.block ? to.offset : Infinity;
                this.doc[block] = { ...this.doc[block], runs: mapRuns(this.doc[block].runs, start, end,
                    run => ({ ...run, marks: add ? withMark(run.marks, mark) : run.marks.filter(m => m !== mark) })) };
            }
        });
        // A selection with no text takes no format.
        if (this.markState(mark) !== before) this.say(mark, add);
    }

    // Says the kind of block an edit turned a paragraph into, if it did.
    sayKind(block, before) {
        if (this.doc[block].kind !== before) this.say(this.doc[block].kind);
    }

    // Has .NET say a format, which is on or off, or a kind of block, since the focus isn't on the toolbar button that
    // shows it. An empty name says that the formats were cleared.
    say(name, on = null) {
        this.root.dispatchEvent(new CustomEvent('tb-rich-text-format', { bubbles: true, detail: { name, on } }));
    }

    markState(mark) {
        const { from, to } = this.range();
        if (compare(from, to) === 0) {
            return (this.storedMarks ?? marksAt(this.doc[from.block].runs, from.offset)).includes(mark) ? 'on' : 'off';
        }
        let some = false;
        let all = true;
        for (let block = from.block; block <= to.block; block++) {
            const start = block === from.block ? from.offset : 0;
            const end = block === to.block ? to.offset : Infinity;
            if (isCode(this.doc[block])) continue;
            for (const run of slice(this.doc[block].runs, start, end)) {
                if (/^\n*$/.test(run.text)) continue;
                if (run.marks.includes(mark)) some = true;
                else all = false;
            }
        }
        return some ? (all ? 'on' : 'mixed') : 'off';
    }

    // Turns the selected paragraphs into this kind of block, or back into plain paragraphs when all of them are.
    // Paragraphs turned into code become one block with a line for each, and code turned into another kind becomes a
    // block for each line.
    setBlock(kind) {
        if (this.readOnly || (kind !== 'paragraph' && !this.schema.blocks.has(kind))) return;
        this.readBack();
        const { from, to } = this.range();
        const [first, end] = this.selectedBlocks();
        const blocks = this.doc.slice(first, end);
        const next = this.blockState(kind) === 'on' ? 'paragraph' : kind;
        if (blocks.every(target => target.kind === next || !holdsText(target))) return;
        this.edit(() => {
            const lines = next === 'codeblock' ? asCode(blocks)
                : blocks.flatMap(target => isCode(target) ? linesOf(target) : [target]);
            const changed = lines.map(target => !holdsText(target) ? target : {
                ...target, kind: next, level: isListItem(next) && isListItem(target.kind) ? target.level : 0,
            });
            this.doc.splice(first, blocks.length, ...changed);
            // The selection keeps its text, since a line break in code and the end of a paragraph count the same.
            const moved = ({ block, offset }) => {
                if (block >= end) return { block: block + changed.length - blocks.length, offset };
                let rest = blocks.slice(0, block - first)
                    .reduce((sum, target) => sum + length(target.runs) + 1, offset);
                let at = 0;
                while (rest > length(changed[at].runs)) rest -= length(changed[at++].runs) + 1;
                return { block: first + at, offset: rest };
            };
            const selection = this.selection ?? { anchor: from, head: to };
            this.selection = { anchor: moved(selection.anchor), head: moved(selection.head) };
            if (next === 'codeblock') this.storedMarks = null;
        });
        this.say(next);
    }

    // The kind of block the text before the caret starts, as heading1 for '#'; null outside a plain paragraph, or for a
    // kind the editor doesn't allow.
    markdownStart({ block, offset }) {
        const target = this.doc[block];
        const text = textOf(target.runs).slice(0, offset);
        const kind = target.kind !== 'paragraph' ? null
            : /^[0-9]{1,9}\.$/.test(text) ? 'number' : MARKDOWN_STARTS.get(text);
        return kind && this.schema.blocks.has(kind) ? kind : null;
    }

    // The space goes in as its own step, so undo brings back the typed text.
    startBlock(from, kind) {
        this.edit(() => this.insertText(' '));
        this.edit(() => {
            const target = this.doc[from.block];
            let above = from.block - 1;
            while (this.doc[above]?.level > 0) above--;
            // "1." right under a numbered list goes on with that list, as in Markdown.
            const number = Number.parseInt(textOf(target.runs), 10);
            const goesOn = number === 1 && this.doc[above]?.kind === 'number';
            this.doc[from.block] = {
                ...paragraph(slice(target.runs, from.offset + 1), kind, 0, target.align, target.dir, target.lang),
                start: kind === 'number' && !goesOn ? number : undefined,
            };
            const caret = { block: from.block, offset: 0 };
            this.selection = { anchor: caret, head: caret };
        });
        this.say(kind);
    }

    // The marked text the typed character completes, as the last * of **bold** does: its format, where its opening mark
    // starts, and the length of each mark. Null inside a word, in code, and for a format the editor doesn't allow.
    markedText({ block, offset }, typed) {
        const target = this.doc[block];
        if (!this.markdown || isCode(target)) return null;
        const text = textWithoutMentions(target.runs);
        const found = MARKED_TEXT.exec(text.slice(0, offset) + typed);
        if (!found || STARTS_IN_WORD.test(text.slice(offset))) return null;
        const mark = MARKDOWN_MARKS.get(found[1]);
        // Marks after an open backtick are likely part of the code it starts, as in `__init__`.
        if (mark !== 'code' && this.schema.formats.has('code') && OPEN_CODE.test(text.slice(0, found.index))) {
            return null;
        }
        const inCode = [this.storedMarks ?? marksAt(target.runs, offset), marksAt(target.runs, found.index + 1)]
            .some(marks => marks.includes('code'));
        return this.schema.formats.has(mark) && !inCode ? { mark, start: found.index, length: found[1].length } : null;
    }

    // The character goes in as typing first, so undo brings back the text with its marks.
    formatMarked({ block, offset }, typed, { mark, start, length }) {
        const marks = this.storedMarks ?? marksAt(this.doc[block].runs, offset);
        this.edit(() => this.insertText(typed), 'type', typed);
        this.edit(() => {
            const target = this.doc[block];
            const end = offset + typed.length;
            const text = slice(target.runs, start + length, end - length)
                .map(run => ({ ...run, marks: withMark(run.marks, mark) }));
            this.doc[block] = { ...target, runs: replace(target.runs, start, end, text) };
            const caret = { block, offset: end - 2 * length };
            this.selection = { anchor: caret, head: caret };
            // Typing goes on with the formats from before the closing mark.
            this.storedMarks = marks;
        });
        this.say(mark, true);
    }

    blockState(kind) {
        const kinds = this.doc.slice(...this.selectedBlocks()).filter(holdsText).map(target => target.kind);
        if (!kinds.length) return 'off';
        return kinds.every(each => each === kind) ? 'on' : kinds.some(each => each === kind) ? 'mixed' : 'off';
    }

    // A rule or page break goes in at the caret, splitting its paragraph, with the caret in the paragraph after it.
    insertRule(kind = 'rule') {
        if (this.readOnly || !this.schema.blocks.has(kind)) return;
        this.readBack();
        this.edit(() => {
            this.leaveTable();
            this.insertParagraphs([paragraph([], kind)]);
        });
        if (kind === 'pagebreak') this.used('page_break');
    }

    // Aligns the selected paragraphs that can be aligned; start takes their alignment off.
    setAlign(align) {
        if (this.readOnly || !this.schema.align || !ALIGNMENTS.includes(align)) return;
        this.readBack();
        const [first, end] = this.selectedBlocks();
        const value = align === 'start' ? undefined : align;
        const blocks = this.doc.slice(first, end);
        if (!blocks.some(canAlign)) return;
        if (blocks.some(target => canAlign(target) && target.align !== value)) {
            this.edit(() => {
                for (let block = first; block < end; block++) {
                    const target = this.doc[block];
                    if (canAlign(target)) {
                        this.doc[block] = paragraph(target.runs, target.kind, target.level, value, target.dir,
                            target.lang);
                    }
                }
            });
        }
        this.used('align');
    }

    // Gives the selected paragraphs that can have a direction this one, 'ltr' or 'rtl', or takes it off when they all
    // have it already, so each button toggles.
    setDirection(dir) {
        if (this.readOnly || !this.schema.direction || !DIRECTIONS.includes(dir)) return;
        this.readBack();
        const [first, end] = this.selectedBlocks();
        if (!this.doc.slice(first, end).some(canAlign)) return;
        const value = this.directionState(dir) === 'on' ? undefined : dir;
        this.edit(() => {
            for (let block = first; block < end; block++) {
                const target = this.doc[block];
                if (canAlign(target)) {
                    this.doc[block] = paragraph(target.runs, target.kind, target.level, target.align, value,
                        target.lang);
                }
            }
        });
        this.used('direction');
    }

    // On when every selected paragraph that can have a direction has this one.
    directionState(dir) {
        const directed = this.doc.slice(...this.selectedBlocks()).filter(canAlign);
        return directed.length && directed.every(target => target.dir === dir) ? 'on' : 'off';
    }

    // On when every selected paragraph that can be aligned has this alignment.
    alignState(align) {
        const aligned = this.doc.slice(...this.selectedBlocks()).filter(canAlign);
        return aligned.length && aligned.every(target => (target.align ?? 'start') === align) ? 'on' : 'off';
    }

    // Prints the text alone. Until the browser says printing is over, or the window gets the focus back, a copy of the
    // text sits at the end of the page's body, styled by the page's stylesheets as the editor's text is and under the
    // page setup's @page rule, and the print rules show it in place of everything else.
    print() {
        this.endPrint?.();
        this.readBack();
        const page = this.root.ownerDocument;
        const view = viewOf(this.root);
        const copy = page.createElement('div');
        copy.className = 'tb-rich-text-editor__content tb-rich-text-editor__printed';
        // Paper is light whatever the app's theme, and the text keeps the editor's direction.
        copy.dataset.tbTheme = 'light';
        copy.dir = view.getComputedStyle(this.root).direction;
        copy.innerHTML = this.value();
        // A constructed style sheet, since a strict content security policy blocks a style element without a nonce.
        const sheet = new view.CSSStyleSheet();
        sheet.replaceSync(this.pageRule ?? '');
        page.adoptedStyleSheets = [...page.adoptedStyleSheets, sheet];
        page.body.append(copy);
        const listening = new AbortController();
        const end = () => {
            listening.abort();
            copy.remove();
            page.adoptedStyleSheets = page.adoptedStyleSheets.filter(each => each !== sheet);
            this.endPrint = null;
        };
        this.endPrint = end;
        view.addEventListener('afterprint', end, { signal: listening.signal });
        // The window getting the focus back also ends the print, in case a browser never sends afterprint. Safari on
        // iOS returns from print() with its dialog still open, but the window gets the focus back only as it closes.
        view.addEventListener('focus', end, { signal: listening.signal });
        this.used('print');
        view.print();
    }

    // Tells .NET of a command telemetry counts, where it counts the editor's commands.
    used(action) {
        if (this.counts) {
            this.root.dispatchEvent(new CustomEvent('tb-rich-text-used', { bubbles: true, detail: { action } }));
        }
    }

    // A table of three columns, with a header row and two more rows, goes in at the caret, with the caret in its
    // first cell.
    insertTable() {
        if (this.readOnly || !this.schema.blocks.has('table')) return;
        this.readBack();
        this.edit(() => {
            this.leaveTable();
            const start = this.range().from.block;
            this.insertParagraphs([0, 1, 2].flatMap(row => [0, 1, 2]
                .map(column => ({ kind: 'cell', level: 0, runs: [], cell: { row, column, header: row === 0 } }))));
            const first = this.doc.findIndex((target, i) => i >= start && isTableStart(target));
            this.selection = { anchor: { block: first, offset: 0 }, head: { block: first, offset: 0 } };
        });
    }

    // A rule, page break, image or table chosen from the toolbar in a table goes in after that table.
    leaveTable() {
        const { from } = this.range();
        if (!isCell(this.doc[from.block])) return;
        const { end } = tableAt(this.doc, from.block);
        if (end === this.doc.length) this.doc.push(paragraph([]));
        this.selection = { anchor: { block: end, offset: 0 }, head: { block: end, offset: 0 } };
    }

    // Colors the selection, or the next text typed when nothing is selected; a null color takes the color off.
    setColor(color) {
        if (this.readOnly || !this.schema.formats.has('color') || (color && !COLORS.includes(color))) return;
        this.readBack();
        const recolor = marks => color ? withMark(marks, COLOR + color) : marks.filter(mark => !isColor(mark));
        const { from, to } = this.range();
        this.root.focus();
        if (this.onlyCode()) return;
        if (compare(from, to) === 0) {
            this.storedMarks = recolor(this.storedMarks ?? marksAt(this.doc[from.block].runs, from.offset));
            this.updateToolbar();
            return;
        }
        this.edit(() => {
            for (let block = from.block; block <= to.block; block++) {
                const start = block === from.block ? from.offset : 0;
                const end = block === to.block ? to.offset : Infinity;
                this.doc[block] = { ...this.doc[block], runs: mapRuns(this.doc[block].runs, start, end,
                    run => ({ ...run, marks: recolor(run.marks) })) };
            }
        });
    }

    // The color of the selection, or of the next text typed, for the color menu: a tone's name, '' for none, and
    // null where the selection has more than one.
    colorState() {
        const colorOf = marks => marks.find(isColor)?.slice(COLOR.length) ?? '';
        const { from, to } = this.range();
        if (compare(from, to) === 0) {
            return colorOf(this.storedMarks ?? marksAt(this.doc[from.block].runs, from.offset));
        }
        let found = null;
        for (let block = from.block; block <= to.block; block++) {
            if (isCode(this.doc[block])) continue;
            const start = block === from.block ? from.offset : 0;
            const end = block === to.block ? to.offset : Infinity;
            for (const run of slice(this.doc[block].runs, start, end)) {
                if (/^\n*$/.test(run.text)) continue;
                const color = colorOf(run.marks);
                if (found !== null && found !== color) return null;
                found = color;
            }
        }
        return found ?? '';
    }

    // Puts the selected text in this language, or with null takes its own off, so it's read in its paragraph's. A
    // paragraph whose text is all selected takes the language itself and its runs lose theirs; so does the paragraph
    // at the caret when nothing is selected, but its runs keep theirs.
    setLanguage(lang) {
        if (this.readOnly || !this.schema.language || (lang && !this.languages.includes(lang))) return;
        this.readBack();
        const { from, to } = this.range();
        const caret = compare(from, to) === 0;
        const unspoken = runs => runs.map(run => ({ ...run, marks: run.marks.filter(mark => !isLanguage(mark)) }));
        this.root.focus();
        this.edit(() => {
            for (let block = from.block; block <= to.block; block++) {
                const target = this.doc[block];
                const length = textOf(target.runs).length;
                const start = block === from.block ? from.offset : 0;
                const end = block === to.block ? to.offset : length;
                // A selection that ends at the start of a paragraph, or starts at the end of one, leaves it alone.
                if (isAtom(target) || (!caret && start === end && (block === from.block || block === to.block))) {
                    continue;
                }
                // A block of code is in one language throughout.
                if (caret || isCode(target) || (start === 0 && end >= length)) {
                    const { lang: _, ...rest } = target;
                    const runs = caret ? spokenIn(target.runs, undefined, lang ?? undefined)
                        : normalize(unspoken(target.runs));
                    this.doc[block] = lang ? { ...rest, runs, lang } : { ...rest, runs };
                } else {
                    const mark = lang && lang !== target.lang ? LANG + lang : null;
                    this.doc[block] = { ...target, runs: mapRuns(target.runs, start, end, run => {
                        const [own] = unspoken([run]);
                        return mark ? { ...own, marks: withMark(own.marks, mark) } : own;
                    }) };
                }
            }
        });
        this.used('language');
    }

    // The language of the selection's letters, or of the paragraph at the caret when nothing is selected, for the
    // language menu: a tag, '' for none, and null where the letters are in more than one.
    languageState() {
        const { from, to } = this.range();
        if (compare(from, to) === 0) return this.doc[from.block].lang ?? '';
        let found = null;
        for (let block = from.block; block <= to.block; block++) {
            const target = this.doc[block];
            const start = block === from.block ? from.offset : 0;
            const end = block === to.block ? to.offset : Infinity;
            for (const run of slice(target.runs, start, end)) {
                if (!/\p{L}/u.test(run.text)) continue;
                const lang = run.marks.find(isLanguage)?.slice(LANG.length) ?? target.lang ?? '';
                if (found !== null && found !== lang) return null;
                found = lang;
            }
        }
        return found ?? this.doc[from.block].lang ?? '';
    }

    // Where the caret is, for the table menu.
    tableState() {
        this.readBack();
        const { from } = this.range();
        const target = this.doc[from.block];
        if (!isCell(target)) return { inCell: false, inHeaderRow: false, hasHeaderRow: false };
        const hasHeaderRow = tableRows(this.doc, tableAt(this.doc, from.block).first)[0]
            .every(cell => cell.cell.header);
        return { inCell: true, inHeaderRow: hasHeaderRow && target.cell.row === 0, hasHeaderRow };
    }

    // The table menu's commands, on the table the caret is in. A new row is plain, and a new column's cells are
    // header cells where the cell beside them is.
    tableCommand(command) {
        if (this.readOnly) return;
        this.readBack();
        const { from } = this.range();
        if (!isCell(this.doc[from.block])) return;
        // A plain row above the header row would make the header a body row.
        if (command === 'rowAbove' && this.tableState().inHeaderRow) return;
        this.root.focus();
        this.edit(() => {
            const { first, end } = tableAt(this.doc, from.block);
            const rows = tableRows(this.doc, first);
            let { row, column } = this.doc[from.block].cell;
            let offset = 0;
            const blank = header => ({ kind: 'cell', level: 0, runs: [], cell: { row: -1, column: -1, header } });
            if (command === 'rowAbove' || command === 'rowBelow') {
                row += command === 'rowBelow' ? 1 : 0;
                rows.splice(row, 0, rows[0].map(() => blank(false)));
            } else if (command === 'columnLeft' || command === 'columnRight') {
                const next = column + (command === 'columnRight' ? 1 : 0);
                for (const cells of rows) cells.splice(next, 0, blank(cells[column].cell.header));
                column = next;
            } else if (command === 'deleteRow') {
                rows.splice(row, 1);
                row = Math.min(row, rows.length - 1);
            } else if (command === 'deleteColumn') {
                for (const cells of rows) cells.splice(column, 1);
                column = Math.min(column, rows[0].length - 1);
            } else if (command === 'header') {
                const header = !rows[0].every(cell => cell.cell.header);
                rows[0] = rows[0].map(cell => ({ ...cell, cell: { ...cell.cell, header } }));
                offset = from.offset;
            }
            // Deleting the last row or column, or the table, leaves the caret where the table was.
            if (command === 'deleteTable' || !rows.length || !rows[0].length) {
                this.doc.splice(first, end - first);
                if (first === this.doc.length) this.doc.push(paragraph([]));
                this.selection = { anchor: { block: first, offset: 0 }, head: { block: first, offset: 0 } };
                return;
            }
            // Numbered here, not left to normalizeTables: a row put above the first one would leave the old first
            // cell at row 0, column 0, which starts a new table.
            const cells = rows.flatMap((cells, r) => cells.map((target, c) => target.cell.row === r
                && target.cell.column === c ? target : { ...target, cell: { ...target.cell, row: r, column: c } }));
            this.doc.splice(first, end - first, ...cells);
            const caret = { block: first + row * rows[0].length + column, offset };
            this.selection = { anchor: caret, head: caret };
        });
    }

    // Takes every format off the selection, or at a caret off the text typed next; links, languages and blocks stay.
    clearFormatting() {
        if (this.readOnly) return;
        this.readBack();
        const { from, to } = this.range();
        const unformatted = marks => marks.filter(isLanguage);
        if (compare(from, to) === 0) {
            const marks = this.storedMarks ?? marksAt(this.doc[from.block].runs, from.offset);
            this.storedMarks = unformatted(marks);
            this.updateToolbar();
            if (this.storedMarks.length < marks.length) this.say('');
            return;
        }
        const runs = this.paragraphsIn(from, to).flatMap(target => target.runs);
        if (!runs.some(run => unformatted(run.marks).length < run.marks.length)) return;
        this.edit(() => {
            for (let block = from.block; block <= to.block; block++) {
                const start = block === from.block ? from.offset : 0;
                const end = block === to.block ? to.offset : Infinity;
                this.doc[block] = { ...this.doc[block], runs: mapRuns(this.doc[block].runs, start, end,
                    run => ({ ...run, marks: unformatted(run.marks) })) };
            }
        });
        this.say('');
    }

    // Moves a caret just before the given block off a rule, page break or image:
    // to the next text's start, or back to the previous text's end.
    outOfAtom(position, backward) {
        const after = this.doc.findIndex((target, i) => i >= position.block && !isAtom(target));
        const before = this.doc.findLastIndex((target, i) => i < position.block && !isAtom(target));
        if (before >= 0 && (backward || after < 0)) return { block: before, offset: length(this.doc[before].runs) };
        return after >= 0 ? { block: after, offset: 0 } : position;
    }

    // Moves the selected list items a level in or out; a list item moved out of its outermost list leaves the list.
    indent(change) {
        if (this.readOnly) return;
        this.readBack();
        const [first, end] = this.selectedBlocks();
        const blocks = this.doc.slice(first, end).map(target => !isListItem(target.kind) ? target
            : change > 0 ? { ...target, level: target.level + 1, start: undefined, list: undefined }
                : outdented(target));
        const before = this.doc[first].kind;
        // An item that can't move, such as a list's first, keeps its place and its number.
        const moves = normalizeBlocks([...this.doc.slice(0, first), ...blocks]).slice(first)
            .map((target, i) => target.level !== this.doc[first + i].level
                || target.kind !== this.doc[first + i].kind);
        if (!moves.includes(true)) return;

        this.edit(() => blocks.forEach((target, i) => {
            if (moves[i]) this.doc[first + i] = target;
        }));
        this.sayKind(first, before);
    }

    // Typing over a selection keeps the formatting of its first character.
    marksForReplacing(from, to) {
        const runs = this.doc[from.block].runs;
        return compare(from, to) < 0 && from.offset < length(runs)
            ? slice(runs, from.offset, from.offset + 1)[0].marks
            : marksAt(runs, from.offset);
    }

    // Typing over a selection keeps its first character's link too, and at a caret, only a link the caret is inside.
    linkForReplacing(from, to) {
        const runs = this.doc[from.block].runs;
        return compare(from, to) < 0 && from.offset < length(runs)
            ? linkAt(runs, from.offset)
            : linkInside(runs, from.offset);
    }

    // Links: the editor asks .NET for its link dialog, and puts in what the dialog returns.

    requestLink() {
        if (this.readOnly || this.schema.links === null) return;
        this.readBack();
        this.selection = this.readSelection() ?? this.selection;
        if (this.onlyCode()) return;
        const target = this.linkRange();
        this.linkTarget = target;
        this.restoreSelection = true;
        this.root.dispatchEvent(new CustomEvent('tb-rich-text-link', {
            bubbles: true, detail: { link: this.linkIn(target), insert: compare(target.from, target.to) === 0 },
        }));
    }

    // Images: .NET opens its image dialog from the Image button, or when the editor asks it to for a pasted or dropped
    // file.

    // The alt text of the image that is all the selection holds, as after a click on it, which the dialog then changes.
    // Its address stays here, since a data URL can be longer than a message to a server may be.
    imageState() {
        this.readBack();
        const { from, to } = this.range();
        const held = !this.hasRange() ? [] : this.paragraphsIn(from, endBeforeBlock(this.doc, from, to))
            .flatMap((target, i) => target.runs.length || isAtom(target) ? [from.block + i] : []);
        const image = held.length === 1 ? this.doc[held[0]].image : undefined;
        this.imageTarget = image ? { block: held[0], image } : null;
        return image ? { alt: image.alt } : null;
    }

    // Gives the image its new alt text, and a new address unless source is null. The app may have loaded another value
    // while the dialog was open, so the image is found by its place and address.
    setImage(source, alt) {
        const { block, image } = this.imageTarget ?? {};
        this.imageTarget = null;
        if (this.readOnly || !image || this.doc[block]?.image?.source !== image.source) return;
        this.root.focus();
        const changed = { source: source ?? image.source, alt };
        if (changed.source !== image.source || alt !== image.alt) {
            this.edit(() => this.doc[block] = { ...this.doc[block], image: changed });
        }
        this.writeSelection();
    }

    requestImage(file) {
        this.imageFile = file;
        this.restoreSelection = true;
        this.root.dispatchEvent(new CustomEvent('tb-rich-text-image', { bubbles: true }));
    }

    // Puts the file in the dialog's own file input, as a drop on that field does, once Blazor listens to the input.
    chooseImage(input) {
        const choose = () => {
            if (!('ready' in input.dataset) || !this.imageFile) return;
            waiting.disconnect();
            const chosen = new (viewOf(input).DataTransfer)();
            chosen.items.add(this.imageFile);
            this.imageFile = null;
            input.files = chosen.files;
            input.dispatchEvent(new Event('change', { bubbles: true }));
        };
        const waiting = new MutationObserver(choose);
        waiting.observe(input, { attributeFilter: ['data-ready'] });
        choose();
    }

    // An image from the dialog goes in where the selection was before the dialog took focus, or at the end if the
    // editor never had a selection, the same way a pasted image goes in.
    insertImage(source, alt) {
        if (this.readOnly || this.schema.images === null) return;
        this.selection ??= this.endSelection();
        this.root.focus();
        this.edit(() => {
            this.leaveTable();
            this.insertParagraphs([{ kind: 'image', level: 0, runs: [], image: { source, alt } }]);
        });
        this.writeSelection();
    }

    // The selection, or at a caret in or next to a link, the whole link.
    linkRange() {
        const { from, to } = this.range();
        const runs = this.doc[from.block].runs;
        const link = compare(from, to) !== 0 ? null
            : (from.offset > 0 ? linkAt(runs, from.offset - 1) : null) ?? linkAt(runs, from.offset);
        if (link === null) return { from, to };
        let start = from.offset;
        while (start > 0 && linkAt(runs, start - 1) === link) start--;
        let end = from.offset;
        while (end < length(runs) && linkAt(runs, end) === link) end++;
        return { from: { block: from.block, offset: start }, to: { block: from.block, offset: end } };
    }

    // The link every character of the range outside code has, or null when they differ or have none.
    linkIn({ from, to }) {
        let link;
        for (let block = from.block; block <= to.block; block++) {
            if (isCode(this.doc[block])) continue;
            const start = block === from.block ? from.offset : 0;
            const end = block === to.block ? to.offset : Infinity;
            for (const run of slice(this.doc[block].runs, start, end)) {
                if (link === undefined) link = run.link;
                else if (run.link !== link) return null;
            }
        }
        return link ?? null;
    }

    // Puts the dialog's URL on the range it was opened on, or takes the link off with null; at a caret, it inserts the
    // text, or else the URL, as a link.
    setLink(url, text) {
        const target = this.linkTarget;
        this.linkTarget = null;
        this.restoreSelection = false;
        if (!target || this.readOnly || target.to.block >= this.doc.length) return;
        const { from, to } = target;
        const collapsed = compare(from, to) === 0;
        if (collapsed && url === null) return;
        this.root.focus();
        this.edit(() => {
            if (collapsed) {
                const inserted = (text || url).replace(/[\t\n\r\f\xa0]/g, ' ');
                const runs = this.doc[from.block].runs;
                const marks = this.storedMarks ?? marksAt(runs, from.offset);
                this.doc[from.block] = { ...this.doc[from.block],
                    runs: replace(runs, from.offset, from.offset, [{ text: inserted, marks, link: url }]) };
                const caret = { block: from.block, offset: from.offset + inserted.length };
                this.selection = { anchor: caret, head: caret };
                this.storedMarks = null;
                return;
            }
            for (let block = from.block; block <= to.block; block++) {
                const start = block === from.block ? from.offset : 0;
                const end = block === to.block ? to.offset : Infinity;
                this.doc[block] = { ...this.doc[block],
                    runs: mapRuns(this.doc[block].runs, start, end,
                        run => run.mention ? run : { ...run, link: url }) };
            }
            this.selection = { anchor: to, head: to };
        });
    }

    // History: each step keeps only the paragraphs it replaced, with typing grouped into word-sized steps.

    checkpoint(kind, text) {
        const now = Date.now();
        const last = this.lastEdit;
        const step = this.undoStack.at(-1);
        // A change across paragraphs checkpoints each one, and a new step has no selectionAfter until it closes.
        const continues = kind === 'type' && last?.kind === 'type' && now - last.time < TYPING_PAUSE
            && !/\s$/.test(last.text) && step
            && (!step.selectionAfter || sameSelection(this.selection, step.selectionAfter));
        if (!continues) {
            if (step) step.before = null;
            // Paragraphs are never changed in place, so a copy of the list is enough to compare against later.
            this.undoStack.push({ before: [...this.doc], selectionBefore: this.selection });
            this.redoStack = [];
        }
        this.lastEdit = { kind, time: now, text };
    }

    // Shrinks the open step to the paragraphs that differ, once its change is made.
    closeStep() {
        const step = this.undoStack.at(-1);
        if (!step?.before) return;
        const before = step.before;
        let start = 0;
        while (start < before.length && start < this.doc.length && before[start] === this.doc[start]) start++;
        let end = 0;
        while (end < before.length - start && end < this.doc.length - start
            && before[before.length - 1 - end] === this.doc[this.doc.length - 1 - end]) end++;
        step.start = start;
        step.removed = before.slice(start, before.length - end);
        step.added = this.doc.slice(start, this.doc.length - end);
        step.selectionAfter = this.selection;
        // Typing that continues the step compares against the same starting point.
        step.before = this.lastEdit?.kind === 'type' ? before : null;
    }

    undo() {
        this.step(this.undoStack, this.redoStack, true);
    }

    redo() {
        this.step(this.redoStack, this.undoStack, false);
    }

    step(from, to, back) {
        if (this.composing || this.readOnly) return;
        this.readBack();
        const entry = from.pop();
        if (!entry?.removed) return;
        const [current, restored] = back ? [entry.added, entry.removed] : [entry.removed, entry.added];
        this.doc.splice(entry.start, current.length, ...restored);
        if (!this.doc.length) this.doc = [paragraph([])];
        to.push(entry);
        this.selection = back ? entry.selectionBefore : entry.selectionAfter;
        this.storedMarks = null;
        this.lastEdit = null;
        this.render();
        this.writeSelection();
        this.showCaret();
        this.changed(false);
    }

    // Rendering and selection: the editor holds the same lists and quotes as the value, with spaces as typed.

    // Paragraph objects are never changed in place, so one that is the same object as last shown is left alone. The
    // rest are drawn again, and so are the blocks the browser edited itself (touched, by index), which may hold markup
    // the model doesn't.
    render(touched = []) {
        if (this.shown) this.renderChange(this.shown, touched);
        else this.renderAll();
        this.shown = [...this.doc];
        this.root.toggleAttribute('data-empty',
            this.doc.length === 1 && this.doc[0].kind === 'paragraph' && !this.doc[0].runs.length);
        this.observer.takeRecords();
    }

    renderAll() {
        // Compared as the browser writes both, since it writes some attributes unlike documentHtml, such as a < in alt.
        // Safe: documentHtml escapes all text and each href, src and alt, and its only tags are the blocks', images',
        // marks' and links'.
        const shown = document.createElement('template');
        shown.innerHTML = documentHtml(this.doc, false, this.pageBreakLabel, this.schema.direction);
        if (this.root.innerHTML !== shown.innerHTML) {
            const elements = this.blockElements();
            if (elements.length === this.doc.length) {
                this.doc.forEach((target, i) => updateBlock(elements[i], target, this.schema.direction,
                    parentLanguage(this.doc, i)));
            }
            // Changed lists or quotes, or anything else the browser left in the editor, mean rewriting it whole.
            if (this.root.innerHTML !== shown.innerHTML) this.root.innerHTML = shown.innerHTML;
        }
    }

    // Changed paragraphs that keep their element's shape are written into it; otherwise the top-level elements (a
    // paragraph, list, quote or table) around the change are written again.
    renderChange(before, touched) {
        const doc = this.doc;
        let start = 0;
        while (start < before.length && start < doc.length && before[start] === doc[start]) start++;
        let end = 0;
        while (end < before.length - start && end < doc.length - start
            && before[before.length - 1 - end] === doc[doc.length - 1 - end]) end++;
        // The browser edits a block in place, so the list of blocks keeps its length.
        for (const block of touched) {
            start = Math.min(start, block);
            end = Math.min(end, doc.length - 1 - block);
        }
        let oldEnd = before.length - end;
        let newEnd = doc.length - end;
        // Each check of the elements' count below catches anything else the browser left in the editor, and then the
        // editor is compared whole.
        if (oldEnd === newEnd && doc.slice(start, newEnd).every((target, i) => sameShape(before[start + i], target))) {
            if (start === newEnd) return;
            const elements = this.blockElements();
            if (elements.length !== doc.length) return this.renderAll();
            for (let block = start; block < newEnd; block++) {
                updateBlock(elements[block], doc[block], this.schema.direction, parentLanguage(doc, block));
            }
            return;
        }

        const continues = (blocks, block) => block < blocks.length && continuesGroup(blocks, block);
        let from = start;
        while (from > 0 && (continues(before, from) || continues(doc, from))) from--;
        while (oldEnd < before.length && (continues(before, oldEnd) || continues(doc, newEnd))) {
            oldEnd++;
            newEnd++;
        }
        const first = groupsIn(before, 0, from);
        const replaced = groupsIn(before, from, oldEnd);
        if (this.root.children.length !== first + replaced + groupsIn(before, oldEnd, before.length)) {
            return this.renderAll();
        }
        const next = this.root.children[first + replaced] ?? null;
        for (let group = 0; group < replaced; group++) this.root.children[first].remove();
        const shown = document.createElement('template');
        // Safe, as in renderAll.
        shown.innerHTML = documentHtml(doc.slice(from, newEnd), false, this.pageBreakLabel, this.schema.direction);
        this.root.insertBefore(shown.content, next);
    }

    blockElements() {
        return [...this.root.querySelectorAll(BLOCK_ELEMENTS)];
    }

    blockOf(node) {
        const element = (node.nodeType === Node.ELEMENT_NODE ? node : node.parentElement)?.closest(BLOCK_ELEMENTS);
        return element && element !== this.root && this.root.contains(element)
            ? this.blockElements().indexOf(element) : -1;
    }

    readSelection() {
        const selection = this.root.ownerDocument.getSelection();
        if (!selection.rangeCount || !this.root.contains(selection.anchorNode)) return null;
        const anchor = this.positionOf(selection.anchorNode, selection.anchorOffset);
        const head = this.positionOf(selection.focusNode, selection.focusOffset);
        if (!selection.isCollapsed || !this.besideAtom(selection.focusNode, selection.focusOffset)) {
            return { anchor, head };
        }
        // A caret can't rest on a rule or image: a key moves it on past one, and a point goes to the side it's on.
        const backward = this.caretMove !== 0 ? this.caretMove < 0 : isAtom(this.doc[head.block]);
        const caret = this.outOfAtom(head, backward);
        return { anchor: caret, head: caret };
    }

    positionOf(node, offset) {
        const elements = this.blockElements();
        const block = this.blockOf(node);
        if (block >= 0) return { block, offset: offsetAt(elements[block], node, offset) };
        // A point between paragraphs, in the editor or a list or quote around them, is the start of the next one.
        const point = this.root.ownerDocument.createRange();
        point.setStart(node, Math.min(offset, node.nodeType === Node.TEXT_NODE ? node.data.length
            : node.childNodes.length));
        const next = elements.findIndex(element => point.comparePoint(element, 0) >= 0);
        if (next >= 0) return { block: next, offset: 0 };
        const last = elements.length - 1;
        if (last < 0) return { block: 0, offset: 0 };
        return { block: last, offset: length(this.readOwn(elements[last])[0]?.runs ?? []) };
    }

    writeSelection() {
        const page = this.root.ownerDocument;
        if (!this.selection || page.activeElement !== this.root) return;
        const elements = this.blockElements();
        const { anchor, head } = this.selection;
        const [anchorNode, anchorOffset] = pointAt(elements[anchor.block], anchor.offset);
        const [focusNode, focusOffset] = pointAt(elements[head.block], head.offset);
        page.getSelection().setBaseAndExtent(anchorNode, anchorOffset, focusNode, focusOffset);
    }

    // Scrolls to the caret, or to the end of the selection that moves. The browser does so only after the edits it
    // makes itself, such as typing.
    showCaret() {
        const page = this.root.ownerDocument;
        if (page.activeElement !== this.root) return;
        const { focusNode, focusOffset } = page.getSelection();
        const caret = page.createRange();
        caret.setStart(focusNode, focusOffset);
        scrollToRange(caret);
    }

    hasRange() {
        return !!this.selection && compare(this.selection.anchor, this.selection.head) !== 0;
    }

    range() {
        const selection = this.selection ?? this.endSelection();
        return compare(selection.anchor, selection.head) <= 0
            ? { from: selection.anchor, to: selection.head }
            : { from: selection.head, to: selection.anchor };
    }

    endSelection() {
        const end = { block: this.doc.length - 1, offset: length(this.doc.at(-1).runs) };
        return { anchor: end, head: end };
    }

    updateToolbar() {
        const floating = this.scope.querySelector(':scope > [data-part="floating-toolbar"]');
        const buttons = [this.toolbar, floating]
            .flatMap(bar => [...bar?.querySelectorAll('[data-format], [data-block], [data-alignment], [data-direction]')
                ?? []]);
        for (const button of buttons) {
            const state = button.dataset.format ? this.markState(button.dataset.format)
                : button.dataset.alignment ? this.alignState(button.dataset.alignment)
                : button.dataset.direction ? this.directionState(button.dataset.direction)
                : this.blockState(button.dataset.block);
            button.setAttribute('aria-pressed', state === 'mixed' ? 'mixed' : String(state === 'on'));
        }
        // Turns off the buttons that would do nothing to the selection, such as formats and links in code, or headings
        // in a table. One .NET turned off, as in a read-only editor, stays off.
        const selected = this.doc.slice(...this.selectedBlocks());
        for (const [names, works] of [
            ['[data-format], [data-command="link"], [data-command="clear"], [data-part="color-menu"] > '
                + '[data-part="trigger"]', !this.onlyCode()],
            ['[data-block]', selected.some(holdsText)],
            ['[data-alignment], [data-direction]', selected.some(canAlign)],
            ['[data-command="indent"], [data-command="outdent"]', selected.some(target => isListItem(target.kind))],
        ]) {
            for (const button of this.toolbar?.querySelectorAll(names) ?? []) {
                if (!works) button.setAttribute('aria-disabled', 'true');
                else if (!('disabled' in button.dataset)) button.removeAttribute('aria-disabled');
            }
        }
        this.toolbar?.querySelector('[data-command="undo"]')
            ?.setAttribute('aria-disabled', String(!this.undoStack.length));
        this.toolbar?.querySelector('[data-command="redo"]')
            ?.setAttribute('aria-disabled', String(!this.redoStack.length));
    }

    // The value goes to .NET as the field asks: when focus leaves, or on each change after its delay.

    changed(edited = true) {
        // The field's count follows input events, but edits the engine makes itself, such as a paste or an undo, fire none.
        this.root.dispatchEvent(new Event('input', { bubbles: true }));
        if (edited) this.closeStep();
        this.updateToolbar();
        this.mentions?.update(true);
        this.find.refresh();
        this.floating.update();
        clearTimeout(this.sendTimer);
        if (this.updateOnInput) this.sendTimer = setTimeout(() => this.send(), this.updateDelay);
    }

    send() {
        clearTimeout(this.sendTimer);
        const html = this.value();
        if (html === this.lastSent) return;
        this.lastSent = html;
        this.root.dataset.sends = String(++this.sends);
        // Each part's handler finishes before the next browser event, so a click right after leaving sees the value.
        this.dispatchInParts('tb-rich-text-change', html);
    }

    dispatchInParts(name, html) {
        for (let start = 0; ;) {
            const end = this.splitsValue ? partEnd(html, start) : html.length;
            const continues = end < html.length;
            this.root.dispatchEvent(new CustomEvent(name,
                { bubbles: true, detail: { html: html.slice(start, end), continues } }));
            if (!continues) return;
            start = end;
        }
    }
}

// Paragraph helpers.

// An aligned paragraph has its alignment, 'center', 'end' or 'justify', in align; one aligned to the start has none.
// A paragraph with a direction has it, 'ltr' or 'rtl', in dir; one that follows its text has none. A paragraph with a
// language has its tag in lang. A numbered item has its list in list, which its list's items share wherever they are, so
// their numbers follow as items come and go; one whose number doesn't follow from the item before it has it in start.
const paragraph = (runs, kind = 'paragraph', level = 0, align = undefined, dir = undefined, lang = undefined) =>
    ({ kind, level, runs, ...align ? { align } : {}, ...dir ? { dir } : {}, ...lang ? { lang } : {} });
const ALIGNMENTS = ['start', 'center', 'end', 'justify'];
const DIRECTIONS = ['ltr', 'rtl'];
// A list's markers stay at its start edge, and a table's cells line up by column, so neither is aligned or has a
// direction of its own.
const canAlign = target => ['paragraph', 'heading1', 'heading2', 'heading3', 'quote'].includes(target.kind)
    || isOwnBlock(target.kind);
// A rule, a page break or an image, whose block holds no text, so the caret steps over it. An image's block is
// { kind: 'image', level: 0, runs: [], image: { source, alt } }.
const isAtom = target => ['rule', 'pagebreak', 'image'].includes(target?.kind);
const isCell = target => target?.kind === 'cell';
const isCode = target => target?.kind === 'codeblock';
const isTableStart = target => isCell(target) && target.cell.row === 0 && target.cell.column === 0;
// A heading, quote, list item, block of code or plain paragraph, which a block button can change.
const holdsText = target => !isAtom(target) && !isCell(target);
const startsLine = (target, offset) => !offset || textOf(target.runs)[offset - 1] === '\n';
// When something replaces a whole line selected with its line break, as a triple-click selects it, the range ends
// before the break. Otherwise what goes in would join the next line. A break that ends the block has no line below it.
const endBeforeBreak = (doc, from, to) => compare(from, to) && to.offset && to.offset < length(doc[to.block].runs)
    && startsLine(doc[from.block], from.offset) && startsLine(doc[to.block], to.offset)
    ? { block: to.block, offset: to.offset - 1 } : to;
// Whether a range is all of the text and ends in an empty last paragraph, which goes with the rest.
const isAllText = (doc, from, to) => from.block === 0 && !from.offset && to.block === doc.length - 1
    && !doc[to.block].runs.length;
// A range from below a line break to the start of a block ends before that block, or deleting a triple-clicked last
// line would join the block to what's left above the line.
const endOfLastLine = (doc, from, to) => from.offset && startsLine(doc[from.block], from.offset)
    && to.block > from.block && !to.offset && holdsText(doc[to.block - 1])
    ? { block: to.block - 1, offset: length(doc[to.block - 1].runs) } : to;
// A range that ends at the start of a rule, image or table leaves it in place, so a click on an image doesn't take the
// next one too. So does one from a table's last cell to the start of the next block, as WebKit's triple-click there
// selects, or the table would go. A rule or image has no length, so when the block before is one too, the end this
// gives is also its start: apply it once, to the range as selected.
const endBeforeBlock = (doc, from, to) => to.block > from.block && to.offset === 0
    && (isAtom(doc[to.block]) || isTableStart(doc[to.block])
        || (isCell(doc[from.block]) && to.block === from.block + 1))
    ? { block: to.block - 1, offset: length(doc[to.block - 1].runs) } : to;
// Likewise, a range that starts at the end of a table's last cell and goes on past the table leaves the table.
function startAfterTable(doc, from, to) {
    if (!isCell(doc[from.block]) || from.offset < length(doc[from.block].runs)) return from;
    const { end } = tableAt(doc, from.block);
    return end === from.block + 1 && to.block >= end ? { block: end, offset: 0 } : from;
}
// The table around a cell: first is the index of its first cell, and end is the index just past its last.
function tableAt(doc, block) {
    let first = block;
    while (!isTableStart(doc[first]) && first > 0 && isCell(doc[first - 1])) first--;
    let end = block + 1;
    while (end < doc.length && isCell(doc[end]) && !isTableStart(doc[end])) end++;
    return { first, end };
}
const isListItem = kind => kind === 'bullet' || kind === 'number';
const outdented = target => ({ ...target, start: undefined, list: undefined,
    ...isListItem(target.kind) && target.level > 0 ? { level: target.level - 1 } : { kind: 'paragraph', level: 0 } });
const sameMarks = (a, b) => a.length === b.length && a.every((mark, i) => mark === b[i]);
// A run with a mention, { id, trigger }, is one unit: its text is the trigger and the name, it has no link, and it
// never joins a neighbor, so no run has the same style as one.
const sameStyle = (a, b) => !a.mention && !b.mention && sameMarks(a.marks, b.marks) && a.link === b.link;
const sameMention = (a, b) => !a === !b && (!a || (a.id === b.id && a.trigger === b.trigger));
const sameRuns = (a, b) => a.length === b.length && a.every((run, i) => run.text === b[i].text
    && sameMarks(run.marks, b[i].marks) && run.link === b[i].link && sameMention(run.mention, b[i].mention));
const length = runs => runs.reduce((sum, run) => sum + run.text.length, 0);
const textOf = runs => runs.map(run => run.text).join('');
// A mention is one unit, so its text is left out, with a character that is never typed in place of each of its own,
// which keeps the offsets.
const textWithoutMentions = runs =>
    runs.map(run => run.mention ? '\ufffc'.repeat(run.text.length) : run.text).join('');
// Plain text, as pasted or accepted from an AI prompt, takes the style of where it goes, with a paragraph per line.
const plainParagraphs = (text, marks, link) => text.split(/\r\n?|\n/)
    .map(line => paragraph(normalize([{ text: line.replace(/[\t\f\xa0]/g, ' '), marks, link }])));
const compare = (a, b) => a.block - b.block || a.offset - b.offset;
const sameSelection = (a, b) => !!a && !!b && compare(a.anchor, b.anchor) === 0 && compare(a.head, b.head) === 0;
// Code keeps its indentation, so a tab in it is four spaces, as in the Markdown reader.
const spacesForTabs = text => text.replace(/\t/g, '    ');
const plainRuns = text => normalize([{ text, marks: [], link: null }]);
const codeRuns = runs => plainRuns(textOf(runs));
const linesOf = code => textOf(code.runs).split('\n')
    .map(line => paragraph(plainRuns(line), 'paragraph', 0, undefined, undefined, code.lang));

// Blocks turned into code: neighbors that hold text become one block, with a line for each and the language they share,
// and rules, images and tables stay between.
function asCode(blocks) {
    return blocks.flatMap((target, first) => {
        if (!holdsText(target)) return [target];
        if (first > 0 && holdsText(blocks[first - 1])) return [];
        const end = blocks.findIndex((each, i) => i > first && !holdsText(each));
        const lines = blocks.slice(first, end < 0 ? blocks.length : end);
        const lang = lines.every(line => line.lang === target.lang) ? target.lang : undefined;
        const text = lines.map(line => textOf(line.runs)).join('\n');
        return [paragraph(plainRuns(text), 'codeblock', 0, undefined, undefined, lang)];
    });
}

// As RichTextDocument does: a list item nests at most one level deeper than the list item before it, and other
// paragraphs have level 0; a block without a language whose letters are all in runs of one language takes it; only a kind
// that can be aligned keeps an alignment and a direction; only a start that changes an item's number is kept; and code
// holds only text.
// Paragraphs that don't change keep their identity, which history compares.
function normalizeBlocks(doc) {
    let previous = -1;
    const numbers = new ListNumbers();
    return doc.map((target, block) => {
        if (isCode(target) && target.runs.some(run => run.marks.length || run.link !== null || run.mention)) {
            target = { ...target, runs: codeRuns(target.runs) };
        }
        const listItem = isListItem(target.kind);
        const level = listItem ? Math.min(target.level, previous + 1) : 0;
        previous = listItem ? level : -1;
        const { start, list } = numbers.add(doc, block, level);
        const lang = target.lang ?? lettersLanguage(target.runs);
        // Runs in the language the block takes have none of their own.
        const spoken = lang === target.lang ? {} : { lang, runs: spokenIn(target.runs, undefined, lang) };
        if ((target.align || target.dir) && !canAlign(target)) {
            const { align: _, dir: __, ...rest } = target;
            return { ...rest, level, start, list, ...spoken };
        }
        return level === target.level && lang === target.lang && start === target.start && list === target.list
            ? target : { ...target, level, start, list, ...spoken };
    });
}

// Numbers a document's items in order. A list is { first }, the number its first item takes.
class ListNumbers {
    // The lists the last item is in, outermost first, with null for a bulleted one.
    open = [];
    // The number each list's next item takes.
    next = new Map();
    // The list each list that has become part of another now belongs to.
    joined = new Map();
    // The list of the last numbered item that isn't nested.
    above = null;

    // Returns the block's list, and its start when its number isn't the one it would have without it.
    add(doc, block, level) {
        const { kind } = doc[block];
        const current = this.open[level];
        this.open.length = isListItem(kind) ? level : 0;
        if (kind === 'bullet') this.open.push(null);
        if (kind !== 'number') return {};
        const list = this.listOf(doc, block, level, current);
        const number = this.next.get(list) ?? list.first;
        const start = number === (current ? this.next.get(current) : 1) ? undefined : number;
        this.next.set(list, number + 1);
        this.open.push(list);
        if (level === 0) this.above = list;
        return { start, list };
    }

    // The list of a numbered item, where current is the list it's right under an item of, if any.
    listOf(doc, block, level, current) {
        const target = doc[block];
        const own = level === target.level ? this.resolve(target.list) : undefined;
        if (!own) return this.listOfNew(doc, block, level, current);
        const seen = this.next.has(own);
        if (current && current !== own) {
            // Two lists that meet become one, unless the second starts at a number of its own.
            if (!seen && own.first !== this.next.get(current) && (own.first !== 1 || target.start === 1)) return own;
            this.joined.set(own, current);
            return current;
        }
        if (!current && this.hasEnded(own, level)) {
            const rest = { first: 1 };
            this.joined.set(own, rest);
            return rest;
        }
        return own;
    }

    // The list of an item that was just read, or just became one. It goes on with the list right above it, with the last
    // list above when it starts at that one's next number, or with the list right below it, which otherwise follows it.
    listOfNew(doc, block, level, current) {
        const { start } = doc[block];
        if (current) return start === undefined || start === this.next.get(current) ? current : { first: start };
        const below = this.resolve(listBelow(doc, block, level));
        const list = level === 0 && this.above && start === this.next.get(this.above) ? this.above
            : start === undefined && below && !this.hasEnded(below, level) ? below : { first: start ?? 1 };
        if (below && below !== list) this.joined.set(below, list);
        return list;
    }

    // A nested list ends with the item it's in. No list starts past the last number, not even to go on.
    hasEnded(list, level) {
        return this.next.has(list) && (level > 0 || this.next.get(list) > MAX_LIST_START);
    }

    resolve(list) {
        while (this.joined.has(list)) list = this.joined.get(list);
        return list;
    }
}

// The list of the first item right below a new item, past others that are just as new.
function listBelow(doc, block, level) {
    let below = block + 1;
    while (isListItem(doc[below]?.kind) && (doc[below].level > level || (doc[below].level === level
        && doc[below].kind === 'number' && !doc[below].list && doc[below].start === undefined))) below++;
    return doc[below]?.kind === 'number' && doc[below].level === level ? doc[below].list : undefined;
}

// The text of the item at the block is about to join a kept item's, so the rest of its list goes on with that item's.
function joinLists(doc, kept, block) {
    const { list, level } = doc[block];
    if (!kept.list || !list || kept.list === list || kept.level !== level) return;
    for (let i = block; i < doc.length; i++) {
        if (doc[i].list === list) doc[i] = { ...doc[i], list: kept.list };
    }
}

// The one language all the runs' letters are in, if it's a run's own, as RichTextDocument reads it.
function lettersLanguage(runs) {
    if (!runs.some(run => run.marks.some(isLanguage))) return undefined;
    const languages = new Set(runs.filter(run => /\p{L}/u.test(run.text)).map(run => run.marks.find(isLanguage)));
    return languages.size === 1 ? [...languages][0]?.slice(LANG.length) : undefined;
}

// As RichTextDocument does: each table's rows and columns are numbered again in order, and a short row is padded with
// empty cells (header cells when the rest of the row is), so every table is a full grid. Cells that keep their place
// keep their identity.
function normalizeTables(doc) {
    const result = [];
    let rows = [];
    const addTable = () => {
        const width = Math.max(0, ...rows.map(row => row.length));
        rows.forEach((row, r) => {
            const header = row.every(target => target.cell.header);
            for (let column = 0; column < width; column++) {
                const target = row[column];
                result.push(target?.cell.row === r && target.cell.column === column ? target : {
                    kind: 'cell', level: 0, runs: target?.runs ?? [],
                    cell: { row: r, column, header: target ? target.cell.header : header },
                    ...target?.lang ? { lang: target.lang } : {},
                });
            }
        });
        rows = [];
    };
    for (const target of doc) {
        if (!isCell(target)) {
            addTable();
            result.push(target);
            continue;
        }
        if (rows.length && isTableStart(target)) addTable();
        if (!rows.length || target.cell.row !== rows.at(-1).at(-1).cell.row) rows.push([]);
        rows.at(-1).push(target);
    }
    addTable();
    return result;
}

function normalize(runs) {
    const result = [];
    for (const run of runs) {
        if (!run.text) continue;
        const last = result.at(-1);
        if (last && sameStyle(last, run)) {
            result[result.length - 1] = { text: last.text + run.text, marks: last.marks, link: last.link };
        } else {
            result.push(run);
        }
    }
    return result;
}

function slice(runs, from, to = Infinity) {
    const result = [];
    let start = 0;
    for (const run of runs) {
        const end = start + run.text.length;
        const sliceStart = Math.max(from, start);
        const sliceEnd = Math.min(to, end);
        if (sliceStart < sliceEnd) {
            const text = run.text.slice(sliceStart - start, sliceEnd - start);
            // Part of a mention is plain text.
            const mention = text.length === run.text.length ? run.mention ?? null : null;
            result.push({ text, marks: run.marks, link: run.link, mention });
        }
        start = end;
    }
    return result;
}

const replace = (runs, from, to, inserted) => normalize([...slice(runs, 0, from), ...inserted, ...slice(runs, to)]);

const mapRuns = (runs, from, to, change) => normalize([...slice(runs, 0, from), ...slice(runs, from, to).map(change),
    ...slice(runs, to)]);

// Text typed at an offset takes the marks of the character before it, or of the first at a paragraph's start, but a
// language only from the characters on both sides: typed at either end of text in another language, it stays outside.
function marksAt(runs, offset) {
    const at = offset > 0 ? offset - 1 : 0;
    const marks = slice(runs, at, at + 1)[0]?.marks ?? [];
    const lang = marks.find(isLanguage);
    const inside = offset > 0 && lang && slice(runs, offset, offset + 1)[0]?.marks.includes(lang);
    return !lang || inside ? marks : marks.filter(mark => mark !== lang);
}

const linkAt = (runs, offset) => slice(runs, offset, offset + 1)[0]?.link ?? null;

// Text typed at either end of a link stays outside it, as in word processors.
function linkInside(runs, offset) {
    const before = offset > 0 ? linkAt(runs, offset - 1) : null;
    return before !== null && before === linkAt(runs, offset) ? before : null;
}

function withMark(marks, mark) {
    // Text has one color and one language, so a new one replaces the old.
    const set = new Set(isColor(mark) ? marks.filter(each => !isColor(each))
        : isLanguage(mark) ? marks.filter(each => !isLanguage(each)) : marks);
    set.add(mark);
    if (mark === 'subscript') set.delete('superscript');
    if (mark === 'superscript') set.delete('subscript');
    // The editor's formats keep their order, and an app's marks follow sorted by name, as .NET writes them.
    return [...[...set].filter(isLanguage), ...[...set].filter(isColor), ...MARKS.filter(m => set.has(m)),
        ...[...set].filter(m => !isLanguage(m) && !isColor(m) && !MARKS.includes(m)).sort()];
}

// Runs moved from a paragraph in one language into one in another keep their own: each without one takes the
// language it came from, and one in the paragraph's language has none.
const spokenIn = (runs, from, to) => from === to ? runs : runs.map(run => {
    const own = run.marks.find(isLanguage)?.slice(LANG.length) ?? from;
    const marks = run.marks.filter(mark => !isLanguage(mark));
    return { ...run, marks: own && own !== to ? withMark(marks, LANG + own) : marks };
});

// Repeated text makes a change ambiguous ("a" typed into "aa"), so the change slides back toward the caret.
function diff(before, after, caret) {
    const shorter = Math.min(before.length, after.length);
    let start = 0;
    while (start < shorter && before[start] === after[start]) start++;
    let endBefore = before.length;
    let endAfter = after.length;
    while (endBefore > start && endAfter > start && before[endBefore - 1] === after[endAfter - 1]) {
        endBefore--;
        endAfter--;
    }
    if (caret !== null && endBefore === start) {
        while (endAfter > caret && start > 0 && after[start - 1] === after[endAfter - 1]) {
            start--;
            endBefore--;
            endAfter--;
        }
    } else if (caret !== null && endAfter === start) {
        while (start > caret && before[start - 1] === before[endBefore - 1]) {
            start--;
            endBefore--;
            endAfter--;
        }
    }
    return { start, endBefore, endAfter };
}

// HTML out, the same as RichTextDocument.ToHtml writes it. The value and the editor's DOM differ only in spaces: the
// value writes the ones HTML would collapse as &nbsp;.

function toHtml(doc) {
    if (doc.length === 1 && doc[0].kind === 'paragraph' && !doc[0].runs.length && !doc[0].align && !doc[0].dir
        && !doc[0].lang) {
        return '';
    }
    return documentHtml(doc, true);
}

// Each list item's <li> stays open for the list nested in it, and neighboring quote paragraphs share a <blockquote>. In
// the editor, a page break is named for screen readers by pageBreakLabel, which the value leaves out, and where
// autoDirection is set a paragraph without a direction runs the way its first letter does.
function documentHtml(doc, forValue, pageBreakLabel = '', autoDirection = false) {
    let html = '';
    const lists = [];
    let inQuote = false;
    const closeLists = depth => {
        while (lists.length > depth) html += `</li></${lists.pop()}>`;
    };
    for (let i = 0; i < doc.length; i++) {
        const target = doc[i];
        const listItem = isListItem(target.kind);
        closeLists(listItem ? target.level + 1 : 0);
        if (inQuote && target.kind !== 'quote') {
            html += '</blockquote>';
            inQuote = false;
        }
        if (listItem) {
            const tag = target.kind === 'number' ? 'ol' : 'ul';
            if (lists.length === target.level + 1 && (lists.at(-1) !== tag || target.start !== undefined)) {
                closeLists(target.level);
            }
            if (lists.length === target.level + 1) {
                html += '</li>';
            } else {
                html += target.start === undefined ? `<${tag}>` : `<${tag} start="${target.start}">`;
                lists.push(tag);
            }
            html += `<li${spokenAttribute(target, parentLanguage(doc, i))}>${paragraphHtml(target.runs, forValue)}`;
            continue;
        }
        if (target.kind === 'rule') {
            html += '<hr>';
            continue;
        }
        if (target.kind === 'pagebreak') {
            html += forValue ? '<hr data-tb-break="page">'
                : `<hr data-tb-break="page" aria-label="${attribute(pageBreakLabel)}">`;
            continue;
        }
        if (target.kind === 'image') {
            const { source, alt } = target.image;
            html += `<img src="${attribute(source)}"${alt === null ? '' : ` alt="${attribute(alt)}"`}>`;
            continue;
        }
        if (isCell(target)) {
            const rows = tableRows(doc, i);
            html += tableHtml(rows, forValue);
            i += rows.flat().length - 1;
            continue;
        }
        if (target.kind === 'quote' && !inQuote) {
            html += '<blockquote>';
            inQuote = true;
        }
        if (isCode(target)) {
            const lang = spokenAttribute(target);
            const text = textOf(target.runs);
            // A line break right before </code> shows nothing, so code that ends with one needs another.
            html += forValue ? `<pre${lang}><code>${escapeText(text)}${text.endsWith('\n') ? '\n' : ''}</code></pre>`
                : `<pre${CODE_ATTRIBUTES.map(([name, value]) => ` ${name}="${value}"`).join('')}${lang}>`
                    + `${paragraphHtml(target.runs, false)}</pre>`;
            continue;
        }
        const tag = headingTag(target.kind) ?? 'p';
        const named = isOwnBlock(target.kind) ? ` data-tb-block="${target.kind}"` : '';
        const aligned = target.align ? ` data-tb-align="${target.align}"` : '';
        const dir = shownDirection(target, autoDirection);
        const directed = dir ? ` dir="${dir}"` : '';
        html += `<${tag}${named}${aligned}${directed}${spokenAttribute(target)}>`
            + `${paragraphHtml(target.runs, forValue)}</${tag}>`;
    }
    closeLists(0);
    return inQuote ? html + '</blockquote>' : html;
}

// What the <pre> of a block of code has in the editor besides its lang.
const CODE_ATTRIBUTES = [['role', 'code'], ['spellcheck', 'false']];

// A block's lang, which a nested list item leaves out when it's the language of the item it's nested in, and writes
// empty when it has none inside an item with one, so it doesn't take that item's.
const shownLanguage = (target, inherited) => target.lang === inherited ? undefined : target.lang ?? '';

const spokenAttribute = (target, inherited = undefined) => {
    const lang = shownLanguage(target, inherited);
    return lang === undefined ? '' : ` lang="${attribute(lang)}"`;
};

// The language of the list item a list item is nested in, whose <li> documentHtml writes it inside.
function parentLanguage(doc, block) {
    const target = doc[block];
    if (!isListItem(target.kind) || target.level === 0) return undefined;
    for (let i = block - 1; i >= 0; i--) {
        if (doc[i].level < target.level) return doc[i].lang;
    }
    return undefined;
}

// Whether a block goes in the top-level element of the block before it, as documentHtml writes them: a list item in
// its list (a list item at level 0 in a list of its own kind, unless it starts another), a quote paragraph in its quote,
// or a cell in its table.
function continuesGroup(doc, block) {
    const previous = doc[block - 1];
    const target = doc[block];
    if (isCell(target)) return isCell(previous) && !isTableStart(target);
    if (target.kind === 'quote') return previous.kind === 'quote';
    if (!isListItem(target.kind) || !isListItem(previous.kind)) return false;
    if (target.level > 0) return true;
    if (target.start !== undefined) return false;
    let top = block - 1;
    while (doc[top].level > 0) top--;
    return doc[top].kind === target.kind;
}

// How many top-level elements the blocks from start to end make, when start begins one.
function groupsIn(doc, start, end) {
    let groups = 0;
    for (let block = start; block < end; block++) {
        if (block === start || !continuesGroup(doc, block)) groups++;
    }
    return groups;
}

// Whether one block can be written into the element another is drawn in: a block with text of the same kind, level,
// list start and table cell, so the elements around it stay as they are. A rule, page break or image is drawn whole.
// A list item's language changes the lang the items nested in it are written with, so it changes its shape too.
const sameShape = (shown, target) => shown === target || (!isAtom(target) && shown.kind === target.kind
    && shown.level === target.level && shown.start === target.start
    && (!isListItem(target.kind) || shown.lang === target.lang)
    && (!isCell(target) || (shown.cell.row === target.cell.row && shown.cell.column === target.cell.column
        && shown.cell.header === target.cell.header)));

// The rows of the table whose first cell is at the index given.
function tableRows(doc, start) {
    const rows = [];
    for (let i = start; i < doc.length && isCell(doc[i]) && (i === start || !isTableStart(doc[i])); i++) {
        if (doc[i].cell.column === 0) rows.push([]);
        rows.at(-1).push(doc[i]);
    }
    return rows;
}

// A first row of header cells is the table's head. The value gives its cells scope="col", as RichTextDocument writes
// them; the editor's cells carry only a lang, since updateBlock would take off any other attribute.
function tableHtml(rows, forValue) {
    const head = rows[0].every(target => target.cell.header);
    const rowHtml = (cells, scope) => `<tr>${cells.map(target => {
        const tag = target.cell.header ? 'th' : 'td';
        return `<${tag}${scope}${spokenAttribute(target)}>${paragraphHtml(target.runs, forValue)}</${tag}>`;
    }).join('')}</tr>`;
    const body = rows.slice(head ? 1 : 0);
    return `<table>${head ? `<thead>${rowHtml(rows[0], forValue ? ' scope="col"' : '')}</thead>` : ''}`
        + `${body.length ? `<tbody>${body.map(cells => rowHtml(cells, '')).join('')}</tbody>` : ''}</table>`;
}

function paragraphHtml(runs, forValue) {
    const text = textOf(runs);
    let html = '';
    let offset = 0;
    let link = null;
    let lang = null;
    let color = null;
    for (const run of runs) {
        // One link stays one <a> across its differently formatted runs, as RichTextDocument writes it, inside it one
        // language stays one <span lang>, and inside that one color stays one <span> around the format tags.
        const runLang = run.marks.find(isLanguage) ?? null;
        const runColor = run.marks.find(isColor) ?? null;
        const relinked = run.link !== link;
        if (color !== null && (relinked || runLang !== lang || runColor !== color)) {
            html += '</span>';
            color = null;
        }
        if (lang !== null && (relinked || runLang !== lang)) {
            html += '</span>';
            lang = null;
        }
        if (relinked) {
            if (link !== null) html += '</a>';
            if (run.link !== null) html += `<a href="${attribute(run.link)}">`;
            link = run.link;
        }
        if (runLang !== lang) {
            html += `<span lang="${attribute(runLang.slice(LANG.length))}">`;
            lang = runLang;
        }
        if (runColor !== color) {
            html += `<span data-tb-color="${runColor.slice(COLOR.length)}">`;
            color = runColor;
        }
        let inner = '';
        for (let i = 0; i < run.text.length; i++) inner += characterHtml(text, offset + i, forValue);
        offset += run.text.length;
        // In the editor a mention can't be edited, so the browser moves across it, deletes it and types beside it as
        // it would one character.
        if (run.mention) {
            inner = `<span data-mention="${attribute(run.mention.id ?? '')}" data-trigger="`
                + `${attribute(run.mention.trigger)}"${forValue ? '' : ' contenteditable="false"'}>${inner}</span>`;
        }
        html += run.marks.filter(mark => !isColor(mark) && !isLanguage(mark))
            .reduceRight((content, mark) => `<${markOpen(mark)}>${content}</${markClose(mark)}>`, inner);
    }
    if (color !== null) html += '</span>';
    if (lang !== null) html += '</span>';
    if (link !== null) html += '</a>';
    // A paragraph's last line break shows nothing, so an empty paragraph or a trailing break needs one more.
    return !text || text.endsWith('\n') ? html + '<br>' : html;
}

function characterHtml(text, i, forValue) {
    const character = text[i];
    switch (character) {
        case '\n': return '<br>';
        case '&': return '&amp;';
        case '<': return '&lt;';
        case '>': return '&gt;';
        case ' ': {
            const collapses = i === 0 || i === text.length - 1 || ' \n'.includes(text[i - 1]) || text[i + 1] === '\n';
            return forValue && collapses ? '&nbsp;' : ' ';
        }
        default: return character;
    }
}

// The dir a paragraph is drawn with: its own direction, or auto where autoDirection is set and it can have one. One
// with no letter gets none, so it follows the editor rather than dir="auto", which runs it left to right.
const shownDirection = (target, autoDirection) => target.dir
    ?? (autoDirection && canAlign(target) && firstLetterRunsRightToLeft(target.runs) !== null ? 'auto' : null);

// Puts a paragraph's new text into its element in place, leaving the lists nested in a list item where they are.
function updateBlock(element, target, autoDirection, inherited) {
    if (isAtom(target)) return;
    const html = paragraphHtml(target.runs, false);
    const nested = [...element.childNodes].filter(node => LISTS.has(node.localName));
    const own = [...element.childNodes].filter(node => !nested.includes(node));
    const ownHtml = own.map(node => node.nodeType === Node.TEXT_NODE ? escapeText(node.data) : node.outerHTML ?? '')
        .join('');
    // A block of the app's own keeps the attribute that names its kind, an aligned paragraph its alignment, a
    // paragraph its direction, and any block its language, as documentHtml writes them.
    const dir = shownDirection(target, autoDirection);
    const lang = shownLanguage(target, inherited);
    const wanted = [...isOwnBlock(target.kind) ? [['data-tb-block', target.kind]] : [],
        ...isCode(target) ? CODE_ATTRIBUTES : [],
        ...target.align ? [['data-tb-align', target.align]] : [], ...dir ? [['dir', dir]] : [],
        ...lang !== undefined ? [['lang', lang]] : []];
    const fits = element.attributes.length === wanted.length
        && wanted.every(([name, value]) => element.getAttribute(name) === value);
    // Only what changed is written, so a dir that comes or goes as the first letter is typed leaves the text alone.
    if (ownHtml !== html) {
        for (const node of own) node.remove();
        const template = document.createElement('template');
        // Safe: paragraphHtml escapes every character of text, each href and each mention's id and trigger, and its
        // only tags are the marks', links' and mentions'.
        template.innerHTML = html;
        element.insertBefore(template.content, nested[0] ?? null);
    }
    if (fits) return;
    for (const attribute of [...element.attributes]) element.removeAttribute(attribute.name);
    for (const [name, value] of wanted) element.setAttribute(name, value);
}

const escapeText = text => text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
const attribute = value => value.replace(/&/g, '&amp;').replace(/"/g, '&quot;');

// HTML in: as RichTextDocument reads it, with the browser's own parser building the tree. The allowed blocks and marks
// survive, other blocks become paragraphs, and everything else becomes plain text.

// DOMParser's documents run no script and load nothing.
const parseDocument = html => new DOMParser().parseFromString(html, 'text/html').body;

function parseHtml(html, schema) {
    return withText(normalizeBlocks(readBlocks(parseDocument(html ?? ''), true, schema)));
}

// The caret needs a paragraph on each side of a rule, page break, image or table, so a document that starts or ends
// with one, or is empty, gets an empty paragraph there.
function withText(doc) {
    doc = withRoomBetweenTables(doc);
    if (!doc.length) return [paragraph([])];
    const head = !holdsText(doc[0]) ? [paragraph([])] : [];
    const tail = !holdsText(doc.at(-1)) ? [paragraph([])] : [];
    return head.length || tail.length ? [...head, ...doc, ...tail] : doc;
}

// Two tables, or a table and a rule or image, get an empty paragraph between them, for the caret.
const needsRoom = (previous, next) => (isTableStart(next) && !holdsText(previous))
    || (isCell(previous) && isAtom(next));

function withRoomBetweenTables(doc) {
    const result = [];
    for (const target of doc) {
        const previous = result.at(-1);
        if (previous && needsRoom(previous, target)) result.push(paragraph([]));
        result.push(target);
    }
    return result.length === doc.length ? doc : result;
}

// A block context is what an element puts its text in: its own allowed heading, quote, list item or Word list
// paragraph, else its parent's, with the lists around it counted, a block's own direction, alignment and language,
// else its parent's, and the language of its text. Where tables are allowed, a table's cells wait until it ends, so
// whatever else it holds, such as its caption, goes before it, as RichTextDocument reads it. The container's text is
// in the language given, if any.
function readBlocks(container, collapse,
    { formats, blocks, links, images, mentions, marks: own, align: aligns, direction: directs, language: speaks },
    lang = undefined) {
    const paragraphs = [];
    let runs = null;
    let block = null;
    // The table being read, with its cells so far and the next cell's place, and whether a cell of it is being read.
    let table = null;
    let inCell = false;
    // Whether the last line has text, so a block ending inside a cell needs a line break there.
    let lineHasText = false;
    // Set by a kept image until text follows it, since a <br> right after one only ends the image's line.
    let afterImage = false;
    // Whether the last Word list marker was a number or letters, which makes its list numbered, and its number.
    let numbered = false;
    let markerNumber = undefined;
    // Only a kind that can be aligned keeps its alignment and direction, and only where the schema keeps them.
    const resolve = context => {
        const item = numbered ? 'number' : 'bullet';
        const [kind, level] = !context.word ? [context.kind, context.level]
            : blocks.has(item) ? [item, context.level] : ['paragraph', 0];
        const [align, dir] = canAlign({ kind }) ? [aligns ? context.align : 'start', directs ? context.dir : undefined]
            : ['start', undefined];
        const sided = aligns && directs && canAlign({ kind }) && context.sided && context.dir === undefined;
        return { kind, level, align, dir, sided, rtl: context.rtl, lang: context.blockLang,
            ordered: context.word ? null : context.ordered, number: context.word ? markerNumber : undefined };
    };
    // Adds a paragraph. A numbered item starts its list at the number Word's marker or its own <ol> gives it, and goes
    // on with the <ol>'s count after a block between two of its items.
    const push = (made, { ordered, number }) => {
        const start = made.kind !== 'number' ? undefined
            : number ?? (ordered ? takeNumber(ordered, paragraphs) : undefined);
        paragraphs.push(start === undefined ? made : { ...made, start });
    };
    // Where languages are kept, the block's own or inherited language, else the one all its letters are in. An empty
    // or malformed lang, held as '', means none.
    const languageOf = (pieces, block) => {
        if (!speaks) return undefined;
        if (block) return block;
        const languages = new Set(pieces.filter(piece => /\p{L}/u.test(piece.text)).map(piece => piece.lang));
        return (languages.size === 1 ? [...languages][0] : block) || undefined;
    };
    // Where languages are kept, each piece keeps its own as a mark, unless it's the paragraph's.
    const spoken = (pieces, lang) => !speaks ? pieces : pieces.map(piece => piece.lang && piece.lang !== lang
        ? { ...piece, marks: withMark(piece.marks, LANG + piece.lang) } : piece);
    // Where directions are kept, a paragraph without one is shown with dir="auto", so its left or right is read by
    // its first letter.
    const made = (runs, shape, lang) => {
        if (shape.kind === 'codeblock') runs = codeRuns(runs);
        const rtl = shape.sided ? firstLetterRunsRightToLeft(runs) : null;
        const align = rtl !== null && rtl !== shape.rtl ? opposite(shape.align) : shape.align;
        return paragraph(runs, shape.kind, shape.level, align === 'start' ? undefined : align, shape.dir, lang);
    };
    const start = context => {
        if (runs) return;
        runs = [];
        block = resolve(context);
        [numbered, markerNumber] = [false, undefined];
    };
    const add = run => {
        runs.push(run);
        const shown = run.text.replace(/ +$/, '');
        if (shown) lineHasText = !shown.endsWith('\n');
    };
    const finish = () => {
        afterImage = false;
        // Inside a cell, a block ends a line of the cell instead.
        if (inCell) {
            if (lineHasText) add({ text: '\n', marks: [], link: null, pre: false, mention: null });
            return;
        }
        lineHasText = false;
        if (runs) {
            const hasBreak = runs.some(run => run.text.includes('\n'));
            const lang = languageOf(runs, block.lang);
            const finished = finishParagraph(spoken(runs, lang), collapse);
            // A line break shows a line even with nothing on it, such as a <br> between two paragraphs.
            if (!collapse || finished.length || hasBreak) push(made(finished, block, lang), block);
        }
        runs = null;
    };
    const contextOf = (element, parent) => {
        const name = element.localName;
        const listed = LISTS.has(name) ? { ...parent, lists: parent.lists + 1,
            ordered: name === 'ol' ? orderedList(leadingNumber(element.getAttribute('start'))) : null } : parent;
        const value = name === 'li' && parent.ordered ? leadingNumber(element.getAttribute('value')) : undefined;
        if (value !== undefined) Object.assign(parent.ordered, { next: value, given: true });
        const spoken = languageAttribute(element);
        const languaged = spoken === undefined ? listed
            : { ...listed, lang: spoken, ...BLOCKS.has(name) ? { blockLang: spoken } : {} };
        const context = BLOCKS.has(name) ? aligned(element, languaged) : languaged;
        const level = /mso-list:\s*l\d+\s+level(\d{1,2})/i.exec(element.getAttribute('style') ?? '');
        // A <p> that names one of the app's kinds of block is that kind.
        const named = name === 'p' ? element.getAttribute('data-tb-block') : null;
        const own = named !== null && blocks.has(named) && isOwnBlock(named) ? [named, 0, false]
            : name === 'h1' ? ['heading1', 0, false] : name === 'h2' ? ['heading2', 0, false]
            : /^h[3-6]$/.test(name) ? ['heading3', 0, false]
            : name === 'blockquote' ? ['quote', 0, false] : PREFORMATTED.has(name) ? ['codeblock', 0, false]
            : name === 'li' ? [parent.ordered ? 'number' : 'bullet', Math.max(parent.lists - 1, 0), false]
            : level ? ['bullet', Math.max(Number(level[1]) - 1, 0), true] : null;
        if (!own || !(own[2] ? blocks.has('bullet') || blocks.has('number') : blocks.has(own[0]))) return context;
        return { ...context, kind: own[0], level: own[1], word: own[2] };
    };
    // mention is the { id, trigger } of the <span data-mention> around the node, the same object for all its text.
    const walk = (node, marks, pre, link, context, mention) => {
        for (const child of node.childNodes) {
            if (child.nodeType === Node.TEXT_NODE) {
                let text = collapse && !pre ? child.data.replace(/[\t\n\r\f ]+/g, ' ') : child.data;
                // In a <pre>, a newline right after an image only ends the image's line, as a <br> does.
                if (afterImage && pre && text.startsWith('\n')) [text, afterImage] = [text.slice(1), false];
                afterImage &&= /^[\t\n\f\r ]*$/.test(text);
                start(context);
                if (block.kind === 'codeblock') text = spacesForTabs(text);
                add({ text, marks: marks.filter(mark => formats.has(formatOf(mark))), link: link.kept, pre, mention,
                    lang: context.lang });
            } else if (child.nodeType === Node.ELEMENT_NODE && isWordListMarker(child)) {
                const marker = /^\(?([0-9]+|[a-z]+|[A-Z]+)[.)]$/.exec(child.textContent.trim());
                [numbered, markerNumber] = [!!marker, leadingNumber(marker?.[1])];
            } else if (child.nodeType === Node.ELEMENT_NODE && !SKIPPED.has(child.localName)) {
                if (child.localName === 'br') {
                    // A page break kept between two lines leaves them separate paragraphs; one that isn't kept is a
                    // line break.
                    if (isPageBreak(child) && blocks.has('pagebreak') && !inCell) {
                        finish();
                        paragraphs.push(paragraph([], 'pagebreak'));
                        continue;
                    }
                    if (afterImage) {
                        afterImage = false;
                        continue;
                    }
                    start(context);
                    add({ text: '\n', marks: marks.filter(mark => formats.has(formatOf(mark))), link: link.kept, pre,
                        mention, lang: context.lang });
                    continue;
                }
                // A rule or page break between two lines leaves them separate paragraphs, with it between if it's
                // allowed.
                if (child.localName === 'hr') {
                    finish();
                    const kind = isPageBreak(child) ? 'pagebreak' : 'rule';
                    if (blocks.has(kind) && !inCell) paragraphs.push(paragraph([], kind));
                    continue;
                }
                // Unlike in a browser, an image is a block, so one kept inside a paragraph splits it in two; a cell
                // holds only text, so one inside a cell is dropped.
                if (child.localName === 'img') {
                    const image = inCell ? null : imageOf(child, images);
                    if (image) {
                        finish();
                        paragraphs.push({ kind: 'image', level: 0, runs: [], image });
                        afterImage = true;
                    }
                    continue;
                }
                const childLink = child.localName === 'a' ? linkStateOf(child, links) : link;
                const childMarks = marksOf(child, marks, childLink.target !== null, own);
                const childPre = pre || PREFORMATTED.has(child.localName);
                let childContext = contextOf(child, context);
                // A mention span inside another is part of the outer one, and where mentions aren't kept it is text.
                const childMention = mention ?? (mentions && child.localName === 'span'
                    && child.hasAttribute('data-mention')
                    ? { id: child.getAttribute('data-mention') || null, trigger: child.dataset.trigger ?? '' } : null);
                if (!BLOCKS.has(child.localName)) {
                    walk(child, childMarks, childPre, childLink, childContext, childMention);
                    continue;
                }
                finish();
                const first = paragraphs.length;
                const outer = table;
                const name = child.localName;
                const part = table && !inCell && ['tr', 'td', 'th'].includes(name);
                if (name === 'table' && blocks.has('table') && !inCell) table = { cells: [], row: 0, column: 0 };
                if (part && name !== 'tr') {
                    inCell = true;
                    // A cell of a table in a <pre> isn't code itself.
                    childContext = { ...childContext, kind: 'paragraph' };
                }
                walk(child, childMarks, childPre, childLink, childContext, childMention);
                if (part && name !== 'tr') {
                    // A cell takes the next place in its row, even when it's empty.
                    inCell = false;
                    afterImage = false;
                    lineHasText = false;
                    const cell = { row: table.row, column: table.column++, header: name === 'th' };
                    const lang = languageOf(runs ?? [], childContext.blockLang);
                    const cellRuns = runs ? finishParagraph(spoken(runs, lang), collapse) : [];
                    table.cells.push({ kind: 'cell', level: 0, runs: cellRuns, cell, ...lang ? { lang } : {} });
                    runs = null;
                    continue;
                }
                finish();
                if (part) {
                    // A row with no cells takes no place.
                    if (table.column > 0) [table.row, table.column] = [table.row + 1, 0];
                    continue;
                }
                if (table !== outer) {
                    paragraphs.push(...table.cells);
                    table = outer;
                }
                if (paragraphs.length === first && !inCell) {
                    const empty = resolve(childContext);
                    [numbered, markerNumber] = [false, undefined];
                    push(made([], empty, languageOf([], empty.lang)), empty);
                }
            }
        }
    };
    walk(container, [], false, { target: null, kept: null },
        { kind: 'paragraph', level: 0, word: false, lists: 0, ordered: null, align: 'start', sided: false,
            dir: undefined, rtl: false, lang, blockLang: lang }, null);
    finish();
    return paragraphs;
}

// The most a list can start at, as RichTextParagraph.ListStart says.
const MAX_LIST_START = 999_999_999;

// An <ol> being read: the number its next item takes, whether the HTML gives that item the number itself, and where its
// last item went among the paragraphs.
const orderedList = start => ({ next: start ?? 1, given: start !== undefined, last: undefined });

// Counts an item of an <ol>, and returns the number it starts its list at: one it was given, or its count when another
// block has come since the item before it. Undefined goes on from that item.
function takeNumber(list, paragraphs) {
    const { next, given, last } = list;
    const afterBlock = last !== undefined && paragraphs.slice(last + 1).some(({ kind }) => !isListItem(kind));
    Object.assign(list, { next: next + 1, given: false, last: paragraphs.length });
    return (given || afterBlock) && next <= MAX_LIST_START ? next : undefined;
}

// The whole number a text starts with, as a browser reads start and value; undefined for none, or one no list can start
// at.
function leadingNumber(text) {
    const digits = /^[ \t\n\f\r]*\+?([0-9]+)/.exec(text ?? '');
    return digits && Number(digits[1]) <= MAX_LIST_START ? Number(digits[1]) : undefined;
}

// The text-align values a browser takes, with left and right read by the text's direction.
function alignmentOf(value, rtl) {
    switch (value?.trim().toLowerCase()) {
        case 'start': return 'start';
        case 'end': return 'end';
        case 'left': case '-webkit-left': return rtl ? 'end' : 'start';
        case 'right': case '-webkit-right': return rtl ? 'start' : 'end';
        case 'center': case '-webkit-center': return 'center';
        case 'justify': return 'justify';
        default: return null;
    }
}

// A block's direction comes from its direction style or dir attribute, where dir="auto" leaves it to the text, and its
// left and right are read by that direction, else its parent's. Its alignment comes from data-tb-align, its text-align
// style, its align attribute (which on a table places the table instead), or being a <center>, else from its parent,
// where a left or right stays on its side when the block runs the other way.
function aligned(element, parent) {
    const direction = styleValues(element, 'direction').findLast(value => value === 'ltr' || value === 'rtl')
        ?? element.getAttribute('dir')?.trim().toLowerCase();
    const dir = DIRECTIONS.includes(direction) ? direction : direction === 'auto' ? undefined : parent.dir;
    const rtl = DIRECTIONS.includes(direction) ? direction === 'rtl' : parent.rtl;
    const value = [element.getAttribute('data-tb-align'), ...styleValues(element, 'text-align').reverse(),
        element.localName === 'table' ? null : element.getAttribute('align'),
        element.localName === 'center' ? 'center' : null].find(each => alignmentOf(each, rtl));
    if (value === undefined) {
        const align = parent.sided && rtl !== parent.rtl ? opposite(parent.align) : parent.align;
        return { ...parent, dir, rtl, align };
    }
    return {
        ...parent, dir, rtl, align: alignmentOf(value, rtl),
        sided: ['left', '-webkit-left', 'right', '-webkit-right'].includes(value.trim().toLowerCase()),
    };
}

// The other end, for a left or right read in the other direction.
const opposite = side => side === 'start' ? 'end' : 'start';

// Whether the first letter, or left-to-right or right-to-left mark, runs right to left, as dir="auto" decides, or
// null with none.
function firstLetterRunsRightToLeft(runs) {
    const letter = /[\p{L}\u200E\u200F]/u.exec(runs.map(run => run.text).join(''));
    return letter ? letter[0] === '\u200F' || RIGHT_TO_LEFT_LETTER.test(letter[0]) : null;
}
const RIGHT_TO_LEFT_LETTER = /[\u0590-\u08FF\uFB1D-\uFDFF\uFE70-\uFEFF\u{10800}-\u{10FFF}\u{1E800}-\u{1EFFF}]/u;

// An element's lang, else its xml:lang, as a tag in its usual case: '' when it's empty or malformed, which still hides
// the language around it, as in a browser, and undefined when it has neither.
function languageAttribute(element) {
    const value = element.getAttribute('lang') ?? element.getAttribute('xml:lang');
    return value === null ? undefined : languageTag(value) ?? '';
}

// As RichTextParagraph reads a language tag: a language of two to eight letters, or x for a private-use tag, then
// parts of one to eight letters or digits, joined by hyphens. It comes back with the language in lowercase, a script
// in title case and a region in capitals, everything after a single-letter part in lowercase, or null.
function languageTag(value) {
    const tag = value.trim();
    if (!/^(?:[A-Za-z]{2,8}(?:-[A-Za-z0-9]{1,8})*|[xX](?:-[A-Za-z0-9]{1,8})+)$/.test(tag)) return null;
    const parts = tag.split('-');
    let single = parts[0].length === 1;
    return parts.map((part, i) => {
        part = part.toLowerCase();
        single ||= i > 0 && part.length === 1;
        return i === 0 || single ? part : part.length === 2 ? part.toUpperCase()
            : /^[a-z]{4}$/.test(part) ? part[0].toUpperCase() + part.slice(1) : part;
    }).join('-');
}

// Our own data-tb-break="page", or a style that breaks the page before or after, as Word and Google Docs write.
const isPageBreak = element => element.getAttribute('data-tb-break')?.trim().toLowerCase() === 'page'
    || ['page-break-before', 'page-break-after', 'break-before', 'break-after']
        .some(property => styleValues(element, property).some(value => PAGE_BREAKS.includes(value)));
const PAGE_BREAKS = ['always', 'page', 'left', 'right', 'recto', 'verso'];

// Read from the attribute's text, as RichTextHtmlReader does, since Firefox's style object drops -webkit-center.
const styleValues = (element, property) => declarations(element.getAttribute('style') ?? '')
    .filter(declaration => declaration.property === property).map(declaration => declaration.value);

// A style's declarations, in order, each in lowercase and without !important.
const declarations = style => style.split(';').filter(declaration => declaration.includes(':')).map(declaration => {
    const colon = declaration.indexOf(':');
    return {
        property: declaration.slice(0, colon).trim().toLowerCase(),
        value: declaration.slice(colon + 1).replace(/!important/gi, '').trim().toLowerCase(),
    };
});

// An <a> starts a link whose target is its href as a browser reads it: tabs and line breaks inside are dropped, as are
// spaces and controls around it. The text inside keeps the link only if the schema allows it, as in RichTextSchema.
// Text inside an <a> without an href has no link.
function linkStateOf(element, links) {
    const target = cleanUrl(element.getAttribute('href') ?? '');
    return { target, kept: target !== null && links !== null && allowsLink(target, links) ? target : null };
}

// As a browser reads a URL: without the tabs and line breaks inside it or the spaces and controls around it.
const cleanUrl = url => url.replace(/[\t\n\r]/g, '').replace(/^[\x00-\x20]+|[\x00-\x20]+$/g, '') || null;

// An <img> is kept where images are allowed and its source's scheme is, as in RichTextSchema. Its alt text, as in
// RichTextImage, has each line break and other control as a space; it's null when the image has none.
function imageOf(element, schemes) {
    const source = cleanUrl(element.getAttribute('src') ?? '');
    if (schemes === null || source === null || !allowsLink(source, schemes)) return null;
    const alt = element.getAttribute('alt')?.replace(/\r\n/g, '\n').replace(/[\x00-\x1f\x7f-\x9f]/g, ' ') ?? null;
    return { source, alt };
}

// A relative URL, which has no scheme, is always allowed; a listed scheme is, unless following the link runs script.
function allowsLink(url, schemes) {
    const scheme = schemeOf(url);
    return scheme === null || (schemes.includes(scheme) && scheme !== 'javascript' && scheme !== 'vbscript');
}

// Null for a relative URL (no ':' before any '/', '?' or '#'); '' when what precedes the ':' isn't a valid scheme.
function schemeOf(url) {
    const colon = url.indexOf(':');
    const path = url.search(/[/?#]/);
    if (colon < 0 || (path >= 0 && path < colon)) return null;
    const scheme = url.slice(0, colon);
    return /^[a-z][a-z0-9+.-]*$/i.test(scheme) ? scheme.toLowerCase() : '';
}

function finishParagraph(runs, collapse) {
    if (collapse) {
        // As HTML renders it outside <pre>: no space after another or at a line's start, and none at a line's end.
        runs = keepCharacters(runs, (text, i, pre) => pre || text[i] !== ' '
            || (i > 0 && !' \n'.includes(text[i - 1])));
        runs = keepCharacters(runs, (text, i, pre) => pre || text[i] !== ' '
            || (i < text.length - 1 && text[i + 1] !== '\n'));
    }
    // A paragraph's last line break shows nothing.
    runs = keepCharacters(runs, (text, i) => i < text.length - 1 || text[i] !== '\n');
    // A mention's pieces, such as text on both sides of a tag inside its span, are one run.
    const joined = [];
    for (const run of runs) {
        const last = joined.at(-1);
        if (run.mention && last?.mention === run.mention) last.text += run.text;
        else joined.push({ ...run });
    }
    // The model holds plain spaces only, so the value it writes parses back to the same text.
    return normalize(joined.map(run => {
        const text = run.text.replace(/[\t\f\r\xa0]/g, ' ');
        if (!run.mention) return { text, marks: run.marks, link: run.link, mention: null };
        // As RichTextDocument reads one: on one line, with no link, and with its trigger only when its text starts
        // with it.
        const line = text.replace(/\n/g, ' ');
        const trigger = run.mention.trigger && line.startsWith(run.mention.trigger) ? run.mention.trigger : '';
        return { text: line, marks: run.marks, link: null, mention: { id: run.mention.id, trigger } };
    }));
}

function keepCharacters(runs, keep) {
    const text = textOf(runs);
    let offset = 0;
    return runs.map(run => {
        let kept = '';
        for (let i = 0; i < run.text.length; i++) {
            if (keep(text, offset + i, run.pre)) kept += run.text[i];
        }
        offset += run.text.length;
        return { text: kept, marks: run.marks, link: run.link, pre: run.pre, mention: run.mention };
    });
}

// Word writes a list item's bullet or number as text, in a span styled mso-list: Ignore.
const isWordListMarker = element => /mso-list:\s*ignore/i.test(element.getAttribute('style') ?? '');

// Google Docs and Word have no code format; people set code in a monospace font there, so that reads as code.
const isMonospace = families => families.split(',')
    .map(family => family.trim().replace(/^["']|["']$/g, '').toLowerCase())
    .some(family => ['monospace', 'courier new', 'courier', 'consolas', 'menlo', 'monaco'].includes(family));

// Inside a link, an underline from a style is the link's own look, as Google Docs writes it, not a format.
function marksOf(element, inherited, inLink, own) {
    let marks = inherited;
    const add = mark => marks = withMark(marks, mark);
    const remove = (...names) => marks = marks.filter(mark => !names.includes(mark));
    // One of the app's marks is its own element, or a span that names it. Such an element isn't also the format
    // it would otherwise stand for, as kbd stands for code.
    const named = element.localName === 'span' ? element.getAttribute('data-tb-mark') : element.localName;
    if (own.has(named) && MARK_ELEMENTS.includes(named) === (element.localName !== 'span')) add(named);
    else if (Object.hasOwn(TAG_MARKS, element.localName)) add(TAG_MARKS[element.localName]);
    // Only a tone's own name, as the editor writes it, is a color; a color from a style is another page's.
    const color = element.localName === 'span' ? element.getAttribute('data-tb-color') : null;
    if (COLORS.includes(color)) add(COLOR + color);
    const style = element.style;
    if (style) {
        const weight = style.fontWeight;
        if (weight === 'bold' || weight === 'bolder' || Number(weight) >= 600) add('bold');
        else if (weight === 'normal' || weight === 'lighter' || (weight && Number(weight) < 600)) remove('bold');
        if (style.fontStyle === 'italic' || style.fontStyle.startsWith('oblique')) add('italic');
        else if (style.fontStyle === 'normal') remove('italic');
        const decoration = `${style.textDecorationLine} ${style.textDecoration}`;
        if (!inLink && decoration.includes('underline')) add('underline');
        if (decoration.includes('line-through')) add('strikethrough');
        if (style.verticalAlign === 'super') add('superscript');
        else if (style.verticalAlign === 'sub') add('subscript');
        else if (style.verticalAlign === 'baseline') remove('subscript', 'superscript');
        if (style.fontFamily && isMonospace(style.fontFamily)) add('code');
    }
    return marks;
}

// A paragraph's last line break shows nothing, so it counts for nothing in offsets. A list item's own text leaves out
// the lists nested in it.

function leaves(block) {
    const walker = document.createTreeWalker(block, NodeFilter.SHOW_ELEMENT | NodeFilter.SHOW_TEXT, {
        acceptNode: (/** @type {Element} */ node) => node !== block && LISTS.has(node.localName)
            ? NodeFilter.FILTER_REJECT
            : node.nodeType === Node.TEXT_NODE || node.localName === 'br' ? NodeFilter.FILTER_ACCEPT
            : NodeFilter.FILTER_SKIP,
    });
    const result = [];
    while (walker.nextNode()) result.push(walker.currentNode);
    return result;
}

const leafLength = (leaf, i, all) => leaf.nodeType === Node.TEXT_NODE ? leaf.data.length : i === all.length - 1 ? 0 : 1;
const indexOf = node => Array.prototype.indexOf.call(node.parentNode.childNodes, node);
// The mention a text node of the block is in, if any.
const mentionOf = (leaf, block) => {
    const span = leaf.parentElement.closest('[data-mention]');
    return span && span !== block && block.contains(span) ? span : null;
};

function offsetAt(block, node, offset) {
    const all = leaves(block);
    const point = block.ownerDocument.createRange();
    const size = node.nodeType === Node.TEXT_NODE ? node.data.length : node.childNodes.length;
    point.setStart(node, Math.min(offset, size));
    let count = 0;
    for (const [i, leaf] of all.entries()) {
        // A point inside a mention counts as the nearer end of it, since a mention is one unit.
        const inMention = leaf === node && mentionOf(leaf, block);
        if (inMention) return count + (offset * 2 < leaf.data.length ? 0 : leaf.data.length);
        if (leaf === node) return count + offset;
        if (point.comparePoint(leaf.parentNode, indexOf(leaf) + 1) > 0) break;
        count += leafLength(leaf, i, all);
    }
    return count;
}

function pointAt(block, offset) {
    const all = leaves(block);
    let count = 0;
    for (const [i, leaf] of all.entries()) {
        const leafSize = leafLength(leaf, i, all);
        // The caret goes before or after a mention, never into its text, which can't be edited.
        const mention = leaf.nodeType === Node.TEXT_NODE && offset <= count + leafSize ? mentionOf(leaf, block) : null;
        if (mention) return [mention.parentNode, indexOf(mention) + (offset > count ? 1 : 0)];
        if (leaf.nodeType === Node.TEXT_NODE ? offset <= count + leafSize : offset === count) {
            return leaf.nodeType === Node.TEXT_NODE ? [leaf, offset - count] : [leaf.parentNode, indexOf(leaf)];
        }
        count += leafSize;
    }
    const nested = [...block.childNodes].findIndex(node => LISTS.has(node.localName));
    return [block, nested >= 0 ? nested : block.childNodes.length];
}
