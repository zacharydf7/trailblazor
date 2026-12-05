import { createPointerDrag } from './pointer-drag.js';

// The slot along a time axis that a point falls in: time runs down the page in a scheduler's day columns and across
// in a timeline row. start is the pixel where slot 0 begins and size each slot's length, both along the axis.
export function slotAlong(point, start, size, axis = 'vertical') {
    return Math.floor(((axis === 'vertical' ? point.clientY : point.clientX) - start) / size);
}

// Drags bars along a time axis to move them, or from their end edge to resize them, in whole slots. It knows nothing
// of what the bars mean: at maps a point to a lane, such as a day's column, and a slot along the axis, or null off
// the track. onMove hears where the bar was grabbed and where the pointer is now, each a { lane, slot }, or null
// when it is off the track; onDrop hears the last of them when the bar is let go somewhere new.
export function createBarDrag(container, { itemSelector, resizeSelector, at, onStart, onMove, onDrop, onCancel }) {
    let press = null;
    let drag = null;

    // createPointerDrag starts a drag only after a press moves, so the press is kept to know where and how it began.
    const onPointerDown = event => {
        press = { x: event.clientX, y: event.clientY, resize: Boolean(event.target.closest?.(resizeSelector)) };
    };

    const pointerDrag = createPointerDrag(container, {
        itemSelector,
        onStart: item => {
            const grab = press && at({ clientX: press.x, clientY: press.y }, item);
            drag = grab ? { item, grab, here: grab, mode: press.resize ? 'resize' : 'move' } : null;
            if (drag) {
                onStart(drag.item, drag.mode);
            }
        },
        onMove: pointer => {
            if (!drag) {
                return;
            }

            const here = at(pointer, drag.item);
            const resized = drag.mode === 'resize' && here ? { lane: drag.grab.lane, slot: here.slot } : here;
            if (resized?.lane !== drag.here?.lane || resized?.slot !== drag.here?.slot) {
                drag.here = resized;
                onMove(drag.item, drag.mode, drag.grab, resized);
            }
        },
        onDrop: () => {
            const ended = drag;
            drag = null;
            if (ended?.here && (ended.here.lane !== ended.grab.lane || ended.here.slot !== ended.grab.slot)) {
                onDrop(ended.item, ended.mode, ended.grab, ended.here);
            } else if (ended) {
                onCancel(ended.item);
            }
        },
        onCancel: () => {
            const ended = drag;
            drag = null;
            if (ended) {
                onCancel(ended.item);
            }
        },
    });

    container.addEventListener('pointerdown', onPointerDown, { capture: true });
    return {
        cancel: () => pointerDrag.cancel(),
        dispose() {
            container.removeEventListener('pointerdown', onPointerDown, { capture: true });
            pointerDrag.dispose();
        },
    };
}
