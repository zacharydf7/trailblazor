import { isComposing } from './composing.js';
import { asciiNumber } from './digits.js';
import { onEachPage, watchSizes } from './pages.js';
import { keepHandle } from './handles.js';
// A formatted number field is a text box acting as a spin button, so Up and Down step it rather than move the caret.
// Text the user edited commits first, so the step starts from it; unedited text matches the rendered aria-valuetext,
// and committing that would round the value to what the format shows. A duration field says its value in words, so it
// gives the text it shows in data-text. The JS initializer imports this at startup.
document.addEventListener('keydown', event => {
    const input = /** @type {HTMLInputElement} */ (event.target);
    if ((event.key === 'ArrowUp' || event.key === 'ArrowDown') && !isComposing(event)
        && input.matches?.('input[type=text][role=spinbutton][data-part=input]')) {
        if (!input.readOnly && input.value !== (input.dataset.text ?? input.getAttribute('aria-valuetext'))) {
            input.dispatchEvent(new Event('change', { bubbles: true }));
        }

        event.preventDefault();
    }
}, { capture: true });

// A plain number box has a step of "any", since a form with the browser's checks wouldn't submit a number off the step.
// It gets the field's own step from data-step while an arrow key is down, for the browser to step by.
const giveStep = (/** @type {KeyboardEvent | FocusEvent} */ event) => {
    const input = /** @type {HTMLInputElement} */ (event.target);
    if (input.matches?.('input[type=number][data-step]')) {
        const steps = event.type === 'keydown' && 'key' in event && /^Arrow(Up|Down)$/.test(event.key);
        input.step = steps ? input.dataset.step : 'any';
    }
};
for (const type of ['keydown', 'keyup', 'focusout']) {
    document.addEventListener(type, giveStep, { capture: true });
}

// Chromium steps a focused number box when the wheel turns over it, which changes a value the user only scrolled
// past. It leaves a read-only box alone and still scrolls the page, so the box is read-only for that one event.
document.addEventListener('wheel', event => {
    const input = /** @type {HTMLInputElement} */ (event.target);
    if (input === input.ownerDocument?.activeElement && input.matches?.('input[type=number][data-part=input]')
        && !input.readOnly) {
        input.readOnly = true;
        setTimeout(() => input.readOnly = false);
    }
}, { capture: true, passive: true });

// Chromium and Safari drop the digits of other scripts, such as ٣, from a number box, so they go in as ASCII ones.
// Safari only says which key was pressed, not what it would put in, so a typed digit is taken from its key.
let inserting = false;
const insertAscii = (/** @type {Event} */ event, /** @type {string} */ text) => {
    const input = /** @type {HTMLInputElement} */ (event.target);
    const ascii = asciiNumber(text);
    if (inserting || ascii === text || !event.cancelable
        || !input.matches?.('input[type=number][data-part]:not([readonly])')) {
        return;
    }

    event.preventDefault();
    if (!ascii) {
        return;
    }

    // A number box has no selection API, so only this puts text at its caret.
    const edit = (/** @type {string} */ command, value = '') =>
        input.ownerDocument.execCommand(command, false, value);
    const unreadable = input.validity.badInput;
    // Safari raises beforeinput for these edits too.
    inserting = true;
    edit('insertText', ascii);
    // Chromium in Persian or Arabic shows a value in that script's digits and can't read ASCII ones beside them, so
    // there the digits go in as typed. A decimal sign doesn't: it could be dropped, and 4.5 would become 45.
    if (!unreadable && input.validity.badInput && /^\p{Nd}+$/u.test(text)) {
        [...ascii].forEach(() => edit('delete'));
        const kept = input.value;
        edit('insertText', text);
        // It drops the digits of a third script, so the ASCII ones go back in for the field to show its error.
        if (input.value === kept) {
            edit('insertText', ascii);
        }
    }

    inserting = false;
};
document.addEventListener('keydown', event => {
    if (event.key?.length === 1 && !event.ctrlKey && !event.metaKey && !isComposing(event)) {
        insertAscii(event, event.key);
    }
}, { capture: true });
document.addEventListener('beforeinput', event =>
    insertAscii(event, event.data ?? event.dataTransfer?.getData('text') ?? ''), { capture: true });

let lastPointer = 'mouse';
document.addEventListener('pointerdown', event => lastPointer = event.pointerType, { capture: true });
const typed = new WeakSet();
document.addEventListener('input', event => typed.add(event.target), { capture: true });
document.addEventListener('change', event => typed.delete(event.target), { capture: true });

