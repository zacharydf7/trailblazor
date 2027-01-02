// Safari doesn't focus a button when it's clicked, so the control last pressed stands in for the focused one.
// Trailblazor's JS initializer imports this at startup, so presses before any overlay loads are still seen.
const pressableSelector = 'a[href], button, input, select, textarea, [tabindex]';
let lastPressed = null;
let pointerLast = false;
let actions = 0;

document.addEventListener('pointerdown', event => {
    actions++;
    lastPressed = /** @type {Element} */ (event.target).closest?.(pressableSelector) ?? null;
    pointerLast = true;
}, { capture: true });

document.addEventListener('keydown', () => {
    actions++;
    pointerLast = false;
}, { capture: true });

// A screen reader can click without a press or a key.
document.addEventListener('click', () => {
    actions++;
}, { capture: true });

// Counts presses, keys and clicks, so a caller that compares two counts knows whether the user did anything in between.
export const userActions = () => actions;

// Whether the user last acted with a press rather than a key.
export const pressedLast = () => pointerLast;

// Controls that take text.
export const typedInSelector = 'textarea, [contenteditable]:not([contenteditable="false"]), '
    + 'input:not([type=checkbox], [type=radio], [type=range], [type=button], [type=submit], [type=reset], '
    + '[type=image], [type=file], [type=color])';

// A control that a script focuses shows a focus ring after a key but not after a click. Safari leaves focus where it
// was on a click, so its own rule would carry a text field's ring onto the button, and Firefox leaves the ring off
// when focus goes back after Escape. A field you type in always shows its ring, and a tooltip on it relies on that.
export function focusForLastInput(element) {
    element.focus(element.matches(typedInSelector) ? undefined : { focusVisible: !pointerLast });
}

// Whether focus is on the page, on the element or on something around it, such as an app shell's main area. A press
// that lands on no control puts it on one of those, and so does a press on most buttons in Safari.
export function focusIsAround(element) {
    const { activeElement, body } = element.ownerDocument;
    return !activeElement || activeElement === body || activeElement.contains(element);
}

// The control the pointer last pressed when focus fell to something around it (the page, or a dialog that took
// the focus instead); otherwise the focused element. The page is the document of whatever is asking.
export function focusOrigin(page = document) {
    const active = page.activeElement;
    return lastPressed?.isConnected && (!active || active.contains(lastPressed)) ? lastPressed : active;
}
