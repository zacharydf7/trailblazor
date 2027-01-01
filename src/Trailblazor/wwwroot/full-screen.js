import { otherPages } from './pages.js';

// While an element fills the screen, browsers make the rest of its page inert: nobody can click a toast there, and
// screen readers don't hear a live region. So toasts and live regions go inside that element until it's done.

// The page's full-screen element, if what belongs at `place` has to go inside it; otherwise null. A modal dialog has
// toasts and live regions of its own, so the two have to be in the same modal dialog, or both outside one. An image, a
// video, a frame or an element with a shadow root may not show what is put inside it, so those give null too.
export function screenHolder(page, place) {
    const full = page.fullscreenElement;
    const modalOf = node => node.parentElement?.closest('dialog:is(:modal, [aria-modal="true"])') ?? null;
    return full && !full.contains(place) && modalOf(full) === modalOf(place) && !full.shadowRoot
        && !full.matches('img, video, canvas, iframe, object, embed') ? full : null;
}

// Moves the element into the holder or, without one, back to its own place. `home`, a comment node, marks that place
// while the element is away.
export function putIn(holder, element, home) {
    if (!holder) {
        home.replaceWith(element);
        return;
    }

    if (!home.isConnected) {
        element.before(home);
    }

    holder.append(element);
}

// The live regions inside an element that fills the screen, each with its home.
const away = new Map();
document.addEventListener('fullscreenchange', () => {
    const regions = [document, ...otherPages()]
        .flatMap(page => [...page.querySelectorAll('[data-part="announcer"]')]);
    for (const region of new Set([...away.keys(), ...regions])) {
        const home = away.get(region) ?? document.createComment('');
        const holder = screenHolder(region.ownerDocument, home.isConnected ? home : region);
        if (holder) {
            // A region that joins the page again loses what it's saying, so one that's already there stays.
            if (region.parentNode !== holder) {
                putIn(holder, region, home);
            }

            away.set(region, home);
        } else if (away.delete(region) && home.isConnected) {
            // A region with no parent was removed by Blazor itself, so it doesn't go back. One that left the page
            // along with the full-screen element still has its parent.
            if (region.parentNode) {
                putIn(null, region, home);
            } else {
                home.remove();
            }
        }
    }
});
