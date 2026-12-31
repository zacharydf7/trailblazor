// The nearest element, from this one up, that scrolls along the axis, or the page.
export function scrollParent(element, sideways = false) {
    const { body, documentElement, scrollingElement } = element.ownerDocument;
    for (let each = element; each; each = each.parentElement) {
        // The body's overflow scrolls the window rather than the body while the root's is visible.
        if (each === body && getComputedStyle(documentElement).overflow === 'visible') {
            break;
        }

        const { overflowX, overflowY } = getComputedStyle(each);
        const overflow = sideways ? overflowX : overflowY;
        const more = sideways ? each.scrollWidth > each.clientWidth : each.scrollHeight > each.clientHeight;
        if ((overflow === 'auto' || overflow === 'scroll') && more) {
            return each;
        }
    }

    return scrollingElement;
}
