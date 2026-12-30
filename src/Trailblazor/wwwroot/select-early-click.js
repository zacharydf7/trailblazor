import { inAppControl } from './field-slots.js';

// A select's script attaches some time after the select renders, longer on a slow link. A click that lands first
// marks the select, and the script opens the list when it attaches, unless the user has since moved on.
// The marked selects in the window an event was in: a part of the page can show in a window of its own.
const pending = event => (event.target.ownerDocument ?? document)
    .querySelectorAll('.tb-select__trigger[data-open-when-ready]');

document.addEventListener('click', event => {
    const target = /** @type {Element} */ (event.target);
    const control = target.closest?.('[data-part="control"]');
    /** @type {HTMLElement} */
    const combobox = control?.querySelector(':scope > .tb-select__trigger');
    // Skip what the attached select ignores too: its buttons, its popup, a chip's remove mark and the app's own
    // controls in the start and end slots.
    const wanted = combobox && !('ready' in combobox.dataset) && !inAppControl(target)
        && !target.closest('button, [popover], [data-part="chip-remove"]') ? combobox : null;
    // A second click on the same select cancels the first, just as it would close an attached select's list.
    const again = wanted && 'openWhenReady' in wanted.dataset;
    for (const marked of pending(event)) {
        delete marked.dataset.openWhenReady;
    }

    // A select that waits for its first use starts its script when it takes focus, which a click beside the combobox,
    // such as on its chevron, doesn't give it.
    if (wanted && !again) {
        wanted.dataset.openWhenReady = '';
        if ('attachOnUse' in wanted.dataset) {
            wanted.focus();
        }
    }

    // A click on the label of a select that waits for its first use focuses it, as the script would.
    const label = target.closest?.('label[data-part="label"]');
    if (label?.id) {
        /** @type {HTMLElement} */ (label.ownerDocument
            .querySelector(`.tb-select__trigger[data-attach-on-use][aria-labelledby="${CSS.escape(label.id)}"]`))
            ?.focus();
    }
}, { capture: true });

// An opening key pressed before the script attaches, as just after focus starts a waiting select's script, marks the
// select to open when it attaches. A read-only one doesn't open.
const openingKeys = ['ArrowDown', 'ArrowUp', 'Enter', ' '];
document.addEventListener('keydown', event => {
    /** @type {HTMLElement} */
    const combobox = /** @type {Element} */ (event.target)
        .closest?.('.tb-select__trigger:not([aria-readonly="true"])');
    if (combobox && !('ready' in combobox.dataset) && openingKeys.includes(event.key) && !event.ctrlKey
        && !event.metaKey) {
        event.preventDefault();
        combobox.dataset.openWhenReady = '';
    }
}, { capture: true });

// Focus moving to anything outside the select, as by Tab, means the user has moved on.
document.addEventListener('focusin', event => {
    for (const marked of pending(event)) {
        if (!marked.parentElement.contains(event.target)) {
            delete marked.dataset.openWhenReady;
        }
    }
}, { capture: true });
