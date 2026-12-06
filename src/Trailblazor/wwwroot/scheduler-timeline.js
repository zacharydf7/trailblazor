import { slotAlong } from './bar-drag.js';
import { toDate, toIso } from './date-grid.js';
import { rightToLeft } from './move-group.js';
import { watchScrollWindow } from './scroll-window.js';

const dayMs = 24 * 60 * 60 * 1000;
const addDays = (iso, days) => toIso(new Date(+toDate(iso) + days * dayMs));
const daysBetween = (from, to) => Math.round((toDate(to).getTime() - toDate(from).getTime()) / dayMs);
const clamp = (value, low, high) => Math.min(Math.max(value, low), high);

// A scheduler's timeline: a row per resource, with slots running across the days shown. The server draws only the
// rows and columns around the view, placed by index, and writes each cell's date, slot of the day and resource; this
// works in row numbers and slots counted from the first day's midnight, and leaves times and names to .NET.
export function timelineOf(grid) {
    const isOn = () => grid.dataset.timeline !== undefined;
    const slots = () => Number(grid.dataset.slots);
    const total = () => Number(grid.dataset.days) * slots();
    const rows = () => Number(grid.dataset.rows);
    const firstDate = () => grid.dataset.firstDate;
    const scroller = /** @type {HTMLElement} */ (grid.parentElement);

    // The sizes the CSS gives the headers, a slot and a row, read from what's drawn. The sticky headers' own offsets
    // move as the grid scrolls, so the headers' height is read from where a row sits.
    const sizes = () => {
        const corner = /** @type {HTMLElement | null} */ (grid.querySelector('[role="row"][aria-rowindex="2"] '
            + '[role="columnheader"]'));
        const slot = grid.querySelector('[data-slot-head]');
        const row = /** @type {HTMLElement | null} */ (grid.querySelector('[role="row"][data-resource]'));
        if (!corner || !slot || !row) {
            return null;
        }

        const height = row.getBoundingClientRect().height;
        return {
            head: row.offsetTop - Number(row.dataset.resource) * height,
            resource: corner.offsetWidth,
            slot: slot.getBoundingClientRect().width,
            row: height,
        };
    };

    // A slot counted from the first day's midnight, from a cell's or an event's date and slot of the day.
    const slotOf = (date, slot) => daysBetween(firstDate(), date) * slots() + slot;
    const dateOf = slot => addDays(firstDate(), Math.floor(slot / slots()));
    const inDay = slot => ((slot % slots()) + slots()) % slots();

    /** @returns {HTMLElement | null} */
    const cellAt = (row, slot) => grid.querySelector(`[role="row"][aria-rowindex="${row + 3}"] [role="gridcell"]`
        + `[data-date="${dateOf(slot)}"][data-slot="${inDay(slot)}"]`);
    const placeOf = cell => ({ row: Number(cell.dataset.resource),
        slot: slotOf(cell.dataset.date, Number(cell.dataset.slot)) });

    // Scrolls so a cell shows clear of the sticky headers, whether it's drawn yet or not.
    const reveal = (row, slot) => {
        const size = sizes();
        if (!size) {
            return;
        }

        const top = size.head + row * size.row;
        if (top < scroller.scrollTop + size.head) {
            scroller.scrollTop = top - size.head;
        } else if (top + size.row > scroller.scrollTop + scroller.clientHeight) {
            scroller.scrollTop = top + size.row - scroller.clientHeight;
        }

        const sign = rightToLeft(grid) ? -1 : 1;
        const left = size.resource + slot * size.slot;
        const scrolled = Math.abs(scroller.scrollLeft);
        if (left < scrolled + size.resource) {
            scroller.scrollLeft = sign * (left - size.resource);
        } else if (left + size.slot > scrolled + scroller.clientWidth) {
            scroller.scrollLeft = sign * (left + size.slot - scroller.clientWidth);
        }
    };

    // Where the working day starts on the first day, at the first resource, which the timeline opens scrolled to.
    const scrollToWorkStart = () => {
        const size = sizes();
        if (size) {
            scroller.scrollTop = 0;
            scroller.scrollLeft = (rightToLeft(grid) ? -1 : 1) * Number(grid.dataset.workFirst) * size.slot;
        }
    };

    // The event moves of the timeline, for the bar drag and the keyboard pick-up: a lane is a resource's row and a slot
    // is counted from the first day's midnight. An all-day event moves by whole days.
    const geometry = {
        lanes: rows,
        at(point) {
            const size = sizes();
            if (!size) {
                return null;
            }

            const box = grid.getBoundingClientRect();
            const rtl = rightToLeft(grid);
            const start = rtl ? box.right - size.resource : box.left + size.resource;
            return {
                lane: clamp(Math.floor((point.clientY - box.top - size.head) / size.row), 0, rows() - 1),
                slot: clamp(slotAlong(point, start, rtl ? -size.slot : size.slot, 'horizontal'), 0, total() - 1),
            };
        },
        grabOf(button) {
            const { row, slot } = placeOf(button.closest('[role="gridcell"]'));
            return { lane: row, slot };
        },
        targetOf(button, mode, grab, here) {
            const start = Number(button.dataset.startSlot);
            const steps = here.slot - grab.slot;
            if (mode === 'resize') {
                return { date: button.dataset.start, slot: start,
                    grow: Math.max(steps, 1 - Number(button.dataset.length)), resource: -1 };
            }

            if (start < 0) {
                const days = Math.floor(here.slot / slots()) - Math.floor(grab.slot / slots());
                return { date: addDays(button.dataset.start, days), slot: -1, grow: 0, resource: here.lane };
            }

            const days = Math.floor((start + steps) / slots());
            return { date: addDays(button.dataset.start, days), slot: start + steps - days * slots(), grow: 0,
                resource: here.lane };
        },
        shiftOf(grab, here, button) {
            const size = sizes();
            const steps = Number(button.dataset.startSlot) < 0
                ? (Math.floor(here.slot / slots()) - Math.floor(grab.slot / slots())) * slots() : here.slot - grab.slot;
            return { x: (rightToLeft(grid) ? -1 : 1) * steps * (size?.slot ?? 0),
                y: (here.lane - grab.lane) * (size?.row ?? 0) };
        },
        growSize: () => sizes()?.slot ?? 0,
        // The time the event would start or end at, as the slot's header writes it, when that header is drawn.
        dropTime(button, mode, target) {
            const slot = mode === 'resize'
                ? slotOf(button.dataset.start, Number(button.dataset.endSlot) + target.grow)
                : slotOf(target.date, target.slot);
            return grid.querySelector(`[data-slot-head="${slot}"]`)?.textContent?.trim() ?? '';
        },
        // Up and Down move a picked-up event to the resource above or below, Left and Right by a slot, or by a day when
        // it lasts all day, and Shift with Left or Right moves its end.
        step(key, shiftKey, picked) {
            const { here } = picked;
            const across = key === 'ArrowLeft' || key === 'ArrowRight';
            const sign = key === 'ArrowLeft' || key === 'ArrowUp' ? -1 : 1;
            if (across && shiftKey && picked.button.dataset.resizable !== undefined) {
                picked.grow = Math.max(picked.grow + sign, 1 - Number(picked.button.dataset.length));
            } else if (across) {
                const by = Number(picked.button.dataset.startSlot) < 0 ? slots() : 1;
                here.slot = clamp(here.slot + sign * by, 0, total() - 1);
            } else if (key === 'ArrowUp' || key === 'ArrowDown') {
                here.lane = clamp(here.lane + sign, 0, rows() - 1);
            } else {
                return false;
            }

            reveal(here.lane, here.slot);
            return true;
        },
    };

    return { isOn, slots, total, rows, cellAt, placeOf, reveal, scrollToWorkStart, geometry, sizes };
}

