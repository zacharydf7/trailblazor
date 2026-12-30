import { followFocus } from './focus-scope.js';
import { watchSizes } from './pages.js';

const boxes = '[data-scroll-name]';

const isBox = node => node.nodeType === Node.ELEMENT_NODE && node.matches(boxes);

// Makes each box named with data-scroll-name a stop for Tab while what it holds is wider than it is, so the arrow keys
// can scroll it, with that name for screen readers. .NET writes a message or a preview anew at each change of its text,
// so the box that takes another's place takes its focus and how far it was scrolled too.
export function keepScrollStops(root) {
    const scrolled = new WeakMap();
    const focus = followFocus(root);

    const sync = () => {
        for (const box of root.querySelectorAll(boxes)) {
            if (box.scrollWidth > box.clientWidth) {
                box.setAttribute('tabindex', '0');
                box.setAttribute('role', 'group');
                box.setAttribute('aria-label', box.dataset.scrollName);
            } else {
                box.removeAttribute('tabindex');
                box.removeAttribute('role');
                box.removeAttribute('aria-label');
            }
        }
    };
    const replace = (gone, box) => {
        const left = scrolled.get(gone) ?? 0;
        box.scrollLeft = left;
        // Another change can come before the browser's scroll event.
        scrolled.set(box, left);
        if (gone === focus.lost()) {
            focus.move(box);
        }
    };
    const content = new MutationObserver(records => {
        sync();
        const removals = records.filter(record => [...record.removedNodes].some(isBox));
        for (const place of new Set(removals.map(record => record.target))) {
            const changes = records.filter(record => record.target === place);
            const removed = changes.flatMap(change => [...change.removedNodes]).filter(isBox);
            const shown = changes.flatMap(change => [...change.addedNodes])
                .filter(node => node.isConnected && isBox(node));
            removed.slice(0, shown.length).forEach((gone, at) => replace(gone, shown[at]));
        }
    });

    const onScroll = event => scrolled.set(event.target, event.target.scrollLeft);
    const sizes = watchSizes(sync);
    sizes.observe(root);
    content.observe(root, { childList: true, subtree: true });
    root.addEventListener('scroll', onScroll, { capture: true, passive: true });
    return () => {
        sizes.disconnect();
        content.disconnect();
        root.removeEventListener('scroll', onScroll, { capture: true });
        focus.dispose();
    };
}
