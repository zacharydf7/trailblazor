import { createAnchoredPosition } from './anchored-position.js';
import { discard, flush } from './debounced-input.js';
import { isComposing } from './composing.js';
import { callDotNet, textParts } from './dotnet-call.js';
import { ignoreHeldKey } from './held-key.js';
import { pointerMoved } from './resting-pointer.js';
import { keepHandle } from './handles.js';
// A tag input's keys. Enter or a separator adds what was typed, pasted text is split into tags, Backspace in an empty
// input removes the last tag, and the arrow keys move between the tags' remove buttons. Each change reaches the server
// as an event on the input, which a test can raise the same way.
const add = (input, text) => {
    for (const part of textParts(text)) {
        input.dispatchEvent(new CustomEvent('tb-tag-add', { bubbles: true, detail: part }));
    }
};
// A removal names its tag by key, as a click does, since an earlier removal not yet rendered can shift its position.
const remove = (input, button, focus) =>
    input.dispatchEvent(new CustomEvent('tb-tag-remove',
        { bubbles: true, detail: { key: button.dataset.key, focus } }));

// The suggestions' list, which works as an autocomplete's does: typing opens it and the server fills it, Down and Up
// open it and move an active suggestion in the browser, and choosing one clicks it, which reaches the server. Focus
// stays in the input.
function createSuggestions(input, field, listbox, events) {
    const choosable = '[role="option"]:not([aria-disabled="true"])';
    const options = () => [...listbox.querySelectorAll(choosable)];
    const isOpen = () => listbox.matches(':popover-open');
    let active = null;
    let position = null;

    const setActive = option => {
        active?.removeAttribute('data-active');
        active = option ?? null;
        if (active) {
            active.setAttribute('data-active', '');
            input.setAttribute('aria-activedescendant', active.id);
            active.scrollIntoView({ block: 'nearest' });
        } else {
            input.removeAttribute('aria-activedescendant');
        }
    };
    // Heard on the page only while the list is open, so Escape on a closed list reaches what surrounds it, such as a
    // dialog.
    const onDocumentKeyDown = event => {
        if (event.key === 'Escape' && !isComposing(event)) {
            event.preventDefault();
            close();
        }
    };
    // Typing searches by itself, so only an open from the keys asks the server to browse.
    const open = browse => {
        if (input.disabled || input.readOnly || isOpen()) {
            return;
        }

        listbox.showPopover();
        input.ownerDocument.addEventListener('keydown', onDocumentKeyDown, true);
        position = createAnchoredPosition(listbox, field, { side: 'Bottom', align: 'Start', offset: 4 });
        input.setAttribute('aria-expanded', 'true');
        callDotNet(events, 'OnToggle', true);
        if (browse) {
            callDotNet(events, 'OnBrowse', input.value);
        }
    };
    // Text still waiting out the delay is sent first, so no input sent later opens the list again.
    const close = () => {
        flush(input);
        if (!isOpen()) {
            return;
        }

        listbox.hidePopover();
        input.ownerDocument.removeEventListener('keydown', onDocumentKeyDown, true);
        position?.dispose();
        position = null;
        setActive(null);
        input.setAttribute('aria-expanded', 'false');
        callDotNet(events, 'OnToggle', false);
    };
    const move = step => {
        const list = options();
        if (list.length === 0) {
            return;
        }

        const index = list.indexOf(active);
        setActive(index < 0 ? (step > 0 ? list[0] : list.at(-1)) : list[(index + step + list.length) % list.length]);
    };

    const onInput = () => {
        setActive(null);
        open(false);
    };
    // Pressing a suggestion would take focus from the input, which closes the list before the click arrives.
    const onListboxPointerDown = event => event.preventDefault();
    // A choice replaces the typed text, so text still waiting is dropped rather than searched. The server puts the
    // suggestion back in the input if it refuses it.
    const onListboxClick = event => {
        if (event.target.closest(choosable)) {
            discard(input);
            input.value = '';
            close();
        }
    };
    const onListboxPointerMove = event => {
        const option = event.target.closest(choosable);
        if (option && option !== active && pointerMoved(event)) {
            setActive(option);
        }
    };
    // An active suggestion the server took away, as a new search ran, is no longer active.
    const observer = new MutationObserver(() => {
        if (active && !listbox.contains(active)) {
            setActive(null);
        }
    });

    observer.observe(listbox, { childList: true, subtree: true });
    input.addEventListener('input', onInput);
    listbox.addEventListener('pointerdown', onListboxPointerDown);
    listbox.addEventListener('click', onListboxClick);
    listbox.addEventListener('pointermove', onListboxPointerMove);

    return {
        close,
        // True when the key was the list's. Enter with no suggestion active is left to the field, which adds the text.
        onKeyDown(event) {
            // The list can still hold suggestions from before the field turned read-only, and the keys must not
            // reach them.
            if (event.ctrlKey || event.metaKey || input.readOnly) {
                return false;
            }

            switch (event.key) {
                case 'ArrowDown':
                case 'ArrowUp':
                    if (!isOpen()) {
                        open(true);
                        if (event.altKey) {
                            break;
                        }
                    }

                    move(event.key === 'ArrowDown' ? 1 : -1);
                    break;
                case 'Enter':
                    if (!active) {
                        return false;
                    }

                    // Enter's repeats would submit the form, as the input is empty now.
                    ignoreHeldKey(input.ownerDocument);
                    active.click();
                    break;
                default:
                    return false;
            }

            event.preventDefault();
            return true;
        },
        dispose() {
            close();
            // A list taken out of the page while open is no longer open, so close() leaves these behind.
            input.ownerDocument.removeEventListener('keydown', onDocumentKeyDown, true);
            position?.dispose();
            position = null;
            setActive(null);
            observer.disconnect();
            input.removeEventListener('input', onInput);
            listbox.removeEventListener('pointerdown', onListboxPointerDown);
            listbox.removeEventListener('click', onListboxClick);
            listbox.removeEventListener('pointermove', onListboxPointerMove);
        },
    };
}

