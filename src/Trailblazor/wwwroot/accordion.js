import { onEachPage, viewOf } from './pages.js';
import { keepHandle } from './handles.js';
import { scrollParent } from './scroll-parent.js';

// Focus inside a panel that turns inert would fall to the page, so it moves to the panel's header instead, and from a
// TbCollapse to the control whose aria-controls names it. An item or a collapse marked opening or closing is marked
// open or closed once it stops moving. The JS initializer imports this at startup, since an item on its own, or a
// collapse, has no accordion to load it.
const onChanges = records => {
    for (const { target, attributeName } of records) {
        if (attributeName === 'inert' && target.inert && target.matches('.tb-accordion__panel, .tb-collapse')
            && target.contains(target.ownerDocument.activeElement)) {
            controlOf(target)?.focus();
        } else if (attributeName === 'data-state' && target.matches('.tb-accordion__item, .tb-collapse')) {
            // Asked first, since an item that doesn't slide settles at once.
            const movesPressed = pressed?.closes(target);
            const settled = settleLater(target);
            if (movesPressed) {
                holdPressed(target, settled);
            }
        }
    }
};
onEachPage(page => new MutationObserver(onChanges)
    .observe(page.documentElement, { attributeFilter: ['inert', 'data-state'], subtree: true }));

const controlOf = region => region.matches('.tb-accordion__panel')
    ? region.ownerDocument.getElementById(region.getAttribute('aria-labelledby'))
    : region.id ? region.ownerDocument.querySelector(`[aria-controls~="${CSS.escape(region.id)}"]`) : null;

const moving = item => item.dataset.state === 'opening' || item.dataset.state === 'closing';
const settle = item => {
    if (moving(item)) {
        item.dataset.state = item.matches('.tb-accordion__item--expanded, .tb-collapse--expanded') ? 'open' : 'closed';
    }
};
// The panel's transitions end the move. With none, as under reduced motion, it's over at once; a hidden tab may hold
// them back, so the wait has a limit. Only an item's latest move settles it, since a reversed one starts its own wait.
const latestMoves = new WeakMap();
const settleLater = item => {
    const move = {};
    latestMoves.set(item, move);
    const region = item.matches('.tb-collapse') ? item : item.querySelector(':scope > .tb-accordion__panel');
    const transitions = region.getAnimations();
    if (!moving(item) || transitions.length === 0) {
        settle(item);
        return Promise.resolve();
    }

    const longest = Math.max(...transitions.map(transition => transition.effect.getComputedTiming().endTime));
    return Promise.race([Promise.allSettled(transitions.map(transition => transition.finished)),
        new Promise(resolve => setTimeout(resolve, longest + 100))])
        .then(() => latestMoves.get(item) === move && settle(item));
};

// The accordion or item whose panel holds this item; only an accordion's own items close one another.
const ownerOf = item => item.parentElement.closest('.tb-accordion, .tb-accordion__item');

// Opening an item closes the open one, and when that is above, the header the user pressed would move up with it, often
// off the screen. The browser's own scroll anchoring doesn't settle this: it holds on to whatever is first in view, and
// Safari has it only from version 27. So what the header scrolls with scrolls by as much as it moves among the items.
let pressed = null;
let endHold = null;
document.addEventListener('click', event => {
    const header = /** @type {Element} */ (event.target).closest?.('.tb-accordion__trigger[aria-expanded="false"]');
    const item = header?.closest('.tb-accordion__item');
    const accordion = item && ownerOf(item);
    if (!accordion?.matches('.tb-accordion:not([data-multiple])')) {
        pressed = null;
        return;
    }

    // The accordion may have a scrollbar of its own.
    const place = () => header.getBoundingClientRect().top - accordion.getBoundingClientRect().top
        + accordion.scrollTop;
    const closes = other => other !== item && other.dataset.state === 'closing' && accordion.contains(other)
        && ownerOf(other) === accordion;
    // Found before the item closes, which may leave its box nothing to scroll.
    const scroller = scrollParent(accordion);
    pressed = { header, closes, scroller, place, from: place(), at: scroller.scrollTop };
}, true);
function holdPressed(closing, settled) {
    endHold?.();
    const { header, scroller, place } = pressed;
    // An item that slides hasn't moved yet, but the page may have since the press.
    const { from, at } = moving(closing) ? { from: place(), at: scroller.scrollTop } : pressed;
    pressed = null;
    const { overflowAnchor } = scroller.style;
    scroller.style.overflowAnchor = 'none';
    // A phone's page keeps the clientHeight it has beside the address bar, even while the bar is hidden.
    const height = () => scroller === scroller.ownerDocument.scrollingElement
        ? Math.max(scroller.clientHeight, viewOf(scroller).innerHeight) : scroller.clientHeight;
    let last = at;
    let scrolled = 0;
    const follow = () => {
        // The header may be removed or hidden while the item slides.
        if (header.getClientRects().length === 0) {
            return;
        }

        const { top } = header.getBoundingClientRect();
        const before = scroller.scrollTop;
        // When the content gets too short for its place, the browser scrolls it back to the new end itself.
        if (before < last && scroller.scrollHeight - height() - before < 1) {
            scrolled += before - last;
        }

        scroller.scrollBy({ top: place() - from - scrolled, behavior: 'instant' });
        last = scroller.scrollTop;
        scrolled += last - before;
        // A header in a drawer or a sticky sidebar doesn't move with the page behind it, so the page goes back.
        if (last !== before && header.getBoundingClientRect().top === top) {
            scroller.scrollTo({ top: before, behavior: 'instant' });
            stop();
        }
    };
    const observer = new (viewOf(closing).ResizeObserver)(follow);
    const stop = () => {
        endHold = null;
        observer.disconnect();
        scroller.style.overflowAnchor = overflowAnchor;
    };
    const end = () => {
        if (endHold === end) {
            follow();
            stop();
        }
    };
    endHold = end;
    observer.observe(closing);
    follow();
    settled.then(end);
}

