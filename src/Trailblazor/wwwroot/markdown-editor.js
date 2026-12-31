import { isComposing } from './composing.js';
import { isApple } from './platform.js';
import { keepScrollStops } from './scroll-stops.js';
import { fits } from './text-count.js';
import { keepHandle } from './handles.js';

// A markdown editor's toolbar and shortcuts. Each edit replaces the text area's selection through insertText, so the
// browser's undo history keeps it and the text area raises input as it does for typing.
export function createMarkdownEditor(editor) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!editor) {
        return null;
    }

    // The End content, which can hold fields of its own, comes first.
    const area = () => editor.querySelector('.tb-markdown-editor__input');

    // The server lists the commands whose marks the preview keeps, and only those run, from the toolbar or the keys.
    const offers = command => (editor.dataset.commands ?? '').split(' ').includes(command);
    const apply = command => {
        const input = area();
        if (input && !input.disabled && !input.readOnly && edits[command]) {
            replace(input, edits[command](input.value, input.selectionStart, input.selectionEnd));
        }
    };

    const replace = (input, { from, to, text, select }) => {
        // Cut short at the limit, an edit would lose the end of the user's own text.
        if (!fits(input, text.length - (to - from))) {
            return false;
        }

        input.focus();
        input.setSelectionRange(from, to);
        if (!input.ownerDocument.execCommand('insertText', false, text)) {
            input.setRangeText(text, from, to);
            input.dispatchEvent(new Event('input', { bubbles: true }));
        }

        input.setSelectionRange(select[0], select[1]);
        return true;
    };

    const onClick = event => {
        const button = event.target.closest('[data-command]');
        if (button && editor.contains(button) && !button.matches(':disabled, [aria-disabled="true"]')) {
            apply(button.dataset.command);
        }
    };
    const onKeyDown = event => {
        const input = area();
        if (event.target !== input || isComposing(event)) {
            return;
        }

        // Shift+Enter always breaks the line plainly.
        if (event.key === 'Enter' && !input.readOnly
            && !(event.shiftKey || event.ctrlKey || event.metaKey || event.altKey)) {
            const edit = nextItem(input.value, input.selectionStart, input.selectionEnd, offers);
            // Without room for the next item's mark, the browser still breaks the line.
            if (edit && replace(input, edit)) {
                event.preventDefault();
            }

            return;
        }

        if (!(isApple() ? event.metaKey : event.ctrlKey)) {
            return;
        }

        const command = shortcut(event);
        if (command && offers(command)) {
            event.preventDefault();
            apply(command);
        }
    };

    editor.addEventListener('click', onClick);
    editor.addEventListener('keydown', onKeyDown);
    const dropScrollStops = keepScrollStops(editor);

    return keepHandle(editor, {
        dispose() {
            dropScrollStops();
            editor.removeEventListener('click', onClick);
            editor.removeEventListener('keydown', onKeyDown);
        },
    });
}

// The same shortcuts as the rich text editor; the digits come from event.code, since Shift changes the key they
// type. Many keyboards type characters with AltGr, which Windows reports as Ctrl+Alt, so those are left alone.
function shortcut(event) {
    const key = event.key.toLowerCase();
    if (event.altKey) {
        const altGraph = !isApple() && event.getModifierState('AltGraph');
        return altGraph ? undefined : { Digit1: 'heading1', Digit2: 'heading2', Digit3: 'heading3' }[event.code];
    }

    if (event.shiftKey) {
        return key === 'x' ? 'strikethrough' : { Digit9: 'quote', Digit8: 'bullet', Digit7: 'number' }[event.code];
    }

    return { b: 'bold', i: 'italic', e: 'code', k: 'link' }[key];
}

