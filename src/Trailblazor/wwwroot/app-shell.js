// Whether focus is in the aside, or already dropped to the page's body as the stylesheet hid the aside.
export function heldOrDroppedFocus(aside) {
    const page = aside.ownerDocument;
    return !page.activeElement || page.activeElement === page.body || aside.contains(page.activeElement);
}
