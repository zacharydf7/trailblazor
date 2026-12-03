// Fonts and demos that change size above a linked section would move it, so the page holds the section where the link
// put it until the reader takes over. The layout imports this on every page.
let linked = null;
let linkedTop;
let linkedY;
let lastLink;
let lastTarget;

// Runs before the page paints, so a held section doesn't visibly move.
new ResizeObserver(() => holdLink()).observe(document.body);

// A page opened at a section, or a link to another section, holds that section. Ids repeat across pages, so the path
// counts too, but not the query, which a page can rewrite as the reader works.
export function holdLink() {
    const target = linkTarget();
    if (location.pathname + location.hash !== lastLink || target !== lastTarget) {
        lastLink = location.pathname + location.hash;
        lastTarget = linked = target;
    }

    if (linked) {
        linked.scrollIntoView({ behavior: 'instant' });
        linkedTop = linked.getBoundingClientRect().top;
        linkedY = scrollY;
    }
}

function linkTarget() {
    return location.hash.length > 1 ? document.getElementById(location.hash.slice(1)) : null;
}

function letGo() {
    linked = null;
    lastLink = location.pathname + location.hash;
    lastTarget = linkTarget();
}

// Acting on the page ends the hold, even before a link's smooth scroll has arrived.
['wheel', 'touchstart', 'keydown', 'pointerdown'].forEach(type =>
    addEventListener(type, letGo, { capture: true, passive: true }));

// A link to another section starts its hold where its scroll comes to rest, on a page with no demos too, so a later
// scrollbar drag lets it go rather than a resize pulling the reader back to it.
let resting;
addEventListener('scroll', () => {
    clearTimeout(resting);
    resting = setTimeout(holdLink, 150);
}, { passive: true });

// A scrollbar drag fires none of the events above. A size change can move the section without the reader, so the
// check waits for the hold to catch up, and only a page that has also scrolled lets go.
addEventListener('scroll', () => {
    if (linked) {
        setTimeout(() => {
            if (linked && Math.abs(linked.getBoundingClientRect().top - linkedTop) > 2) {
                Math.abs(scrollY - linkedY) > 2 ? letGo() : holdLink();
            }
        });
    }
}, { capture: true, passive: true });
