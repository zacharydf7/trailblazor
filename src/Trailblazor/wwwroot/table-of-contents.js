import { scrollIntoView } from './browser.js';
import { callDotNet } from './dotnet-call.js';
import { frames, viewOf as windowOf } from './pages.js';
import { keepHandle } from './handles.js';

const settleDelay = 150;

// Tells `events` which section is in view, by its id, as the page scrolls, and scrolls to a section smoothly when its
// link is followed, unless the user asks for less motion.
export function attachTableOfContents(root, events) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!root) {
        return null;
    }

    const links = () => [...root.querySelectorAll('a[data-target]')];

    // The nearest ancestor that scrolls the sections, or the page.
    const scrollerOf = element => {
        const page = element.ownerDocument;
        for (let parent = element.parentElement; parent && parent !== page.body; parent = parent.parentElement) {
            const overflow = getComputedStyle(parent).overflowY;
            if ((overflow === 'auto' || overflow === 'scroll') && parent.scrollHeight > parent.clientHeight) {
                return parent;
            }
        }

        return page.scrollingElement;
    };
    const viewOf = scroller => scroller === scroller.ownerDocument.scrollingElement
        ? { top: 0, bottom: windowOf(scroller).innerHeight }
        : scroller.getBoundingClientRect();

    // A section is in view once its start passes the top quarter of what scrolls it. At the top of the scroll, and
    // before any section has passed that line, the first section is in view if it shows. At the bottom, where the last
    // sections can't reach the line, the last section that shows is in view, or, when none shows, the last one past
    // the line.
    const inView = () => {
        const sections = links().map(link => link.ownerDocument.getElementById(link.dataset.target)).filter(Boolean);
        if (sections.length === 0) {
            return null;
        }

        const scroller = scrollerOf(sections[0]);
        const box = viewOf(scroller);
        const tops = sections.map(section => section.getBoundingClientRect().top);
        const shows = index => tops[index] >= box.top && tops[index] < box.bottom;
        if (scroller.scrollTop <= 0) {
            return shows(0) ? sections[0] : null;
        }

        const atEnd = scroller.scrollTop + scroller.clientHeight >= scroller.scrollHeight - 2;
        const line = box.top + (box.bottom - box.top) / 4;
        let index = atEnd ? tops.findLastIndex((_, at) => shows(at)) : -1;
        if (index < 0) {
            index = tops.findLastIndex(top => top <= line);
        }

        return index >= 0 ? sections[index] : shows(0) ? sections[0] : null;
    };

    // A followed link stays marked during and after its scroll, even where another section would win by position,
    // until its section's scroller scrolls again. Its own scroll settles once that scroller has been still for a moment,
    // and a user scroll that began before then has taken over if the section no longer shows.
    let followed = null;
    let settling = 0;
    const overlapsView = section => {
        const box = viewOf(scrollerOf(section));
        const { top, bottom } = section.getBoundingClientRect();
        return bottom > box.top && top < box.bottom;
    };
    const settle = () => {
        clearTimeout(settling);
        settling = setTimeout(() => {
            settling = 0;
            if (followed && !overlapsView(followed)) {
                followed = null;
                schedule();
            }
        }, settleDelay);
    };
    let reported;
    // Contents in a scrolling element of their own, such as a long list beside the page, keep the marked link in view,
    // with room for the link before or after it. They hold still while the mouse is over them or focus is in them, since
    // the user may be about to press a link. While they're hidden, as in a closed details element, they can't scroll.
    let missed = false;
    const reveal = () => {
        const link = links().find(link => link.dataset.target === reported);
        missed = link?.checkVisibility() === false;
        const list = link && !missed ? scrollerOf(link) : null;
        if (!list || list.contains(link.ownerDocument.getElementById(reported))
            || root.contains(root.ownerDocument.activeElement)
            || list.matches(':hover') && matchMedia('(hover: hover)').matches) {
            return;
        }

        const box = list.getBoundingClientRect();
        const { top, bottom, height } = link.getBoundingClientRect();
        if (top - height < box.top) {
            list.scrollTop -= box.top - top + height;
        } else if (bottom + height > box.bottom) {
            list.scrollTop += bottom - box.bottom + height;
        }
    };
    const update = () => {
        const section = (followed?.isConnected ? followed : inView()) ?? null;
        const id = section?.id ?? null;
        if (id !== reported) {
            reported = id;
            // Marking a link can change the list's layout, so it scrolls once the link is marked. The app's own handler
            // may still be running when the next section is reported, and only the last one counts.
            callDotNet(events, 'OnActive', id).then(() => id === reported && reveal());
        }
    };
    // Contents that only scroll back into view keep the place the user gave them.
    const shown = new IntersectionObserver(entries => entries.at(-1).isIntersecting && missed && reveal());
    shown.observe(root);
    const frame = frames(root, update);
    const schedule = () => frame.request();
    const onScroll = event => {
        const scroller = event.target.nodeType === Node.DOCUMENT_NODE ? event.target.scrollingElement : event.target;
        if (followed && scroller === scrollerOf(followed)) {
            if (settling) {
                settle();
            } else {
                followed = null;
            }
        }

        schedule();
    };

    // Focus moves to the section, so Tab goes on from there as it would after the browser's own jump.
    const onClick = event => {
        const link = event.target.closest('a[data-target]');
        const section = link ? link.ownerDocument.getElementById(link.dataset.target) : null;
        if (!section || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) {
            return;
        }

        event.preventDefault();
        // Replaced, not pushed: an entry Blazor's router didn't make would lack the state it reads on Back.
        history.replaceState(history.state, '', link.href);
        scrollIntoView(section, 'start', true);
        if (section.tabIndex < 0 && !section.hasAttribute('tabindex')) {
            section.tabIndex = -1;
        }

        section.focus({ preventScroll: true });
        followed = section;
        settle();
        schedule();
    };

    // Any scroll counts, since the sections may be in a scrolling panel rather than the page.
    document.addEventListener('scroll', onScroll, { capture: true, passive: true });
    window.addEventListener('resize', schedule);
    root.addEventListener('click', onClick);
    schedule();

    // Marks that the links track the scroll, which tests wait for.
    root.dataset.ready = '';
    return keepHandle(root, {
        dispose() {
            frame.cancel();
            shown.disconnect();
            clearTimeout(settling);
            document.removeEventListener('scroll', onScroll, { capture: true });
            window.removeEventListener('resize', schedule);
            root.removeEventListener('click', onClick);
        },
    });
}