// Tells .NET which rows and columns of the timeline are in view whenever they leave those drawn, so it draws them, and
// opens the timeline scrolled to the working day.
export function watchTimeline(grid, timeline, report) {
    const parse = window => (window ? window.split(',').map(Number) : null);
    const watcher = watchScrollWindow(/** @type {HTMLElement} */ (grid.parentElement), {
        measure: () => {
            const size = timeline.isOn() ? timeline.sizes() : null;
            return size && { rowSize: size.row, columnSize: size.slot, rowStart: size.head, columnStart: size.resource,
                rows: timeline.rows(), columns: timeline.total() };
        },
        drawn: () => ({ rows: parse(grid.dataset.rowWindow), columns: parse(grid.dataset.columnWindow) }),
        onChange: view => report(view.rows[0], view.rows[1], view.columns[0], view.columns[1]),
    });
    let shown = false;
    const renders = new MutationObserver(() => {
        const opened = timeline.isOn() && !shown;
        shown = timeline.isOn();
        if (opened) {
            timeline.scrollToWorkStart();
            watcher.reportNow();
        } else {
            watcher.check();
        }
    });
    renders.observe(grid, { attributes: true,
        attributeFilter: ['data-timeline', 'data-row-window', 'data-column-window', 'data-rows', 'data-days'] });
    if (timeline.isOn()) {
        shown = true;
        timeline.scrollToWorkStart();
        watcher.reportNow();
    }

    return {
        dispose() {
            renders.disconnect();
            watcher.dispose();
        },
    };
}
