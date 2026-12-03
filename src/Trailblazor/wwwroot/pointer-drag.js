import { viewOf } from './pages.js';

// Drags items with the pointer, a mouse, pen or finger, without the browser's own drag and drop and its ghost image.
// A mouse or pen starts a drag by moving a few pixels; a finger holds still for a moment first, so a swipe still
// scrolls. Escape cancels. The caller decides what the item is dragged over and what a drop does. A drag that drops
// nothing calls onCancel with `released: true` when it was let go without having moved, which is a slow tap, and with
// `released: false` when it was called off. An item a finger picks up sends a bubbling `tb-drag-pickup` event, which
// a context menu around it waits for.
const threshold = 4;
const holdForTouch = 300;
const edge = 32;
// Pixels per millisecond, so a higher refresh rate doesn't scroll faster.
const scrollSpeed = 0.4;
// The most time one step makes up for, so a stalled page doesn't leap past what the user was aiming for.
const longestStep = 50;

// The clicks that ended a drag, which never reach the app, so the script that times clicks can drop them.
export const swallowedClicks = new WeakSet();

export function createPointerDrag(container, { itemSelector, ignoreSelector = null, ownsPress = target => true,
    scrolls = true, scrollsSideways = () => false, scrollsDown = () => true, onStart, onMove, onDrop, onCancel }) {
    let pending = null;
    let drag = null;
    // Set when a drag ends, so the click that may follow doesn't also act on the row. That click comes before a timer
    // can run, so a timer clears the flag after a release, and a key or the next press clears it after a touch drag,
    // which sends no click.
    let justDragged = false;
    const settle = () => setTimeout(() => { justDragged = false; });
    // Asked for each time: the container can move to another window, with its own size, scrolling and frames.
    const view = () => viewOf(container);

    // The nearest ancestor that scrolls along the axis, or the page.
    const scrollParent = sideways => {
        for (let element = container; element; element = element.parentElement) {
            const { overflowX, overflowY } = getComputedStyle(element);
            const overflow = sideways ? overflowX : overflowY;
            const more = sideways
                ? element.scrollWidth > element.clientWidth : element.scrollHeight > element.clientHeight;
            if ((overflow === 'auto' || overflow === 'scroll') && more) {
                return element;
            }
        }

        return container.ownerDocument.scrollingElement;
    };

    const boxOf = scroller => scroller === container.ownerDocument.scrollingElement
        ? { top: 0, bottom: view().innerHeight, left: 0, right: view().innerWidth } : scroller.getBoundingClientRect();
    const towardEdge = (at, start, end) => at < start + edge ? -1 : at > end - edge ? 1 : 0;

    // A drag near an edge of what scrolls keeps it scrolling, and rows passing the pointer count as moves. Only items
    // laid out side by side scroll sideways: a grid row's handle can sit in a box's start edge without the user asking.
    // A row of tabs turns off scrolling up and down, since it can sit near the window's top or bottom.
    const scrollNearEdge = now => {
        const { scroller, sideways, pointer } = drag;
        const [box, across] = [boxOf(scroller), boxOf(sideways)];
        const before = [scroller.scrollTop, sideways.scrollLeft];
        const step = scrollSpeed * Math.min(Math.max(now - drag.scrolledAt, 0), longestStep);
        // Instant, since a page's smooth scrolling wouldn't have moved by the check below.
        if (scrollsDown()) {
            scroller.scrollBy({ top: towardEdge(pointer.clientY, box.top, box.bottom) * step, behavior: 'instant' });
        }

        if (scrollsSideways()) {
            const direction = towardEdge(pointer.clientX, across.left, across.right);
            sideways.scrollBy({ left: direction * step, behavior: 'instant' });
        }

        drag.scrolledAt = now;
        if (scroller.scrollTop !== before[0] || sideways.scrollLeft !== before[1]) {
            drag.moved = true;
            onMove(pointer);
        }

        drag.frame = view().requestAnimationFrame(scrollNearEdge);
    };

    const begin = () => {
        drag = pending;
        pending = null;
        clearTimeout(drag.timer);
        drag.pointer = { clientX: drag.x, clientY: drag.y };
        drag.scroller = scrollParent(false);
        drag.sideways = scrollParent(true);
        drag.scrolledAt = performance.now();
        // Items laid out in a row, such as headers, can sit at the top of what scrolls, where scrolling near the edge
        // would start without the user asking.
        if (scrolls) {
            drag.frame = view().requestAnimationFrame(scrollNearEdge);
        }

        if (drag.touch) {
            drag.item.dispatchEvent(new CustomEvent('tb-drag-pickup', { bubbles: true }));
        }

        onStart(drag.item);
    };

    const end = () => {
        if (pending) {
            clearTimeout(pending.timer);
        }

        if (drag) {
            view().cancelAnimationFrame(drag.frame);
        }

        pending = null;
        drag = null;
    };

    const onPointerDown = event => {
        justDragged = false;
        const item = event.target.closest?.(itemSelector);
        if (event.button !== 0 || !event.isPrimary || !item || !container.contains(item) || !ownsPress(event.target)
            || (ignoreSelector && event.target.closest(ignoreSelector))) {
            return;
        }

        pending = { item, pointerId: event.pointerId, x: event.clientX, y: event.clientY, touch: false, timer: 0 };
        if (event.pointerType === 'touch') {
            pending.touch = true;
            pending.timer = setTimeout(begin, holdForTouch);
        }
    };

    // Moves and the release are heard on the document, so a drag keeps going when the pointer leaves the container.
    const onPointerMove = event => {
        if (pending && event.pointerId === pending.pointerId) {
            const moved = Math.hypot(event.clientX - pending.x, event.clientY - pending.y) >= threshold;
            if (moved && pending.touch) {
                end();
            } else if (moved) {
                begin();
            }
        }

        if (drag && event.pointerId === drag.pointerId) {
            // A finger that rests in place drifts a little, which isn't yet a move.
            drag.moved ||= Math.hypot(event.clientX - drag.x, event.clientY - drag.y) >= threshold;
            drag.pointer = event;
            // What scrolls can change as rows arrive during the drag.
            drag.scroller = scrollParent(false);
            drag.sideways = scrollParent(true);
            if (drag.moved) {
                onMove(event);
            }
        }
    };

    const onPointerUp = event => {
        if (drag && event.pointerId === drag.pointerId) {
            // A finger that held still and then lifted has only tapped slowly: nothing drops, and its click goes on
            // to the item. A drag has moved once the pointer has, or once the list has scrolled under it.
            const moved = Boolean(drag.moved);
            end();
            justDragged = moved;
            settle();
            if (moved) {
                onDrop();
            } else {
                onCancel({ released: true });
            }
        } else {
            end();
            // The release after a drag Escape canceled sends its click now.
            if (justDragged) {
                settle();
            }
        }
    };

    const cancel = () => {
        const wasDragging = drag;
        end();
        if (wasDragging) {
            justDragged = true;
            onCancel({ released: false });
        }
    };

    const onClick = event => {
        if (justDragged) {
            justDragged = false;
            swallowedClicks.add(event);
            event.stopPropagation();
        }
    };

    const onKeyDown = event => {
        justDragged = false;
        if (drag && event.key === 'Escape') {
            event.preventDefault();
            event.stopPropagation();
            cancel();
        }
    };

    // Text or a link in a row would otherwise start the browser's own drag, which ends this one.
    const onDragStart = event => {
        if (pending || drag) {
            event.preventDefault();
        }
    };

    // A finger that started a drag mustn't scroll the page as it moves.
    const onTouchMove = event => {
        if (drag) {
            event.preventDefault();
        }
    };

    container.addEventListener('pointerdown', onPointerDown);
    container.addEventListener('click', onClick, { capture: true });
    container.addEventListener('dragstart', onDragStart);
    container.addEventListener('touchmove', onTouchMove, { passive: false });
    document.addEventListener('pointermove', onPointerMove);
    document.addEventListener('pointerup', onPointerUp);
    document.addEventListener('pointercancel', cancel);
    document.addEventListener('keydown', onKeyDown, { capture: true });
    // A release in another window never arrives, and the list would otherwise scroll on by itself.
    window.addEventListener('blur', cancel);
    return {
        // Ends a drag without a drop, as when something else takes over the press that started it.
        cancel,
        dispose() {
            end();
            container.removeEventListener('pointerdown', onPointerDown);
            container.removeEventListener('click', onClick, { capture: true });
            container.removeEventListener('dragstart', onDragStart);
            container.removeEventListener('touchmove', onTouchMove, { passive: false });
            document.removeEventListener('pointermove', onPointerMove);
            document.removeEventListener('pointerup', onPointerUp);
            document.removeEventListener('pointercancel', cancel);
            document.removeEventListener('keydown', onKeyDown, { capture: true });
            window.removeEventListener('blur', cancel);
        },
    };
}