// Each edit takes the text and selection, and gives the range to replace, its new text and what to select after.
const edits = {
    bold: (value, start, end) => wrap(value, start, end, '**'),
    italic: (value, start, end) => wrap(value, start, end, '*'),
    strikethrough: (value, start, end) => wrap(value, start, end, '~~'),
    code: (value, start, end) => value.slice(start, end).includes('\n')
        ? fence(value, start, end) : wrap(value, start, end, '`'),
    link: (value, start, end) => address(value, start, end, '['),
    // The selected text describes the image. It goes in a block of its own, since the preview shows only the
    // description of one with text beside it.
    image: (value, start, end) => {
        const { text, select, ...range } = address(value, start, end, '![');
        const gap = gapBefore(value, start);
        const after = end === value.length || value[end] === '\n' ? '' : '\n\n';
        return { ...range, text: gap + text + after, select: select.map(at => at + gap.length) };
    },
    heading1: (value, start, end) => prefixLines(value, start, end, /^# /, () => '# '),
    heading2: (value, start, end) => prefixLines(value, start, end, /^## /, () => '## '),
    heading3: (value, start, end) => prefixLines(value, start, end, /^### /, () => '### '),
    quote: (value, start, end) => prefixLines(value, start, end, /^> /, () => '> '),
    bullet: (value, start, end) => prefixLines(value, start, end, /^[-*+] /, () => '- '),
    number: (value, start, end) => prefixLines(value, start, end, /^\d+[.)] /, index => `${index + 1}. `),
    rule: (value, start, end) => {
        const text = `${gapBefore(value, start)}---\n\n`;
        return { from: start, to: end, text, select: [start + text.length, start + text.length] };
    },
    // An empty table goes under any selected text, with the caret in its first header cell.
    table: (value, start, end) => {
        const gap = gapBefore(value, end);
        const after = value[end] === '\n' ? '\n' : '\n\n';
        const caret = end + gap.length + 2;
        return { from: end, to: end, text: `${gap}|  |  |\n| --- | --- |\n|  |  |${after}`, select: [caret, caret] };
    },
};

// The line breaks that put a block apart from the text before it.
function gapBefore(value, at) {
    const before = value.slice(0, at);
    return before === '' || before.endsWith('\n\n') ? '' : before.endsWith('\n') ? '\n' : '\n\n';
}

// Makes the selected text a link's or an image's label. With a label, the address is selected, ready to be typed over;
// without one, the caret waits for the label.
function address(value, start, end, mark) {
    const { lead, core, trail } = edges(value.slice(start, end));
    const label = core.replace(/[\\[\]]/g, '\\$&');
    const text = `${lead}${mark}${label}](https://)${trail}`;
    const open = start + lead.length + mark.length;
    const at = open + label.length + 2;
    return { from: start, to: end, text, select: label ? [at, at + 'https://'.length] : [open, open] };
}

// The marks at the start of a quote's or a list item's line, or null on any other line. `next` is what the next line
// starts with. A list in a quote counts as the quote's text, as the preview reads it.
function lineMarks(line) {
    const quote = line.match(/^(?: {0,3}> ?)+/)?.[0];
    if (quote) {
        return { command: 'quote', length: quote.length, next: quote };
    }

    const rule = /^\s*([-*_])(?: *\1){2,} *$/.test(line);
    const item = rule ? null : line.match(/^([ \t]*)(?:([-*+])|(\d{1,9})([.)]))([ \t]+)/);
    if (!item) {
        return null;
    }

    const [whole, indent, bullet, number, dot, space] = item;
    const marker = bullet ?? `${Number(number) + 1}${dot}`;
    return {
        command: bullet ? 'bullet' : 'number', length: whole.length, indent: indent.length,
        next: indent + marker + space,
    };
}

// What Enter does in a list item or a quote: it starts the next one, or ends an empty one. Null where Enter only breaks
// the line: on other lines, before the item's text, in fenced code, and for marks the preview doesn't keep.
function nextItem(value, start, end, offers) {
    const from = value.lastIndexOf('\n', start - 1) + 1;
    const lineEnd = value.indexOf('\n', start);
    const to = lineEnd < 0 ? value.length : lineEnd;
    const line = value.slice(from, to);
    const marks = lineMarks(line);
    // Three backticks with another after them on their line are code in the text, not a fence.
    const fences = value.slice(0, from).match(/^[ \t]*(?:`{3,}(?![^`\n]*`)|~{3})/gm) ?? [];
    if (!marks || !offers(marks.command) || start < from + marks.length || fences.length % 2 === 1) {
        return null;
    }

    if (start !== end || line.slice(marks.length).trim() !== '') {
        const text = `\n${marks.next}`;
        return { from: start, to: end, text, select: [start + text.length, start + text.length] };
    }

    // An empty nested item becomes the next item of the list around it. Any other leaves a blank line, without which
    // the next text would still belong to the item above.
    const text = (marks.indent > 0 && outerItem(value.slice(0, from), marks.indent)) || '\n';
    return { from, to, text, select: [from + text.length, from + text.length] };
}

// The next item's marks in the list that holds an item indented this far, or null when nothing above holds it.
function outerItem(above, indent) {
    for (const line of above.split('\n').reverse()) {
        const marks = lineMarks(line);
        if (marks?.indent < indent) {
            return marks.next;
        }

        if (marks?.indent === undefined && line.trim() !== '' && line.match(/^\s*/)[0].length < indent) {
            return null;
        }
    }

    return null;
}

// Puts marks around the selection, or takes them off when they're already there, inside or just around it. Spaces at
// the selection's ends stay outside the marks, since markdown doesn't read a mark with a space on its inner side.
function wrap(value, start, end, mark) {
    const selected = value.slice(start, end);
    const width = mark.length;
    if (selected.length >= 2 * width && marked(value, start, mark) && marked(value, end - width, mark)) {
        const inner = selected.slice(width, -width);
        return { from: start, to: end, text: inner, select: [start, start + inner.length] };
    }

    // With nothing selected, the marks before and after the caret are apart, not one run.
    const [before, after] = start === end ? [value.slice(0, start), value.slice(end)] : [value, value];
    if (marked(before, start - width, mark) && marked(after, start === end ? 0 : end, mark)) {
        return { from: start - width, to: end + width, text: selected, select: [start - width, end - width] };
    }

    const { lead, core, trail } = edges(selected);
    const text = lead + mark + core + mark + trail;
    const inner = start + lead.length + width;
    return { from: start, to: end, text, select: [inner, inner + core.length] };
}

// The spaces at a selection's ends, which stay outside the marks, and the text between them.
function edges(selected) {
    const core = selected.trim();
    const lead = selected.slice(0, selected.length - selected.trimStart().length);
    return { lead, core, trail: selected.slice(lead.length + core.length) };
}

// Whether the mark is at this place. Two * together are bold's, and three are bold's and italic's.
function marked(text, at, mark) {
    if (at < 0 || text.slice(at, at + mark.length) !== mark) {
        return false;
    }

    if (mark.length > 1) {
        return true;
    }

    let [from, to] = [at, at + 1];
    while (text[from - 1] === mark) {
        from--;
    }

    while (text[to] === mark) {
        to++;
    }

    return to - from === 1 || (mark === '*' && to - from === 3);
}

// The fences go on lines of their own, or the closing one would open a fence that runs to the end.
function fence(value, start, end) {
    end = end > start && value[end - 1] === '\n' ? end - 1 : end;
    const selected = value.slice(start, end);
    const before = start === 0 || value[start - 1] === '\n' ? '' : '\n';
    const after = end === value.length || value[end] === '\n' ? '' : '\n';
    const text = `${before}\`\`\`\n${selected}\n\`\`\`${after}`;
    const inner = start + before.length + 4;
    return { from: start, to: end, text, select: [inner, inner + selected.length] };
}

// Gives each selected line the prefix, replacing any other block's, or takes it off when every line has it. A line's
// indentation stays, so a nested list item stays nested.
function prefixLines(value, start, end, has, prefix) {
    const from = value.lastIndexOf('\n', start - 1) + 1;
    const last = end > start && value[end - 1] === '\n' ? end - 1 : end;
    const lineEnd = value.indexOf('\n', last);
    const to = lineEnd < 0 ? value.length : lineEnd;
    const lines = value.slice(from, to).split('\n');
    const filled = lines.filter(line => line.trim() !== '');
    const indent = line => line.match(/^\s*/)[0];
    const off = filled.length > 0 && filled.every(line => has.test(line.trimStart()));
    // Each indentation level counts from 1, and starts over when a shallower line ends its list.
    const counts = new Map();
    const text = lines.map(line => {
        if (line.trim() === '') {
            return line;
        }

        const depth = indent(line);
        for (const deeper of [...counts.keys()].filter(key => key.length > depth.length)) {
            counts.delete(deeper);
        }

        const index = counts.get(depth) ?? 0;
        counts.set(depth, index + 1);
        const bare = line.trimStart().replace(/^(#{1,6} |> |[-*+] |\d+[.)] )/, '');
        return depth + (off ? bare : prefix(index) + bare);
    }).join('\n');
    return { from, to, text, select: [from, from + text.length] };
}
