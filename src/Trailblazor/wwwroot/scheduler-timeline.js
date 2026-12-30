import { slotAlong } from './bar-drag.js';
import { toDate, toIso } from './date-grid.js';
import { rightToLeft } from './move-group.js';
import { shownSlots } from './scheduler-move.js';
import { watchScrollWindow } from './scroll-window.js';

const dayMs = 24 * 60 * 60 * 1000;
const addDays = (iso, days) => toIso(new Date(+toDate(iso) + days * dayMs));
const daysBetween = (from, to) => Math.round((toDate(to).getTime() - toDate(from).getTime()) / dayMs);
const clamp = (value, low, high) => Math.min(Math.max(value, low), high);

// A scheduler's timeline: a row per resource, with slots running across the days shown. The server draws only the
// rows and columns around the view, placed by index, and writes each cell's date, slot of the day and resource; this
// works in row numbers and in columns, which count the slots shown from the first day's first one, and leaves times
// and names to .NET.
export function timelineOf(grid) {
    const isOn = () => grid.dataset.timeline !== undefined;
    const slots = () => Number(grid.dataset.slots);
    // How many slots each day shows, and the column its first one is in.
    const perDay = () => shownSlots(grid).last - shownSlots(grid).first + 1;
    const dayStart = column => Math.floor(column / perDay()) * perDay();
    const total = () => Number(grid.dataset.days) * perDay();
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

    // The column where a time starts or ends, from its date and slot of the day: one the day leaves out is at the
    // nearest edge of those it shows.
    const columnOf = (date, slot) => (daysBetween(firstDate(), date) + Math.floor(slot / slots())) * perDay()
        + clamp(((slot % slots()) + slots()) % slots() - shownSlots(grid).first, 0, perDay());
    const dateOf = column => addDays(firstDate(), Math.floor(column / perDay()));
    const inDay = column => shownSlots(grid).first + column - dayStart(column);

    /** @returns {HTMLElement | null} */
    const cellAt = (row, column) => grid.querySelector(`[role="row"][aria-rowindex="${row + 3}"] [role="gridcell"]`
        + `[data-date="${dateOf(column)}"][data-slot="${inDay(column)}"]`);
    const placeOf = cell => ({ row: Number(cell.dataset.resource),
        slot: columnOf(cell.dataset.date, Number(cell.dataset.slot)) });
    // A column's day, counted from 0, and its slot, counted from midnight, which still hold when the hours shown change.
    const timeOf = column => ({ day: Math.floor(column / perDay()), slot: inDay(column) });
    // The column for a day and slot, or for the nearest slot that day shows.
    const columnAt = ({ day, slot }) => {
        const { first, last } = shownSlots(grid);
        return day * perDay() + clamp(slot, first, last) - first;
    };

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
            scroller.scrollLeft = (rightToLeft(grid) ? -1 : 1) * columnAt({ day: 0,
                slot: Number(grid.dataset.workFirst) }) * size.slot;
        }
    };

    // The event moves of the timeline, for the bar drag and the keyboard pick-up: a lane is a resource's row and a slot
    // is a column. An all-day event moves by whole days.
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
                return this.grown(button, { date: button.dataset.start, slot: start, resource: -1 }, steps);
            }

            if (start < 0) {
                const days = Math.floor(here.slot / perDay()) - Math.floor(grab.slot / perDay());
                return { date: addDays(button.dataset.start, days), slot: -1, grow: 0, resource: here.lane };
            }

            // Moved by whole days, an event keeps its time, even one in the hours left out.
            const from = columnAt({ day: daysBetween(firstDate(), button.dataset.start), slot: start });
            const to = from + steps;
            const slot = from - dayStart(from) === to - dayStart(to) ? start : inDay(to);
            return { date: dateOf(to), slot, grow: 0, resource: here.lane };
        },
        // Moves the end by a number of columns, which can cross hours left out, so it gives both the slots of time moved
        // (grow) and the columns moved on screen. It stops a slot after the event's start.
        grown(button, target, steps) {
            if (steps === 0) {
                return { ...target, grow: 0, columns: 0 };
            }

            const end = target.slot + Number(button.dataset.endSlot) - Number(button.dataset.startSlot);
            const from = columnOf(target.date, end);
            const least = columnOf(target.date, end + 1 - Number(button.dataset.length));
            const to = Math.max(from + steps, least);
            // An edge between two days is the end of the first one's hours, or for an end inside its slot, the next
            // one's first slot.
            const day = button.dataset.endInside === undefined ? Math.ceil(to / perDay()) - 1
                : Math.floor(to / perDay());
            const slot = to - day * perDay() + shownSlots(grid).first;
            return { ...target, grow: (day - daysBetween(firstDate(), target.date)) * slots() + slot - end,
                columns: to - from };
        },
        shiftOf(grab, here, button) {
            const size = sizes();
            const steps = Number(button.dataset.startSlot) < 0 ? dayStart(here.slot) - dayStart(grab.slot)
                : here.slot - grab.slot;
            return { x: (rightToLeft(grid) ? -1 : 1) * steps * (size?.slot ?? 0),
                y: (here.lane - grab.lane) * (size?.row ?? 0) };
        },
        growSize: () => sizes()?.slot ?? 0,
        // The time the event would start or end at, as the slot's header writes it, when that header is drawn. The end
        // of a day's hours has no header, so the grid carries its time.
        dropTime(button, mode, target) {
            const { first, last } = shownSlots(grid);
            const slot = mode === 'resize' ? Number(button.dataset.endSlot) + target.grow : target.slot;
            const ofDay = slot % slots();
            if (ofDay === (last + 1) % slots()) {
                return grid.dataset.endTime;
            }

            return ofDay < first || ofDay > last ? '' : grid.querySelector(
                `[data-slot-head="${columnOf(target.date, slot)}"]`)?.textContent?.trim() ?? '';
        },
        // Up and Down move a picked-up event to the resource above or below, Left and Right by a slot, or by a day when
        // it lasts all day, and Shift with Left or Right moves its end.
        step(key, shiftKey, picked) {
            const { here } = picked;
            const across = key === 'ArrowLeft' || key === 'ArrowRight';
            const sign = key === 'ArrowLeft' || key === 'ArrowUp' ? -1 : 1;
            if (across && shiftKey && picked.button.dataset.resizable !== undefined) {
                picked.grow += sign;
            } else if (across) {
                const by = Number(picked.button.dataset.startSlot) < 0 ? perDay() : 1;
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

    // Keeps the same time at the start of the view when the hours each day shows change. It's given how far the view was
    // scrolled before, since the browser scrolls it back when fewer hours leave it past the end.
    let hours = { ...shownSlots(grid), slots: slots() };
    const keepTime = offset => {
        const [old, now] = [hours, { ...shownSlots(grid), slots: slots() }];
        hours = now;
        const size = sizes();
        if (!size || old.slots !== now.slots || (old.first === now.first && old.last === now.last)) {
            return;
        }

        const shown = old.last - old.first + 1;
        const column = offset / size.slot;
        const day = Math.floor(column / shown);
        const time = old.first + column - day * shown;
        scroller.scrollLeft = (rightToLeft(grid) ? -1 : 1) * size.slot
            * (day * perDay() + clamp(time - now.first, 0, perDay()));
    };

    return { isOn, total, rows, cellAt, placeOf, timeOf, columnAt, reveal, scrollToWorkStart, keepTime, geometry,
        sizes };
}

// Tells .NET which rows and columns of the timeline are in view whenever they leave those drawn, so it draws them, and
// opens the timeline scrolled to the working day.
export function watchTimeline(grid, timeline, report) {
    const parse = window => (window ? window.split(',').map(Number) : null);
    const scroller = /** @type {HTMLElement} */ (grid.parentElement);
    let offset = 0;
    const follow = () => {
        offset = Math.abs(scroller.scrollLeft);
    };
    scroller.addEventListener('scroll', follow, { passive: true });
    const watcher = watchScrollWindow(scroller, {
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
        if (shown) {
            timeline.keepTime(offset);
        }

        if (opened) {
            timeline.scrollToWorkStart();
            watcher.reportNow();
        } else {
            watcher.check();
        }

        follow();
    });
    renders.observe(grid, { attributes: true,
        attributeFilter: ['data-timeline', 'data-row-window', 'data-column-window', 'data-rows', 'data-days',
            'data-first-slot', 'data-last-slot'] });
    if (timeline.isOn()) {
        shown = true;
        timeline.scrollToWorkStart();
        watcher.reportNow();
        follow();
    }

    return {
        dispose() {
            scroller.removeEventListener('scroll', follow);
            renders.disconnect();
            watcher.dispose();
        },
    };
}
