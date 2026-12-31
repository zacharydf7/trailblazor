import { isComposing } from './composing.js';
import { keepHandle } from './handles.js';

// Any decimal digit becomes its ASCII digit, as TbCodeField does. Each run of digits in Unicode counts 0 to 9 in order,
// so a digit's value is its distance from the start of its run, modulo 10.
const isDigit = character => /\p{Nd}/u.test(character);
const asciiDigits = text => text.replace(/\p{Nd}/gu, digit => {
    const point = digit.codePointAt(0);
    let start = point;
    while (isDigit(String.fromCodePoint(start - 1))) {
        start--;
    }

    return String((point - start) % 10);
});

// Drop characters the code doesn't take, such as the dash in "123-456", before maxlength cuts the code short.
const keep = (input, text) => (asciiDigits(text).match(input.dataset.characters === 'digits' ? /[0-9]/g : /[0-9a-z]/gi)
    ?? []).join('');
const insert = (input, text) => {
    const start = input.selectionStart ?? input.value.length;
    const end = input.selectionEnd ?? start;
    const room = input.maxLength - (input.value.length - (end - start));
    input.setRangeText(keep(input, text).slice(0, Math.max(room, 0)), start, end, 'end');
    input.dispatchEvent(new Event('input', { bubbles: true }));
};
const onBeforeInput = (/** @type {InputEvent} */ event) => {
    const input = /** @type {HTMLInputElement} */ (event.target);
    if (event.inputType === 'insertText' && event.data && keep(input, event.data) !== event.data) {
        event.preventDefault();
        if (keep(input, event.data)) {
            insert(input, event.data);
        }
    }
};
const onPaste = (/** @type {ClipboardEvent} */ event) => {
    const input = /** @type {HTMLInputElement} */ (event.target);
    const pasted = event.clipboardData?.getData('text') ?? '';
    if (input.readOnly || input.disabled || keep(input, pasted) === pasted) {
        return;
    }

    event.preventDefault();
    insert(input, pasted);
};
// Text from an input method can't be canceled in beforeinput, so the value is cleaned once composing ends.
const onCompositionEnd = (/** @type {Event} */ event) => {
    const input = /** @type {HTMLInputElement} */ (event.target);
    const kept = keep(input, input.value).slice(0, input.maxLength);
    if (kept !== input.value) {
        input.value = kept;
        input.dispatchEvent(new Event('input', { bubbles: true }));
    }
};

// A static page has no circuit to attach its code fields, so their typing and pasting are filtered from here.
const onStaticField = filter => event => {
    if (/** @type {Element} */ (event.target).matches?.('input.tb-code-field__input[data-static]')) {
        filter(event);
    }
};
document.addEventListener('beforeinput', onStaticField(onBeforeInput));
document.addEventListener('paste', onStaticField(onPaste));
document.addEventListener('compositionend', onStaticField(onCompositionEnd));

export function attachCodeField(input) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!input) {
        return null;
    }

    // The browser raises change only for a user's edits, so the script raises it on blur and Enter for text it put in.
    let committed = input.value;
    const onCommit = () => {
        committed = input.value;
    };
    const commit = () => {
        if (input.value !== committed) {
            input.dispatchEvent(new Event('change', { bubbles: true }));
        }
    };
    const onKeyDown = event => {
        if (event.key === 'Enter' && !isComposing(event)) {
            commit();
        }
    };

    input.addEventListener('beforeinput', onBeforeInput);
    input.addEventListener('paste', onPaste);
    input.addEventListener('compositionend', onCompositionEnd);
    input.addEventListener('focus', onCommit);
    input.addEventListener('change', onCommit);
    input.addEventListener('blur', commit);
    input.addEventListener('keydown', onKeyDown);
    input.dataset.ready = '';
    return keepHandle(input, {
        dispose() {
            input.removeEventListener('beforeinput', onBeforeInput);
            input.removeEventListener('paste', onPaste);
            input.removeEventListener('compositionend', onCompositionEnd);
            input.removeEventListener('focus', onCommit);
            input.removeEventListener('change', onCommit);
            input.removeEventListener('blur', commit);
            input.removeEventListener('keydown', onKeyDown);
        },
    });
}
