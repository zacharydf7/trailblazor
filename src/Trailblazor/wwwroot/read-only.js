// Native checkboxes, radios, range inputs and selects ignore readonly, so a field marks them aria-readonly (a radio
// through its group) and they are held still here. The JS initializer imports this at startup, so static pages are
// covered too.
const steppingKeys = new Set(['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'PageUp', 'PageDown', 'Home', 'End']);
const arrowKeys = new Set(['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight']);
const readOnlyRadio = '[role=radiogroup][aria-readonly=true] input[type=radio]';

document.addEventListener('click', event => {
    if (/** @type {Element} */ (event.target).matches?.(
        `input[type=checkbox][aria-readonly=true], ${readOnlyRadio}`)) {
        event.preventDefault();
    }
}, { capture: true });

// A list can change by the pointer, the keys or assistive technology, so whatever changed it, the choice it was
// rendered with comes back.
document.addEventListener('input', event => {
    const select = /** @type {HTMLSelectElement} */ (event.target);
    if (select.matches?.('select[aria-readonly=true]')) {
        for (const option of select.options) {
            option.selected = option.defaultSelected;
        }
    }
}, { capture: true });

document.addEventListener('keydown', event => {
    const target = /** @type {HTMLInputElement} */ (event.target);
    if (steppingKeys.has(event.key) && target.matches?.('input[type=range][aria-readonly=true]')) {
        event.preventDefault();
    } else if (arrowKeys.has(event.key) && target.matches?.(readOnlyRadio)) {
        // The arrows still move focus through the options, wrapping as most browsers do, but choose nothing.
        event.preventDefault();
        const radios = [...target.closest('[role=radiogroup]').querySelectorAll('input[type=radio]:not(:disabled)')];
        const back = event.key === 'ArrowUp'
            || event.key === (getComputedStyle(target).direction === 'rtl' ? 'ArrowRight' : 'ArrowLeft');
        const next = radios[(radios.indexOf(target) + (back ? radios.length - 1 : 1)) % radios.length];
        /** @type {HTMLElement} */ (next).focus();
    }
}, { capture: true });