// A click on a step button puts focus in the input, as a number box's own spinner does, so the arrow keys keep working and
// focus isn't lost when the button turns off at a limit. Focus stays in the input, so it fires no change event and typed
// text commits here instead. Unedited text isn't committed: a second click before the first renders would send the old
// text and undo the first step. A touch doesn't move focus there, since that would open the on-screen keyboard.
document.addEventListener('mousedown', event => {
    const button = /** @type {Element} */ (event.target).closest?.('[data-part="increment"], [data-part="decrement"]');
    /** @type {HTMLInputElement} */
    const input = button?.closest('[data-part="control"]').querySelector('input[data-part="input"]');
    if (!input || event.button !== 0) {
        return;
    }

    event.preventDefault();
    if (typed.has(input)) {
        input.dispatchEvent(new Event('change', { bubbles: true }));
    }

    if (lastPointer === 'mouse') {
        input.focus();
    }
});

const isOver = (/** @type {Element} */ button, /** @type {PointerEvent} */ event) => {
    const { left, right, top, bottom } = button.getBoundingClientRect();
    return event.clientX >= left && event.clientX < right && event.clientY >= top && event.clientY < bottom;
};

// A mouse press on a step button that turned off at a limit passes through to the box, so this finds the button under the
// pointer and commits any typed text. It doesn't step, since the button looked off when it was pressed. A touch commits
// the text only as it lifts, when the blur it causes can turn the button back on in time for the tap's click, so that
// click is dropped.
const offButton = '[data-part="increment"]:disabled, [data-part="decrement"]:disabled';
let touchedOff = null;
document.addEventListener('pointerdown', event => {
    const box = /** @type {Element} */ (event.target).closest?.('[data-part="control"]');
    const input = box?.querySelector('input[data-part="input"]');
    const under = [...(box?.querySelectorAll(offButton) ?? [])].find(button => isOver(button, event));
    touchedOff = event.pointerType === 'mouse' ? null : under;
    if (under && event.pointerType === 'mouse' && event.button === 0 && typed.has(input)) {
        input.dispatchEvent(new Event('change', { bubbles: true }));
    }
}, { capture: true });

const spinner = 'input[data-part="input"]:is([type=number], [role=spinbutton])';
const step = (input, direction, how) => input.dispatchEvent(new CustomEvent('tb-number-step',
    { bubbles: true, detail: { direction, large: false, held: false, ...how } }));

// Page Up and Page Down take a large step, in a number box and a formatted field alike. Typed text commits first, so
// the step starts from it.
document.addEventListener('keydown', event => {
    const input = /** @type {Element} */ (event.target);
    if ((event.key === 'PageUp' || event.key === 'PageDown') && !isComposing(event) && !event.altKey && !event.ctrlKey
        && !event.metaKey && input.matches?.(spinner)) {
        event.preventDefault();
        if (typed.has(input)) {
            input.dispatchEvent(new Event('change', { bubbles: true }));
        }

        step(input, event.key === 'PageUp' ? 1 : -1, { large: true });
    }
}, { capture: true });

// Holding a step button steps again and again, faster the longer it's held, and pauses while the pointer is off the
// button. The field shows each step, and the value changes once, when the button is let go. A touch's mouse events
// come only once it lifts, too late for the mousedown handler above to commit typed text, so the first repeat does.
const holdDelay = 400;
const firstRepeat = 150;
const fastestRepeat = 40;
const speedUp = 0.85;
let holding = null;
// The click that ends a hold would step once more, so it's dropped. A touch's click can come a while after it lifts, so
// the next click on the button within a second is dropped, unless a new press comes first.
const dropWindow = 1000;
let dropping = null;

const release = () => {
    if (!holding) {
        return;
    }

    const { button, input, timer, repeated, turnedOff } = holding;
    clearTimeout(timer);
    turnedOff.disconnect();
    holding = null;
    if (repeated) {
        step(input, 0);
        dropping = { button, until: performance.now() + dropWindow };
    }
};

