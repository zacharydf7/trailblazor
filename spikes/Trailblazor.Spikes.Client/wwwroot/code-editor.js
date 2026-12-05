// Spike F: a code editor surface, a textarea with transparent text over an aria-hidden mirror of its text with the
// tokens colored, and a gutter of line numbers. Throwaway: see spikes/code-editor/README.md.

// Keeps each part under Blazor Server's default 32 KB message limit, even at 6 bytes of JSON per control character.
const MAX_PART = 5000;
// Longer lines show untokenized, which also bounds the time a grammar's patterns can take.
const LONG_LINE = 10000;
// Lines drawn above and below the visible ones when wrap is off.
const MARGIN = 20;
// Lines tokenized per slice of idle time.
const IDLE_SLICE = 2000;
const INDENT = '    ';

// A grammar maps state names to rules: each a sticky pattern, the kind of token it marks, and an optional state to
// push or 'pop'.
const grammars = {
    json: {
        start: [
            [/"(?:[^"\\]|\\.)*"(?=\s*:)/y, 'property'],
            [/"(?:[^"\\]|\\.)*"?/y, 'string'],
            [/-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?/y, 'number'],
            [/\b(?:true|false|null)\b/y, 'keyword'],
            [/[{}[\],:]/y, 'operator'],
        ],
    },
    sql: {
        start: [
            [/--.*/y, 'comment'],
            [/\/\*/y, 'comment', 'comment'],
            [/'(?:[^']|'')*'?/y, 'string'],
            [/\b(?:select|from|where|and|or|not|insert|into|values|update|set|delete|join|left|right|inner|outer|on|group|by|order|having|as|null|is|in|like|limit|distinct|case|when|then|else|end|create|table)\b/iy, 'keyword'],
            [/\d+(?:\.\d+)?/y, 'number'],
            [/[=<>!+\-*/%,;().]/y, 'operator'],
        ],
        comment: [
            [/\*\//y, 'comment', 'pop'],
            [/[^*]+|\*/y, 'comment'],
        ],
    },
};

// The tokens of one line, as [from, to, kind] with plain text left out, and the state stack at its end, written as
// state names joined by slashes so two stacks compare as strings.
export function tokenizeLine(grammar, line, state) {
    const tokens = [];
    if (line.length > LONG_LINE) {
        return { tokens, end: state };
    }

    const stack = state.split('/');
    let at = 0;
    while (at < line.length) {
        const rules = grammar[stack.at(-1)];
        let matched = false;
        for (const [pattern, kind, action] of rules) {
            pattern.lastIndex = at;
            const match = pattern.exec(line);
            if (!match || match[0].length === 0) {
                continue;
            }

            const end = at + match[0].length;
            const last = tokens.at(-1);
            if (last && last[1] === at && last[2] === kind) {
                last[1] = end;
            } else {
                tokens.push([at, end, kind]);
            }

            if (action === 'pop') {
                if (stack.length > 1) {
                    stack.pop();
                }
            } else if (action) {
                stack.push(action);
            }

            at = end;
            matched = true;
            break;
        }

        if (!matched) {
            at++;
        }
    }

    return { tokens, end: stack.join('/') };
}