// Until the page is interactive, a header opens and closes its item here, and find-in-page opens the item whose panel
// holds a match. Blazor renders an interactive header with data-ready and handles it from then on.
document.addEventListener('click', event => {
    const trigger = /** @type {Element} */ (event.target)
        .closest?.('.tb-accordion__trigger:not([data-ready], :disabled)');
    if (trigger) {
        expand(trigger, trigger.getAttribute('aria-expanded') !== 'true');
    }
});
document.addEventListener('beforematch', event => {
    const panel = /** @type {Element} */ (event.target);
    if (panel.matches('.tb-accordion__panel')) {
        expand(panel.ownerDocument.getElementById(panel.getAttribute('aria-labelledby')), true);
    }
}, true);
// The browser may show a match before this script runs, so an item whose panel it showed opens now.
const closedTriggers = '.tb-accordion__trigger:not([data-ready], :disabled)[aria-expanded="false"]';
for (const trigger of document.querySelectorAll(closedTriggers)) {
    if (document.getElementById(trigger.getAttribute('aria-controls'))?.hidden === false) {
        expand(trigger, true);
    }
}

function expand(trigger, open) {
    const item = trigger.closest('.tb-accordion__item');
    const owner = ownerOf(item);
    if (open && owner?.matches('.tb-accordion:not([data-multiple])')) {
        for (const other of owner.querySelectorAll('.tb-accordion__trigger[aria-expanded="true"]')) {
            if (ownerOf(other.closest('.tb-accordion__item')) === owner) {
                expand(other, false);
            }
        }
    }

    item.classList.toggle('tb-accordion__item--expanded', open);
    item.dataset.state = open ? 'opening' : 'closing';
    trigger.setAttribute('aria-expanded', open);
    const panel = trigger.ownerDocument.getElementById(trigger.getAttribute('aria-controls'));
    if (open) {
        panel.removeAttribute('hidden');
    } else if (trigger.disabled) {
        // Like the server's markup, a disabled item's closed panel is inert, so find skips it.
        panel.inert = true;
    } else {
        panel.setAttribute('hidden', 'until-found');
    }
}

// Up and Down move between the accordion's own headers, wrapping at the ends, and Home and End go to the first and
// last; each header stays in the tab order, as the WAI-ARIA accordion pattern keeps it.
export function attachAccordion(accordion) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!accordion) {
        return null;
    }

    // Only header buttons count, not a menu's trigger in a panel, and an item in a panel isn't this accordion's.
    const ownHeader = element => element.matches('.tb-accordion__trigger')
        && ownerOf(element.closest('.tb-accordion__item')) === accordion;
    const headers = () => [...accordion.querySelectorAll('.tb-accordion__trigger')]
        .filter(header => ownHeader(header) && !header.disabled);

    const onKeyDown = event => {
        const header = event.target;
        if (!ownHeader(header) || event.altKey || event.ctrlKey || event.metaKey) {
            return;
        }

        const list = headers();
        const index = list.indexOf(header);
        const next = {
            ArrowDown: list[(index + 1) % list.length],
            ArrowUp: list[(index - 1 + list.length) % list.length],
            Home: list[0],
            End: list.at(-1),
        }[event.key];
        if (next) {
            event.preventDefault();
            next.focus();
        }
    };

    accordion.addEventListener('keydown', onKeyDown);
    accordion.dataset.ready = '';
    return keepHandle(accordion, {
        dispose() {
            accordion.removeEventListener('keydown', onKeyDown);
        },
    });
}
