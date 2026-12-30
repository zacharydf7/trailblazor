import { callDotNet } from './dotnet-call.js';
import { createBarDrag, slotAlong } from './bar-drag.js';
import { createReasons } from './move-group.js';

const dayMs = 24 * 60 * 60 * 1000;
const toDate = iso => new Date(`${iso}T00:00:00Z`);
const addDays = (iso, days) => new Date(+toDate(iso) + days * dayMs).toISOString().slice(0, 10);
const daysBetween = (from, to) => Math.round((toDate(to).getTime() - toDate(from).getTime()) / dayMs);

// The first and last slot the grid shows in a day: the day's own, unless DayStart or DayEnd leaves hours out.
export const shownSlots = grid => ({ first: Number(grid.dataset.firstSlot ?? 0),
    last: Number(grid.dataset.lastSlot ?? grid.dataset.slots - 1) });

// Moves and resizes a scheduler's events by pointer and with the keyboard pick-up. The server writes each movable
// event's key, the date and slot it starts in and how many slots it covers, and each slot's time; this works only in
// dates, slot numbers and resources' places. .NET turns them into times, asks the app's CanMove and raises OnMove, so
// no time math or formatting happens here. The day columns run time down the page, and the timeline across it, each
// with its own geometry; a lane is a column there and a resource's row here.
export function attachMoves(grid, events, timeline) {
    const root = /** @type {HTMLElement} */ (grid.closest('.tb-scheduler'));
    const reasons = createReasons();
    const isMonth = () => grid.dataset.month !== undefined;
    const slots = () => Number(grid.dataset.slots);
    // The columns' headers, a day's or, with resource columns, a resource's within a day.
    /** @returns {HTMLElement[]} */
    const columns = () => [...grid.querySelectorAll('[role="columnheader"][data-date]')];
    /** @returns {HTMLElement[]} */
    const days = () => [...grid.querySelectorAll('[data-part="day"]')];
    /** @returns {HTMLElement[]} */
    const piecesOf = key => [...grid.querySelectorAll(`[data-part="event"][data-key="${CSS.escape(key)}"]`)];
    const cellOf = button => /** @type {HTMLElement} */ (button.closest('[role="gridcell"]'));
    const timed = button => Number(button.dataset.startSlot) >= 0 && !isMonth();
    // The slot rows share one height, so the first one's box places every slot.
    const firstSlot = () => /** @type {HTMLElement | null} */ (grid.querySelector('[data-part="slot"]'));
    const withinShown = slot => {
        const { first, last } = shownSlots(grid);
        return Math.min(Math.max(slot, first), last);
    };

    // The lane a point is over: a day's column, or in the month view a day, the nearest one when it's past them all.
    const laneAt = point => {
        if (isMonth()) {
            const boxes = days().map(day => day.getBoundingClientRect());
            const inside = boxes.findIndex(box => point.clientX >= box.left && point.clientX < box.right
                && point.clientY >= box.top && point.clientY < box.bottom);
            return inside >= 0 ? inside : null;
        }

        const boxes = columns().map(column => column.getBoundingClientRect());
        const inside = boxes.findIndex(box => point.clientX >= box.left && point.clientX < box.right);
        if (inside >= 0) {
            return inside;
        }

        return boxes.length === 0 ? null : point.clientX < boxes[0].left === (getComputedStyle(grid).direction !== 'rtl')
            ? 0 : boxes.length - 1;
    };

    // Where a point is on the track: its lane and, for a timed event, the slot along the day, kept within the hours
    // shown.
    const at = (point, button) => {
        const lane = laneAt(point);
        if (lane === null) {
            return null;
        }

        const first = firstSlot();
        if (!timed(button) || !first) {
            return { lane, slot: 0 };
        }

        const box = first.getBoundingClientRect();
        return { lane, slot: withinShown(shownSlots(grid).first + slotAlong(point, box.top, box.height)) };
    };

    const laneDate = lane => (isMonth() ? days()[lane] : columns()[lane])?.dataset.date;
    // The place among the resources of a resource's column, or -1 to keep the event's resource.
    const laneResource = lane => Number(isMonth() ? -1 : columns()[lane]?.dataset.resource ?? -1);

    // How many slots a move goes along the day. When the first hours are left out, the event's start stops at the first
    // slot shown, even when the pointer holds the event further down.
    const stepsOf = (piece, grab, here) => {
        const steps = here.slot - grab.slot;
        const { first } = shownSlots(grid);
        return first > 0 && timed(piece) ? Math.max(steps, first - Number(piece.dataset.startSlot)) : steps;
    };

    // Where the event would go: the date and slot it starts in, how many slots its end moves, and its resource.
    const targetOf = (button, mode, grab, here) => {
        if (mode === 'resize') {
            const length = Number(button.dataset.length);
            return { date: button.dataset.start, slot: Number(button.dataset.startSlot),
                grow: Math.max(here.slot - grab.slot, 1 - length), resource: -1 };
        }

        const start = Number(button.dataset.startSlot);
        return {
            date: addDays(button.dataset.start, daysBetween(laneDate(grab.lane), laneDate(here.lane))),
            slot: start < 0 || isMonth() ? start : start + stepsOf(button, grab, here),
            grow: 0,
            resource: laneResource(here.lane),
        };
    };

    // How far the event's pieces shift on screen to show where it would go.
    const shiftOf = (grab, here, piece) => {
        const lanes = isMonth() ? days() : columns();
        const [from, to] = [lanes[grab.lane]?.getBoundingClientRect(), lanes[here.lane]?.getBoundingClientRect()];
        const height = firstSlot()?.getBoundingClientRect().height ?? 0;
        return {
            x: from && to ? to.left - from.left : 0,
            y: isMonth() ? (from && to ? to.top - from.top : 0) : stepsOf(piece, grab, here) * height,
        };
    };

    // The time a slot starts at, as its row's header writes it, for the label beside the event as it moves. The slot
    // after the last one shown has no row, so the grid carries its time. Any other slot left out has no label.
    const slotTime = slot => grid.querySelector(`[role="row"][data-row-slot="${(slot % slots() + slots()) % slots()}"]`
        + ' [role="rowheader"]')?.textContent?.trim()
        ?? (slot === shownSlots(grid).last + 1 ? grid.dataset.endTime : '');

    const laneOf = button => {
        const cell = cellOf(button);
        return (isMonth() ? days() : columns()).findIndex(lane => lane.dataset.date === cell?.dataset.date
            && lane.dataset.resource === cell?.dataset.resource);
    };

    // Up and Down move a picked-up event a slot, or in the month view a week, and Left and Right a column; Shift with
    // Up or Down moves its end.
    const stepInColumns = (key, shiftKey, picked) => {
        const { here } = picked;
        const lanes = (isMonth() ? days() : columns()).length;
        const resizing = shiftKey && (key === 'ArrowUp' || key === 'ArrowDown');
        if (resizing && picked.button.dataset.resizable !== undefined) {
            const length = Number(picked.button.dataset.length);
            picked.grow = Math.max(picked.grow + (key === 'ArrowUp' ? -1 : 1), 1 - length);
        } else if (key === 'ArrowUp' || key === 'ArrowDown') {
            const sign = key === 'ArrowUp' ? -1 : 1;
            if (isMonth()) {
                here.lane = Math.min(Math.max(here.lane + 7 * sign, 0), lanes - 1);
            } else if (timed(picked.button)) {
                here.slot = withinShown(here.slot + sign);
            }
        } else if (key === 'ArrowLeft' || key === 'ArrowRight') {
            here.lane = Math.min(Math.max(here.lane + (key === 'ArrowLeft' ? -1 : 1), 0), lanes - 1);
        } else {
            return false;
        }

        return true;
    };

    const inColumns = {
        at,
        grown: (button, target, steps) => ({ ...target, grow: steps }),
        grabOf: button => ({ lane: laneOf(button), slot: timed(button) ? Number(cellOf(button).dataset.slot) : 0 }),
        targetOf,
        shiftOf,
        growSize: () => firstSlot()?.getBoundingClientRect().height ?? 0,
        dropTime: (button, mode, target) => (mode === 'resize'
            ? slotTime(Number(button.dataset.endSlot) + target.grow) : slotTime(target.slot)),
        step: stepInColumns,
    };
    const geometry = () => (timeline.isOn() ? timeline.geometry : inColumns);

    const show = (key, mode, grab, here, target) => {
        const shape = geometry();
        const shift = mode === 'resize' ? { x: 0, y: 0 } : shape.shiftOf(grab, here, piecesOf(key)[0]);
        const size = shape.growSize();
        piecesOf(key).forEach(piece => {
            piece.dataset.moving = '';
            piece.style.translate = `${shift.x}px ${shift.y}px`;
            piece.style.setProperty('--_tb-grow', `${(target.columns ?? target.grow) * size}px`);
            delete piece.dataset.dropRefused;
        });
        const first = piecesOf(key)[0];
        if (first && Number(first.dataset.startSlot) >= 0 && !isMonth()) {
            first.dataset.dropTime = shape.dropTime(first, mode, target);
        }

        reasons.hide(root);
    };

    const clear = key => {
        piecesOf(key).forEach(piece => {
            delete piece.dataset.moving;
            delete piece.dataset.picked;
            delete piece.dataset.dropTime;
            delete piece.dataset.dropRefused;
            piece.style.removeProperty('translate');
            piece.style.removeProperty('--_tb-grow');
        });
        reasons.hide(root);
    };

    const refuse = (key, reason) => {
        const pieces = piecesOf(key);
        pieces.forEach(piece => {
            piece.dataset.dropRefused = '';
        });
        if (pieces[0] && reason) {
            reasons.show(root, pieces[0], reason);
        }
    };

    // A drop keeps the event where it was dropped until the render that answers it arrives, so a slow circuit doesn't
    // snap it back first. The root counts the moves .NET has answered.
    /** @type {{ key: string, commits: string | undefined } | null} */
    let settling = null;

    // The event a keyboard drop moved, focused again once the drop is answered and the event has rendered, which with
    // an app that saves the move later can come after the answer. An app that replaces the event with a new object
    // gives it a new key, so then it's the event with the same text on the day it moved to.
    /** @type {{ key: string, text: string | undefined, date: string } | null} */
    let refocus = null;
    const movedPiece = () => piecesOf(refocus.key).find(each => each.dataset.copy === undefined)
        ?? [...grid.querySelectorAll('[data-part="event"][data-movable]')].find(each => each.dataset.copy === undefined
            && each.dataset.text === refocus.text && each.dataset.start === refocus.date);
    const focusMoved = () => {
        const piece = refocus && settling === null ? movedPiece() : undefined;
        if (piece) {
            refocus = null;
            if (timeline.isOn()) {
                const { row, slot } = timeline.placeOf(cellOf(piece));
                timeline.reveal(row, slot);
            }

            if (grid.ownerDocument.activeElement !== piece) {
                piece.focus();
            }

            if (piece.dataset.held !== undefined) {
                heldFocus = piece.dataset.key ?? null;
            }
        }
    };

    // An event .NET still holds after a put-back or a keyboard drop can be drawn in another cell once it lets go, which
    // builds its button again, so that button is focused once the event is no longer marked held.
    /** @type {string | null} */
    let heldFocus = null;
    const focusLetGo = () => {
        if (heldFocus === null || piecesOf(heldFocus).some(each => each.dataset.held !== undefined)) {
            return;
        }

        const piece = piecesOf(heldFocus).find(each => each.dataset.copy === undefined);
        heldFocus = null;
        if (piece && grid.ownerDocument.activeElement !== piece) {
            piece.focus();
        }
    };

    const settled = new MutationObserver(() => {
        if (settling && root.dataset.commits !== settling.commits) {
            clear(settling.key);
            settling = null;
            focusMoved();
        }
    });
    settled.observe(root, { attributes: true, attributeFilter: ['data-commits'] });
    const renders = new MutationObserver(() => {
        focusMoved();
        focusLetGo();
    });
    renders.observe(grid, { subtree: true, childList: true, attributes: true,
        attributeFilter: ['data-key', 'data-held'] });
    // Focus the user moves elsewhere meanwhile isn't taken back when the event is drawn later.
    const onFocusIn = () => {
        if (settling === null) {
            refocus = null;
            heldFocus = null;
        }
    };
    grid.ownerDocument.addEventListener('focusin', onFocusIn);

    // Puts an event back. In the timeline .NET keeps one put back with its button focused drawn until the view reaches
    // it, so the view scrolls there; one put back as focus leaves it is let go first, so the view stays.
    const sendPutBack = (key, place) => {
        if (timeline.isOn() && place) {
            heldFocus = key;
            timeline.reveal(place.lane, place.slot);
        } else if (timeline.isOn()) {
            callDotNet(events, 'OnHold', key, false);
        }

        callDotNet(events, 'OnPutBack', key);
    };

    // One drop waits for its answer at a time, so a second meanwhile is put back, as .NET would put it back.
    const drop = (key, target, input) => {
        if (settling) {
            clear(key);
            sendPutBack(key, null);
            return;
        }

        settling = { key, commits: root.dataset.commits };
        callDotNet(events, 'OnMove', key, target.date, target.slot, target.grow, target.resource, input);
    };

    // The check a target last asked for; an answer that arrives after the pointer moved on is ignored.
    let asked = null;
    const check = (key, target, method) => {
        const current = asked = {};
        return callDotNet(events, method, key, target.date, target.slot, target.grow, target.resource).then(answer => {
            if (asked === current && answer && !answer.allowed) {
                refuse(key, answer.reason);
            }
        });
    };

    let dragged = null;
    const barDrag = createBarDrag(grid, {
        itemSelector: '[data-part="event"][data-movable]',
        resizeSelector: '[data-part="resize"]',
        at: (point, button) => geometry().at(point, button),
        onStart: (button, mode) => {
            dragged = { key: button.dataset.key, target: null };
            putBack(false);
            if (timeline.isOn()) {
                callDotNet(events, 'OnHold', dragged.key, true);
            }

            if (mode === 'resize') {
                button.dataset.resizing = '';
            }
        },
        onMove: (button, mode, grab, here) => {
            if (!here) {
                clear(dragged.key);
                dragged.target = null;
                return;
            }

            const target = dragged.target = geometry().targetOf(button, mode, grab, here);
            show(dragged.key, mode, grab, here, target);
            // Without the app's CanMove, nothing crosses to .NET until the drop.
            if (grid.dataset.checks !== undefined) {
                check(dragged.key, target, 'OnMoveCheck');
            }
        },
        onDrop: button => {
            delete button.dataset.resizing;
            drop(dragged.key, dragged.target, 'pointer');
            dragged = null;
        },
        onCancel: button => {
            delete button.dataset.resizing;
            if (dragged) {
                clear(dragged.key);
                callDotNet(events, 'OnHold', dragged.key, false);
            }

            dragged = null;
        },
    });

    // The keyboard pick-up: Space picks an event up, the arrow keys move it a slot or a column (a day or a week in the
    // month view, a slot or a resource in the timeline), Shift with an arrow moves its end, Enter drops it with one
    // move, and Escape puts it back.
    /** @type {{ button: HTMLElement, key: string, grab: { lane: number, slot: number }, here: { lane: number,
     *   slot: number }, grow: number, target: { date: string, slot: number, grow: number, resource: number,
     *   columns?: number } | null } | null} */
    let picked = null;
    let swallowSpace = false;

    // Escape puts the event back where it keeps focus; Tab and leaving it put it back as focus leaves.
    const putBack = (announce, focused = false) => {
        if (!picked) {
            return;
        }

        const { key, grab } = picked;
        picked = null;
        asked = null;
        clear(key);
        if (announce) {
            sendPutBack(key, focused ? grab : null);
        }
    };

    const step = () => {
        const moved = geometry().targetOf(picked.button, 'move', picked.grab, picked.here);
        const target = picked.target = geometry().grown(picked.button, moved, picked.grow);
        picked.grow = target.columns ?? target.grow;
        show(picked.key, 'move', picked.grab, picked.here, target);
        check(picked.key, target, 'OnMoveStep');
    };

    const onKey = (event, button) => {
        if (!picked) {
            if (event.key !== ' ' || event.shiftKey || button.dataset.movable === undefined) {
                return false;
            }

            event.preventDefault();
            swallowSpace = true;
            const grab = geometry().grabOf(button);
            picked = { button, key: button.dataset.key, grab, here: { ...grab }, grow: 0, target: null };
            button.dataset.picked = '';
            callDotNet(events, 'OnPickUp', picked.key);
            return true;
        }

        const swapped = getComputedStyle(grid).direction === 'rtl'
            && ({ ArrowLeft: 'ArrowRight', ArrowRight: 'ArrowLeft' })[event.key];
        const key = swapped || event.key;
        if (key === 'Escape') {
            event.preventDefault();
            event.stopPropagation();
            putBack(true, true);
            return true;
        }

        if (key === 'Enter' || key === ' ') {
            event.preventDefault();
            swallowSpace = key === ' ';
            const { key: moved, target, button: from, grab } = picked;
            picked = null;
            if (target) {
                refocus = { key: moved, text: from.dataset.text, date: target.date };
                drop(moved, target, 'keyboard');
            } else {
                clear(moved);
                sendPutBack(moved, grab);
            }

            return true;
        }

        if (key === 'Tab') {
            putBack(true);
            return false;
        }

        if (!geometry().step(key, event.shiftKey, picked)) {
            return false;
        }

        event.preventDefault();
        step();
        return true;
    };

    // A button acts on Space as the key comes up, so the Space that picked an event up or dropped it is kept from it.
    const onKeyUp = event => {
        if (event.key === ' ' && swallowSpace) {
            event.preventDefault();
            swallowSpace = false;
        }
    };

    const onFocusOut = event => {
        if (picked && event.target === picked.button) {
            putBack(true);
        }
    };

    grid.addEventListener('keyup', onKeyUp);
    grid.addEventListener('focusout', onFocusOut);
    return {
        onKey,
        dispose() {
            settled.disconnect();
            renders.disconnect();
            barDrag.dispose();
            grid.removeEventListener('keyup', onKeyUp);
            grid.removeEventListener('focusout', onFocusOut);
            grid.ownerDocument.removeEventListener('focusin', onFocusIn);
        },
    };
}
