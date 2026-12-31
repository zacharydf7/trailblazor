import { keepHandle } from './handles.js';

const oppositeSides = { top: 'bottom', bottom: 'top', left: 'right', right: 'left' };
const viewportPadding = 8;

// Popups wrapped to fit, which go back to their natural size before each placement measures it.
const wrapped = new WeakSet();

export function createAnchoredPosition(floating, anchor, options) {
    // The names match the C# enums; any other spelling would silently fall back to the end side.
    if (!['Top', 'Bottom', 'Start', 'End'].includes(options.side)
        || !['Start', 'Center', 'End'].includes(options.align)) {
        throw new Error(`Unknown placement: side ${options.side}, align ${options.align}.`);
    }

    // Fixed coordinates are viewport-relative only in the top layer or without transformed ancestors.
    floating.style.position = 'fixed';
    floating.style.inset = 'auto';
    floating.style.margin = '0';
    // CSS that has to span the gap, such as a tooltip's hover bridge, reads its size from here.
    floating.style.setProperty('--_tb-anchored-offset', `${options.offset}px`);

    // CSS that keeps a popup as wide as its anchor, such as a select's list, reads the live width from here.
    const update = () => {
        floating.style.setProperty('--_tb-anchor-width', `${anchor.offsetWidth}px`);
        position(floating, anchor, options);
    };
    update();

    // The anchor's own window, which isn't the page's while the anchor shows in a browser window of its own. A resize
    // observer made in another window never hears of the anchor.
    const view = anchor.ownerDocument.defaultView;
    // A new anchor width resizes the popup, which inside the observer's own callback is reported as a loop error.
    const resizeObserver = new view.ResizeObserver(() => floating.style.getPropertyValue('--_tb-anchor-width')
        === `${anchor.offsetWidth}px` ? update() : view.requestAnimationFrame(update));
    resizeObserver.observe(anchor);
    resizeObserver.observe(floating);
    // A popup that scrolls its own content stays where it is.
    const onScroll = event => floating.contains(event.target) || update();
    view.addEventListener('scroll', onScroll, { capture: true, passive: true });
    view.addEventListener('resize', update, { passive: true });

    return keepHandle(floating, {
        dispose() {
            resizeObserver.disconnect();
            view.removeEventListener('scroll', onScroll, { capture: true });
            view.removeEventListener('resize', update);
        },
    });
}

