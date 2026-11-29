// Whether focus is in the aside, or on the page's body, where it lands as the stylesheet hides the aside.
export function heldOrDroppedFocus(aside) {
    const page = aside.ownerDocument;
    return !page.activeElement || page.activeElement === page.body || aside.contains(page.activeElement);
}