export function attachCodeEditor(root, dotNet) {
    const input = /** @type {HTMLTextAreaElement} */ (root.querySelector('[data-part="input"]'));
    const mirror = /** @type {HTMLElement} */ (root.querySelector('[data-part="mirror"]'));
    const gutter = /** @type {HTMLElement} */ (root.querySelector('[data-part="gutter"]'));
    const page = root.ownerDocument;
    const grammar = grammars[root.dataset.language] ?? grammars.json;
    const wrap = root.dataset.wrap === 'on';

    let lines = input.value.split('\n');
    // ends[i] is the state stack at the end of line i, and tokens[i] its tokens; both are current for lines before
    // dirty.
    let ends = [];
    let tokens = [];
    let dirty = 0;
    // Lines from here on have never been tokenized, so an early stop can't jump past them.
    let frontier = 0;
    // Where the last edit's lines end, so tokenizing past it can stop once a line ends in the state it ended in before.
    let editEnd = -1;
    let lineHeight = 0;
    let idle = 0;
    let lastSent = input.value;
    let leaving = false;

    const stateBefore = index => index === 0 ? 'start' : ends[index - 1];

    // Tokenizes from the first stale line up to and including last.
    const tokenizeTo = last => {
        while (dirty <= last && dirty < lines.length) {
            const before = ends[dirty];
            const { tokens: lineTokens, end } = tokenizeLine(grammar, lines[dirty], stateBefore(dirty));
            tokens[dirty] = lineTokens;
            ends[dirty] = end;
            dirty++;
            // Past the edit, a line that ends as it did before leaves every later line as it was.
            if (dirty > editEnd && before === end && editEnd >= 0) {
                dirty = Math.max(dirty, frontier);
            }
        }
    };

    const tokenizeWhenIdle = () => {
        cancelIdle(idle);
        if (dirty >= lines.length) {
            return;
        }

        idle = requestIdle(() => {
            tokenizeTo(Math.min(lines.length - 1, dirty + IDLE_SLICE));
            draw();
            tokenizeWhenIdle();
        });
    };

    const lineElement = index => {
        const element = page.createElement('div');
        element.className = 'ce-line';
        const text = lines[index];
        if (index < dirty) {
            let at = 0;
            for (const [from, to, kind] of tokens[index]) {
                if (from > at) {
                    element.append(text.slice(at, from));
                }

                const span = page.createElement('span');
                span.className = `ce-${kind}`;
                span.textContent = text.slice(from, to);
                element.append(span);
                at = to;
            }

            if (at < text.length) {
                element.append(text.slice(at));
            }
        } else {
            element.textContent = text;
        }

        // An empty line still needs its height, and the line ends as the textarea's text does, so trailing spaces
        // wrap the same way.
        element.append('\n');
        return element;
    };

    const measure = () => {
        lineHeight = parseFloat(getComputedStyle(input).lineHeight);
        // The mirror's text box is the textarea's, less any scrollbar.
        mirror.style.width = `${input.clientWidth}px`;
    };

    // With wrap off, every line has one height, so only the lines in view and a margin are drawn. With wrap on, the
    // whole text is drawn, since wrapping decides where each line falls.
    const draw = () => {
        if (wrap) {
            tokenizeTo(lines.length - 1 < dirty + 200 ? lines.length - 1 : dirty + 200);
            const fragment = page.createDocumentFragment();
            for (let index = 0; index < lines.length; index++) {
                fragment.append(lineElement(index));
            }

            mirror.replaceChildren(fragment);
            mirror.style.transform = `translateY(${-input.scrollTop}px)`;
            const numbers = page.createDocumentFragment();
            for (const [index, line] of [...mirror.children].entries()) {
                const number = page.createElement('div');
                number.textContent = String(index + 1);
                number.style.height = `${/** @type {HTMLElement} */ (line).offsetHeight}px`;
                numbers.append(number);
            }

            gutter.replaceChildren(numbers);
            gutter.style.transform = `translateY(${-input.scrollTop}px)`;
            return;
        }

        const first = Math.max(0, Math.floor(input.scrollTop / lineHeight) - MARGIN);
        const last = Math.min(lines.length - 1, Math.ceil((input.scrollTop + input.clientHeight) / lineHeight) + MARGIN);
        tokenizeTo(last);
        const fragment = page.createDocumentFragment();
        const numbers = page.createDocumentFragment();
        for (let index = first; index <= last; index++) {
            fragment.append(lineElement(index));
            const number = page.createElement('div');
            number.textContent = String(index + 1);
            numbers.append(number);
        }

        mirror.replaceChildren(fragment);
        gutter.replaceChildren(numbers);
        const top = first * lineHeight - input.scrollTop;
        mirror.style.transform = `translate(${-input.scrollLeft}px, ${top}px)`;
        gutter.style.transform = `translateY(${top}px)`;
    };

    // Finds the lines an edit changed by comparing the old lines with the new from both ends.
    const onInput = () => {
        const next = input.value.split('\n');
        let start = 0;
        const shortest = Math.min(lines.length, next.length);
        while (start < shortest && lines[start] === next[start]) {
            start++;
        }

        let oldEnd = lines.length - 1;
        let newEnd = next.length - 1;
        while (oldEnd >= start && newEnd >= start && lines[oldEnd] === next[newEnd]) {
            oldEnd--;
            newEnd--;
        }

        const removed = oldEnd - start + 1;
        const added = newEnd - start + 1;
        ends.splice(start, removed, ...new Array(added));
        tokens.splice(start, removed, ...new Array(added));
        lines = next;
        frontier = dirty > oldEnd ? dirty + added - removed : Math.min(dirty, start);
        dirty = Math.min(dirty, start);
        editEnd = start + added;
        measure();
        draw();
        tokenizeWhenIdle();
    };

    // Each edit the engine makes goes through insertText, so the browser's undo takes it back.
    const replace = (from, to, text, selectFrom, selectTo) => {
        input.setSelectionRange(from, to);
        if (!page.execCommand('insertText', false, text)) {
            input.setRangeText(text, from, to);
            input.dispatchEvent(new Event('input', { bubbles: true }));
        }

        input.setSelectionRange(selectFrom, selectTo);
    };

    // Tab indents the caret's line, or every selected line; Shift+Tab outdents them.
    const indent = outdent => {
        const { value, selectionStart: start, selectionEnd: end } = input;
        const lineStart = value.lastIndexOf('\n', start - 1) + 1;
        if (!outdent && start === end) {
            replace(start, end, INDENT, start + INDENT.length, start + INDENT.length);
            return;
        }

        const lastLineEnd = value.indexOf('\n', end - (end > start && value[end - 1] === '\n' ? 1 : 0));
        const blockEnd = lastLineEnd < 0 ? value.length : lastLineEnd;
        const block = value.slice(lineStart, blockEnd).split('\n');
        const changed = block.map(line => outdent ? line.replace(/^( {1,4}|\t)/, '') : INDENT + line);
        const firstShift = changed[0].length - block[0].length;
        const text = changed.join('\n');
        replace(lineStart, blockEnd, text, Math.max(lineStart, start + firstShift),
            end + text.length - (blockEnd - lineStart));
    };

    const onKeyDown = event => {
        if (event.isComposing || event.keyCode === 229) {
            return;
        }

        if (event.key === 'Escape') {
            leaving = true;
            return;
        }

        if (event.key === 'Tab' && !event.ctrlKey && !event.altKey && !event.metaKey) {
            if (leaving) {
                leaving = false;
                return;
            }

            event.preventDefault();
            indent(event.shiftKey);
            return;
        }

        leaving = false;
    };

    // The value goes to .NET in parts, each under the message limit.
    const send = async () => {
        const value = input.value;
        if (value === lastSent) {
            return;
        }

        lastSent = value;
        for (let start = 0; ;) {
            let end = Math.min(start + MAX_PART, value.length);
            if (end < value.length && /[\ud800-\udbff]/.test(value[end - 1])) {
                end--;
            }

            const continues = end < value.length;
            await dotNet.invokeMethodAsync('ReceivePart', value.slice(start, end), continues);
            if (!continues) {
                break;
            }

            start = end;
        }

        root.dataset.sent = String(Number(root.dataset.sent ?? 0) + 1);
    };

    const onScroll = () => draw();
    const resized = new ResizeObserver(() => {
        measure();
        draw();
    });

    input.addEventListener('input', onInput);
    input.addEventListener('keydown', onKeyDown);
    input.addEventListener('scroll', onScroll);
    input.addEventListener('change', send);
    resized.observe(input);
    // A web font that arrives after the first paint changes every glyph's width, and with wrap on, where lines fall.
    page.fonts.addEventListener('loadingdone', () => {
        measure();
        draw();
    });

    measure();
    draw();
    tokenizeWhenIdle();
    root.dataset.ready = '';

    return {
        // Sets a value from .NET, which arrives in one call.
        setValue(value) {
            input.value = value;
            lastSent = value;
            lines = value.split('\n');
            ends = [];
            tokens = [];
            dirty = 0;
            frontier = 0;
            editEnd = -1;
            measure();
            draw();
            tokenizeWhenIdle();
        },
        dispose() {
            resized.disconnect();
            cancelIdle(idle);
            input.removeEventListener('input', onInput);
            input.removeEventListener('keydown', onKeyDown);
            input.removeEventListener('scroll', onScroll);
            input.removeEventListener('change', send);
        },
    };
}

// WebKit has no requestIdleCallback.
const requestIdle = callback => typeof requestIdleCallback === 'function'
    ? requestIdleCallback(callback, { timeout: 200 }) : setTimeout(callback, 16);
const cancelIdle = handle => typeof cancelIdleCallback === 'function' ? cancelIdleCallback(handle) : clearTimeout(handle);

// Measurement hooks for the tests.
// Times each key press from keydown to the next animation frame.
export function startTiming(root) {
    const input = root.querySelector('[data-part="input"]');
    const times = [];
    input.addEventListener('keydown', () => {
        const start = performance.now();
        requestAnimationFrame(() => times.push(performance.now() - start));
    }, { capture: true });
    window.__codeEditorTimes = times;
}