// options.box, when given, returns the rectangle to place against instead of the anchor's own, such as a text
// selection's inside the anchor; the anchor still sets the window, the direction and the size changes to follow.
function position(floating, anchor, options) {
    const anchorRect = options.box?.() ?? anchor.getBoundingClientRect();
    // The popup is measured at its natural size, so a cap from the last placement doesn't decide this one. Uncapped,
    // a scrolled popup, a list in it or the body that scrolls its content would lose its place, so each place is put
    // back once the new cap is on.
    const scrollers = [floating, ...floating.querySelectorAll('[role="listbox"], [data-part="body"]')];
    const scrolled = scrollers.map(scroller => scroller.scrollTop);
    floating.style.removeProperty('--_tb-available-block-size');
    if (wrapped.delete(floating)) {
        floating.style.removeProperty('width');
        floating.style.removeProperty('box-sizing');
    }

    const natural = { width: floating.offsetWidth, height: floating.offsetHeight };
    const page = anchor.ownerDocument.documentElement;
    const viewport = { width: page.clientWidth, height: page.clientHeight };
    const rtl = getComputedStyle(anchor).direction === 'rtl';

    // The preferred side if the popup fits there, else the opposite one if it fits, else whichever has more room.
    let side = toPhysicalSide(options.side, rtl);
    const fits = candidate => room(candidate, anchorRect, options.offset, viewport) >= mainLength(candidate, natural);
    if (!fits(side) && (fits(oppositeSides[side]) || room(oppositeSides[side], anchorRect, options.offset, viewport)
        > room(side, anchorRect, options.offset, viewport))) {
        side = oppositeSides[side];
    }

    // CSS caps a popup that still doesn't fit at the room it has, so its content scrolls instead of leaving the screen.
    const blockRoom = side === 'top' || side === 'bottom'
        ? room(side, anchorRect, options.offset, viewport) : viewport.height - 2 * viewportPadding;
    floating.style.setProperty('--_tb-available-block-size', `${Math.max(blockRoom, 0)}px`);
    if (side === 'left' || side === 'right') {
        wrapToRoom(floating, natural.width, room(side, anchorRect, options.offset, viewport));
    }

    scrollers.forEach((scroller, index) => scroller.scrollTop = scrolled[index]);
    const size = { width: floating.offsetWidth, height: floating.offsetHeight };
    const point = place(side, options.align, anchorRect, size, options.offset, rtl);

    // An anchor that runs past a box clipping it sideways, such as a scrolled row, keeps the popup inside that box.
    if (options.within) {
        const box = options.within.getBoundingClientRect();
        point.x = Math.min(Math.max(point.x, box.left), Math.max(box.left, box.right - size.width));
    }

    // Content too wide for the room on either side of its anchor stays on screen and overlaps the anchor.
    point.x = Math.max(viewportPadding, Math.min(point.x, viewport.width - size.width - viewportPadding));
    if (side === 'left' || side === 'right') {
        point.y = Math.max(viewportPadding, Math.min(point.y, viewport.height - size.height - viewportPadding));
    }

    floating.toggleAttribute('data-overlaps-anchor', (side === 'left' || side === 'right')
        && point.x < anchorRect.right && point.x + size.width > anchorRect.left);

    floating.style.left = `${point.x}px`;
    floating.style.top = `${point.y}px`;
    floating.dataset.side = toLogicalSide(side, rtl);
    // How far along its edge the anchor's middle falls, so an arrow can point at it after the popup shifts to fit.
    const center = side === 'top' || side === 'bottom'
        ? anchorRect.left + anchorRect.width / 2 - point.x
        : anchorRect.top + anchorRect.height / 2 - point.y;
    floating.style.setProperty('--_tb-anchor-center', `${center}px`);
}

// A popup beside its anchor that's too wide for the room there wraps to fit, as far as its content lets it.
function wrapToRoom(floating, natural, available) {
    if (natural > available) {
        wrapped.add(floating);
        floating.style.boxSizing = 'border-box';
        floating.style.width = 'min-content';
        floating.style.width = `${Math.max(floating.offsetWidth, available)}px`;
    }
}

function place(side, align, anchorRect, size, offset, rtl) {
    if (side === 'top' || side === 'bottom') {
        const x = alignOnAxis(align, anchorRect.left, anchorRect.width, size.width, rtl);
        return { x, y: side === 'top' ? anchorRect.top - offset - size.height : anchorRect.bottom + offset };
    }

    const y = alignOnAxis(align, anchorRect.top, anchorRect.height, size.height, false);
    return { x: side === 'left' ? anchorRect.left - offset - size.width : anchorRect.right + offset, y };
}

function alignOnAxis(align, anchorStart, anchorLength, length, reversed) {
    if (align === 'Center') {
        return anchorStart + (anchorLength - length) / 2;
    }

    const alignToStartEdge = (align === 'Start') !== reversed;
    return alignToStartEdge ? anchorStart : anchorStart + anchorLength - length;
}

// The space between the anchor's side and the viewport's edge, past the offset and the padding.
function room(side, anchorRect, offset, viewport) {
    switch (side) {
        case 'top':
            return anchorRect.top - offset - viewportPadding;
        case 'bottom':
            return viewport.height - anchorRect.bottom - offset - viewportPadding;
        case 'left':
            return anchorRect.left - offset - viewportPadding;
        default:
            return viewport.width - anchorRect.right - offset - viewportPadding;
    }
}

function mainLength(side, size) {
    return side === 'top' || side === 'bottom' ? size.height : size.width;
}

function toPhysicalSide(side, rtl) {
    switch (side) {
        case 'Top':
            return 'top';
        case 'Bottom':
            return 'bottom';
        case 'Start':
            return rtl ? 'right' : 'left';
        default:
            return rtl ? 'left' : 'right';
    }
}

function toLogicalSide(side, rtl) {
    if (side === 'left') {
        return rtl ? 'end' : 'start';
    }

    if (side === 'right') {
        return rtl ? 'start' : 'end';
    }

    return side;
}
