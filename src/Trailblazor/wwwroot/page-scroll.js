// Whether scrollbars here take up room at all. On a phone they don't, and a wide page makes the window report a width
// that has nothing to do with them.
function scrollbarsTakeRoom() {
    const probe = document.createElement('div');
    probe.style.cssText = 'position: absolute; overflow: scroll; visibility: hidden';
    document.documentElement.append(probe);
    const takeRoom = probe.offsetWidth > probe.clientWidth;
    probe.remove();
    return takeRoom;
}

const haveRoom = scrollbarsTakeRoom();

// The room the page's scrollbar takes at each edge of the window, which a fixed element doesn't reach into: the right,
// the left where Firefox draws it there, as on a right-to-left page, or both with a both-edges gutter.
function scrollbarRoom() {
    const probe = document.createElement('div');
    probe.style.cssText = 'position: fixed; inset: 0 0 auto; visibility: hidden';
    document.documentElement.append(probe);
    const { left, right } = probe.getBoundingClientRect();
    probe.remove();
    return { left, right: window.innerWidth - right };
}

// Stores what CSS needs to hold the page still when a modal or overlay locks it: the scrollbar's room at each edge, the
// root's own padding, and whether the body's overflow is the one that scrolls the window. A locked page has no
// scrollbar to measure, so what was measured before the lock stands.
export function measurePageScrollbar() {
    const root = document.documentElement;
    const style = getComputedStyle(root);
    if (style.getPropertyValue('--tb-scroll-lock-offset') === '') {
        const room = haveRoom && window.innerWidth > root.clientWidth ? scrollbarRoom() : { left: 0, right: 0 };
        for (const side of ['left', 'right']) {
            root.style.setProperty(`--_tb-page-scrollbar-${side}`, `${room[side]}px`);
            root.style.setProperty(`--_tb-page-padding-${side}`, style.getPropertyValue(`padding-${side}`));
        }

        const bodyScrolls = style.overflow === 'visible' && getComputedStyle(document.body).overflow !== 'visible';
        root.setAttribute('data-tb-page-scrolls', bodyScrolls ? 'body' : 'root');
    }
}

// A scrollbar coming or going changes the root's width. When a lock ends, the content box changes if the scrollbar
// stays gone and the border box if it comes back, so between them the page catches anything it skipped while locked.
new ResizeObserver(measurePageScrollbar).observe(document.documentElement);
new ResizeObserver(measurePageScrollbar).observe(document.documentElement, { box: 'border-box' });
// A direction change can move Firefox's scrollbar to the other side without changing the root's width, so the
// ResizeObserver misses it.
new MutationObserver(measurePageScrollbar).observe(document.documentElement, { attributeFilter: ['dir'] });