document.addEventListener('pointerdown', event => {
    release();
    dropping = null;
    /** @type {HTMLButtonElement} */
    const button = /** @type {Element} */ (event.target).closest?.('[data-part="increment"], [data-part="decrement"]');
    const input = button?.closest('[data-part="control"]')?.querySelector(spinner);
    if (!input || button.disabled || event.button !== 0) {
        return;
    }

    const direction = button.dataset.part === 'increment' ? 1 : -1;
    // A button that turns off, as in a form disabled during a save, ends the hold, even if it's back on in no time.
    const turnedOff = new MutationObserver(() => clearTimeout(hold.timer));
    turnedOff.observe(button, { attributeFilter: ['disabled'] });
    const hold = { button, input, turnedOff, pointer: event.pointerId, repeated: false, away: false, timer: 0 };
    let wait = firstRepeat;
    const repeat = () => {
        if (!hold.away) {
            if (!hold.repeated && typed.has(input)) {
                input.dispatchEvent(new Event('change', { bubbles: true }));
            }

            hold.repeated = true;
            step(input, direction, { held: true });
            wait = Math.max(fastestRepeat, wait * speedUp);
        }

        hold.timer = setTimeout(repeat, wait);
    };
    hold.timer = setTimeout(repeat, holdDelay);
    holding = hold;
}, { capture: true });
// A touch's events all go to the button it started on, so its position tells whether it's still over the button.
document.addEventListener('pointermove', event => {
    if (holding && event.pointerId === holding.pointer) {
        holding.away = !isOver(holding.button, event);
    }
}, { capture: true, passive: true });
document.addEventListener('pointerup', () => {
    release();
    if (touchedOff) {
        dropping = { button: touchedOff, until: performance.now() + dropWindow };
        touchedOff = null;
    }
}, { capture: true });
document.addEventListener('pointercancel', release, { capture: true });
// Captured on the button's own window, so the click never reaches the button or the app, even in another window.
const dropClick = (/** @type {MouseEvent} */ event) => {
    if (dropping && performance.now() < dropping.until && dropping.button.contains(event.target)) {
        event.stopPropagation();
        event.preventDefault();
        dropping = null;
    }
};
onEachPage(page => page.defaultView.addEventListener('click', dropClick, { capture: true }));
// A long press on a touch screen would open a menu, on some systems only once it lifts.
document.addEventListener('contextmenu', event => {
    if (holding || dropping?.button.contains(event.target)) {
        event.preventDefault();
    }
}, { capture: true });

// A box too narrow for its step buttons and about four digits hides the buttons, as HideStepButtons does, instead of
// squeezing the value out of sight. The input's own width decides, so Start and End content, size and density count.
// While they're hidden, the buttons come back once the input has room for them and the digits.
const buttonRoom = new WeakMap();
// Reading any width here makes WebKit lay out what waits for a late style sheet, and a size that changes inside this
// callback is reported as a loop error. So a box with no size yet is left until the browser gives it one.
const fits = watchSizes(entries => entries.filter(entry => entry.borderBoxSize[0].inlineSize > 0)
    .forEach(({ target }) => fitStepButtons(target)));

function fitStepButtons(control) {
    const input = control.querySelector(':scope > [data-part="input"]');
    const buttons = [...control.querySelectorAll(':scope > :is([data-part="increment"], [data-part="decrement"])')];
    // A hidden box, such as one in a hidden tab panel, has nothing to measure until it shows again.
    if (!input || buttons.length === 0 || control.clientWidth === 0) {
        return;
    }

    const digits = 2.5 * parseFloat(getComputedStyle(input).fontSize);
    if (!('narrow' in control.dataset)) {
        const gap = parseFloat(getComputedStyle(control).columnGap) || 0;
        buttonRoom.set(control, buttons.reduce((room, button) => room + button.getBoundingClientRect().width + gap, 0));
        if (input.clientWidth < digits) {
            control.dataset.narrow = '';
        }
    } else if (input.clientWidth - buttonRoom.get(control) >= digits) {
        delete control.dataset.narrow;
    }
}

export function watchWidth(input) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!input) {
        return null;
    }

    const control = input.closest('[data-part="control"]');
    fits.observe(control);
    // A clear button that comes or goes changes the input's room but not the box's size.
    const contents = new MutationObserver(() => fitStepButtons(control));
    contents.observe(control, { childList: true, subtree: true });
    return keepHandle(input, {
        dispose() {
            fits.unobserve(control);
            contents.disconnect();
        },
    });
}

// A static or prerendered box has no session to call watchWidth, so the page watches each one it shows, on load and
// after each enhanced update. An update takes data-narrow off with the server's markup, so each box is fitted again.
export function watchPageWidths() {
    document.querySelectorAll('[data-part="control"]:has(> [data-part="increment"])').forEach(control => {
        fits.observe(control);
        fitStepButtons(control);
    });
}

watchPageWidths();