// The listbox and events come with suggestions, and are null without them.
export function createTagInput(input, listbox, events) {
    const field = input.closest('[data-part="control"]');
    if (!field) {
        return null;
    }

    const suggestions = listbox ? createSuggestions(input, field, listbox, events) : null;
    const buttons = () => [...field.querySelectorAll('[data-part="remove"]')];
    // A removal moves focus once the server has rendered it, unless a key pressed in the field since then has moved
    // focus; focus then stays where the key put it. If the render takes away the button that still had focus (the
    // removed tag's own), focus falls to the page itself and the removal moves it as it would have.
    let keyAfterRemoval = false;
    const startRemoval = () => keyAfterRemoval = false;
    const separators = () => input.dataset.separators ?? '';
    const backKey = () => getComputedStyle(field).direction === 'rtl' ? 'ArrowRight' : 'ArrowLeft';
    const forwardKey = () => getComputedStyle(field).direction === 'rtl' ? 'ArrowLeft' : 'ArrowRight';

    // The text leaves the input as it's sent, and a search for it still waiting in the browser is dropped; the server
    // puts back any it refuses.
    const send = text => {
        discard(input);
        input.value = '';
        suggestions?.close();
        add(input, text);
    };
    const commit = () => send(input.value);

    const onInputKey = event => {
        if (isComposing(event) || suggestions?.onKeyDown(event)) {
            return;
        }

        if (event.ctrlKey || event.metaKey || event.altKey) {
            return;
        }

        // Enter in an empty input is left to the form, so it still submits.
        if (event.key === 'Enter' && input.value.trim() !== '') {
            event.preventDefault();
            ignoreHeldKey(input.ownerDocument);
            commit();
        } else if (event.key === 'Enter') {
            suggestions?.close();
        } else if (event.key.length === 1 && separators().includes(event.key)) {
            event.preventDefault();
            if (input.value.trim() !== '') {
                commit();
            }
        } else if (event.key === 'Backspace' && input.value === '' && buttons().length > 0) {
            // WebKit's Windows and Linux ports would otherwise go back a page.
            event.preventDefault();
            startRemoval();
            remove(input, buttons().at(-1), 'input');
        } else if (event.key === backKey() && input.selectionStart === 0 && input.selectionEnd === 0
            && buttons().length > 0) {
            event.preventDefault();
            buttons().at(-1).focus();
        }
    };

    const onTagKey = event => {
        const button = event.target.closest?.('[data-part="remove"]');
        if (!button || event.ctrlKey || event.metaKey || event.altKey) {
            return;
        }

        const all = buttons();
        const index = all.indexOf(button);
        const moves = {
            [backKey()]: () => (all[index - 1] ?? button).focus(),
            [forwardKey()]: () => (all[index + 1] ?? input).focus(),
            Home: () => all[0].focus(),
            End: () => input.focus(),
            Backspace: () => {
                startRemoval();
                remove(input, button, 'previous');
            },
            Delete: () => {
                startRemoval();
                remove(input, button, 'next');
            },
        };
        if (moves[event.key]) {
            event.preventDefault();
            moves[event.key]();
        }
    };

    // Pasted text with a separator or a line break becomes a tag for each part, which the server splits. A text box
    // drops line breaks, even ones a script writes, so the text goes straight to the server.
    const onPaste = event => {
        const pasted = event.clipboardData?.getData('text') ?? '';
        if (!/[\r\n]/.test(pasted) && ![...separators()].some(separator => pasted.includes(separator))) {
            return;
        }

        event.preventDefault();
        const value = input.value;
        send(value.slice(0, input.selectionStart) + pasted + value.slice(input.selectionEnd));
    };

    // Leaving the field adds what was typed. With nothing typed, the event still goes, to take back an old message.
    // Switching to another window blurs the input too, but leaves it the active element, and isn't leaving: like a move
    // to a tag, it only closes the list and keeps the text.
    const onLeave = event => {
        if (!field.contains(event.relatedTarget) && input.ownerDocument.activeElement !== input) {
            commit();
        } else {
            suggestions?.close();
        }
    };

    const onAnyKey = () => keyAfterRemoval = true;
    const onClick = event => {
        if (event.target.closest?.('[data-part="remove"]')) {
            startRemoval();
        }
    };

    // Safari doesn't focus a pressed button, so a press on the clear button would look like leaving the field and add
    // what was typed as a tag.
    const onPointerDown = event => {
        if (event.target.closest('[data-part="clear"]')) {
            event.preventDefault();
        }
    };

    field.addEventListener('keydown', onAnyKey, true);
    field.addEventListener('click', onClick);
    field.addEventListener('mousedown', onPointerDown);
    input.addEventListener('keydown', onInputKey);
    input.addEventListener('paste', onPaste);
    input.addEventListener('blur', onLeave);
    field.addEventListener('keydown', onTagKey);

    input.dataset.ready = '';
    return keepHandle(input, {
        // Text the server refused goes back in front of anything typed since, joined by a separator so it splits the
        // same way when it's added again. With no separator to join them, only the first comes back, not a merged tag.
        restore(texts) {
            const shown = separators() === '' ? texts.slice(0, 1) : texts;
            input.value = [...shown, input.value].filter(text => text !== '').join(`${separators()[0] ?? ''} `);
        },
        // A tag's remove button by its position, or the input for -1 or a position past the last tag.
        focusTag(index) {
            const page = field.ownerDocument;
            if (!keyAfterRemoval || page.activeElement === page.body) {
                (buttons()[index] ?? input).focus();
            }
        },
        dispose() {
            suggestions?.dispose();
            input.removeEventListener('keydown', onInputKey);
            input.removeEventListener('paste', onPaste);
            input.removeEventListener('blur', onLeave);
            field.removeEventListener('keydown', onTagKey);
            field.removeEventListener('keydown', onAnyKey, true);
            field.removeEventListener('click', onClick);
            field.removeEventListener('mousedown', onPointerDown);
        },
    });
}
