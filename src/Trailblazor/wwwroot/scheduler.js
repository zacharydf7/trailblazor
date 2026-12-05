import { callDotNet } from './dotnet-call.js';
import { dayTarget } from './date-grid.js';
import { attachMoves } from './scheduler-move.js';

const dayMs = 24 * 60 * 60 * 1000;
const toDate = iso => new Date(`${iso}T00:00:00Z`);
const toIso = date => date.toISOString().slice(0, 10);

/** @param {EventTarget | null} target */
const elementOf = target =>
    /** @type {Element | null} */ (typeof /** @type {any} */ (target)?.closest === 'function' ? target : null);

// The keys, slot selection and focus of a scheduler's grid. Each cell carries its date and slot, -1 for a day's all-day
// cell or a month's day; the server writes every name and time, so the script works only in whole days and slot
// numbers.
export function attachScheduler(grid, events) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!grid) {
        return null;
    }

    const page = grid.ownerDocument;
    // The cell the keys moved to in a period the server hasn't shown yet; focus lands there once it renders.
    /** @type {{ date: string, slot: number } | null} */
    let intended = null;
    /** @type {HTMLElement | null} */
    let current = null;
    /** @type {{ date: string, from: number, to: number } | null} */
    let selection = null;
    /** @type {{ date: string, slot: number, dragged: boolean } | null} */
    let drag = null;
    let skipClick = false;

    /** @returns {HTMLElement | null} */
    const cellAt = (date, slot) => grid.querySelector(`[role="gridcell"][data-date="${date}"][data-slot="${slot}"]`);
    const shownDates = () => [...grid.querySelectorAll('[role="columnheader"][data-date]')]
        .map(header => /** @type {HTMLElement} */ (header).dataset.date);
    const slotOf = cell => Number(cell.dataset.slot);
    /** @returns {HTMLElement | null} */
    const cellOf = target => elementOf(target)?.closest('[role="gridcell"]') ?? null;
    // An event's button, or a month day's "+N more" button, which keys and clicks leave to the button.
    /** @returns {HTMLElement | null} */
    const buttonOf = target => elementOf(target)?.closest('[data-part="event"], [data-part="more"]') ?? null;
    /** @returns {HTMLElement | null} */
    const controlOf = target =>
        elementOf(target)?.closest('[data-part="event"], [data-part="more"], [data-part="panel"]') ?? null;
    // A cell's own buttons, without those in its "+N more" list.
    /** @returns {HTMLElement[]} */
    const buttonsIn = cell => [...cell.querySelectorAll('[data-part="event"], [data-part="more"]')]
        .filter(button => !cell.contains(button.closest('[data-part="panel"]')));
    // An event's button is drawn over the slots below its start, so the cell under a point is found by its own box.
    /** @returns {HTMLElement | null} */
    const cellUnder = (x, y) => /** @type {HTMLElement | undefined} */ (page.elementsFromPoint(x, y).find(element => {
        const box = element.getBoundingClientRect();
        return element.matches('[role="gridcell"]') && x >= box.left && x < box.right && y >= box.top && y < box.bottom;
    })) ?? null;

    const setStop = cell => {
        grid.querySelectorAll('[role="gridcell"][tabindex="0"]').forEach(other => {
            if (other !== cell) {
                /** @type {HTMLElement} */ (other).tabIndex = -1;
            }
        });
        if (cell) {
            cell.tabIndex = 0;
        }
    };
    const focusCell = cell => {
        current = cell;
        setStop(cell);
        cell.focus();
    };

    const mark = () => {
        grid.querySelectorAll('[role="gridcell"][aria-selected]')
            .forEach(cell => cell.removeAttribute('aria-selected'));
        if (!selection) {
            return;
        }

        const low = Math.min(selection.from, selection.to);
        const high = Math.max(selection.from, selection.to);
        grid.querySelectorAll(`[role="gridcell"][data-date="${selection.date}"]`).forEach(cell => {
            const slot = slotOf(cell);
            if (slot >= low && slot <= high) {
                cell.setAttribute('aria-selected', 'true');
            }
        });
    };
    const select = (date, from, to) => {
        selection = { date, from, to };
        mark();
        callDotNet(events, 'OnSelect', date, Math.min(from, to), Math.max(from, to));
    };
    const drop = () => {
        selection = null;
        mark();
    };

    // The date a step lands on past the shown days; a work week skips the weekend.
    const stepped = (iso, days) => {
        let date = new Date(+toDate(iso) + days * dayMs);
        while (grid.dataset.workweek !== undefined && (date.getUTCDay() === 0 || date.getUTCDay() === 6)) {
            date = new Date(+date + Math.sign(days) * dayMs);
        }

        return toIso(date);
    };
    const goTo = (date, slot) => {
        const shown = cellAt(date, slot);
        if (shown) {
            focusCell(shown);
            return;
        }

        intended = { date, slot };
        callDotNet(events, 'OnShowDate', date);
    };

    // Up and Down move between a cell's buttons, or between the events of its "+N more" list. While that list is open,
    // even before focus has moved into it, Escape is the popover's own and closes it.
    const onEventKey = (event, button) => {
        const cell = cellOf(button);
        const panel = button.closest('[data-part="panel"]');
        const listed = cell.contains(panel);
        const list = listed ? [...panel.querySelectorAll('[data-part="event"]')] : buttonsIn(cell);
        const index = list.indexOf(button);
        if (event.key === 'ArrowUp' || event.key === 'ArrowDown') {
            event.preventDefault();
            /** @type {HTMLElement | undefined} */ (list[index + (event.key === 'ArrowUp' ? -1 : 1)])?.focus();
        } else if (event.key === 'Escape' && !cell.querySelector('[data-part="panel"]:popover-open')) {
            event.preventDefault();
            event.stopPropagation();
            focusCell(cell);
        }
    };

    // A month's days take the date grid's keys. Enter moves to the day's first button, or selects as Space does.
    const onDayKey = (event, cell, key) => {
        const date = cell.dataset.date;
        const first = buttonsIn(cell)[0];
        if (key === 'Enter' && first) {
            event.preventDefault();
            first.focus();
            return;
        }

        if (key === 'Enter' || key === ' ') {
            event.preventDefault();
            select(date, -1, -1);
            return;
        }

        if (key === 'Escape') {
            if (selection) {
                event.preventDefault();
                event.stopPropagation();
                drop();
            }

            return;
        }

        const target = dayTarget(key, event.shiftKey, toDate(date), Number(grid.dataset.firstDay));
        if (!target) {
            return;
        }

        event.preventDefault();
        drop();
        // Page Up and Page Down show the other month even when the date already shows at the edge of this one.
        if (key === 'PageUp' || key === 'PageDown') {
            intended = { date: toIso(target), slot: -1 };
            callDotNet(events, 'OnShowDate', toIso(target));
        } else {
            goTo(toIso(target), -1);
        }
    };

    const onCellKey = (event, cell) => {
        const date = cell.dataset.date;
        const slot = slotOf(cell);
        const last = Number(grid.dataset.slots) - 1;
        // Left and right follow the reading direction, so in right-to-left text left is the next day.
        const swapped = getComputedStyle(grid).direction === 'rtl'
            && ({ ArrowLeft: 'ArrowRight', ArrowRight: 'ArrowLeft' })[event.key];
        const key = swapped || event.key;
        if (event.ctrlKey && (key !== 'Home' && key !== 'End' || grid.dataset.month !== undefined)) {
            return;
        }

        if (grid.dataset.month !== undefined) {
            onDayKey(event, cell, key);
            return;
        }

        if (event.shiftKey && (key === 'ArrowUp' || key === 'ArrowDown') && slot >= 0) {
            event.preventDefault();
            const next = slot + (key === 'ArrowUp' ? -1 : 1);
            if (next >= 0 && next <= last) {
                const from = selection?.date === date ? selection.from : slot;
                selection = { date, from, to: next };
                mark();
                focusCell(cellAt(date, next));
            }

            return;
        }

        const widened = selection?.date === date && selection.from !== selection.to;
        const first = /** @type {HTMLElement | null} */ (cell.querySelector('[data-part="event"]'));
        if (key === 'Enter' && first && !widened) {
            event.preventDefault();
            first.focus();
            return;
        }

        if (key === 'Enter' || key === ' ') {
            event.preventDefault();
            if (widened) {
                select(date, selection.from, selection.to);
            } else {
                select(date, slot, slot);
            }

            return;
        }

        if (key === 'Escape') {
            if (selection) {
                event.preventDefault();
                event.stopPropagation();
                drop();
            }

            return;
        }

        const shown = shownDates();
        const step = key === 'ArrowLeft' ? -1 : 1;
        const target = {
            ArrowUp: slot > -1 ? { date, slot: slot - 1 } : null,
            ArrowDown: slot < last ? { date, slot: slot + 1 } : null,
            ArrowLeft: { date: shown[shown.indexOf(date) + step] ?? stepped(date, step), slot },
            ArrowRight: { date: shown[shown.indexOf(date) + step] ?? stepped(date, step), slot },
            Home: { date, slot: event.ctrlKey ? Number(grid.dataset.workFirst) : 0 },
            End: { date, slot: event.ctrlKey ? Number(grid.dataset.workLast) : last },
            PageUp: { date: stepped(date, -Number(grid.dataset.step)), slot },
            PageDown: { date: stepped(date, Number(grid.dataset.step)), slot },
        }[key];
        if (target === undefined) {
            return;
        }

        event.preventDefault();
        if (target) {
            drop();
            goTo(target.date, target.slot);
        }
    };

    const onKeyDown = event => {
        if (event.altKey || event.metaKey) {
            return;
        }

        // The agenda's events sit in no cell and keep the browser's own keys.
        const button = buttonOf(event.target);
        if (button && grid.contains(button) && cellOf(button)) {
            if (!moves.onKey(event, button)) {
                onEventKey(event, button);
            }

            return;
        }

        const cell = cellOf(event.target);
        if (cell && cell === event.target) {
            onCellKey(event, cell);
        }
    };

    // A mouse or pen dragged up or down a day selects the slots it crosses; a touch drag scrolls instead.
    const onPointerDown = event => {
        skipClick = false;
        const cell = cellOf(event.target);
        if (event.button !== 0 || event.pointerType === 'touch' || !cell || controlOf(event.target)) {
            return;
        }

        drag = { date: cell.dataset.date, slot: slotOf(cell), dragged: false };
        page.addEventListener('pointermove', onPointerMove);
        page.addEventListener('pointerup', onPointerUp);
    };
    const onPointerMove = event => {
        const cell = cellUnder(event.clientX, event.clientY);
        if (!drag || drag.slot < 0 || !cell || cell.dataset.date !== drag.date || slotOf(cell) < 0) {
            return;
        }

        if (drag.dragged || slotOf(cell) !== drag.slot) {
            drag.dragged = true;
            selection = { date: drag.date, from: drag.slot, to: slotOf(cell) };
            mark();
        }
    };
    const onPointerUp = () => {
        page.removeEventListener('pointermove', onPointerMove);
        page.removeEventListener('pointerup', onPointerUp);
        if (drag?.dragged && selection) {
            skipClick = true;
            select(selection.date, selection.from, selection.to);
        }

        drag = null;
    };
    const onClick = event => {
        const cell = cellOf(event.target);
        if (skipClick) {
            skipClick = false;
            return;
        }

        if (cell && grid.contains(cell) && !controlOf(event.target)) {
            select(cell.dataset.date, slotOf(cell), slotOf(cell));
        }
    };

    const onFocusIn = event => {
        const cell = cellOf(event.target);
        if (cell && cell === event.target) {
            current = cell;
            setStop(cell);
            if (selection && (cell.dataset.date !== selection.date || slotOf(cell) !== selection.to)) {
                drop();
            }
        }
    };

    // A render can show another period in the same cells, so focus moves to the cell the keys asked for, the tab stop
    // stays on one cell, and a selection shows only on its own day.
    const renders = new MutationObserver(() => {
        if (intended) {
            const cell = cellAt(intended.date, intended.slot);
            if (cell) {
                intended = null;
                focusCell(cell);
            }
        }

        const keep = current?.isConnected && grid.contains(current) ? current
            : /** @type {HTMLElement | null} */ (grid.querySelector('[data-home]'));
        const stops = grid.querySelectorAll('[role="gridcell"][tabindex="0"]');
        if (keep && (stops.length !== 1 || stops[0] !== keep)) {
            setStop(keep);
        }

        mark();
    });
    renders.observe(grid, { subtree: true, childList: true, attributes: true,
        attributeFilter: ['data-date', 'data-slot', 'data-home', 'tabindex'] });

    const moves = attachMoves(grid, events);
    grid.addEventListener('keydown', onKeyDown);
    grid.addEventListener('pointerdown', onPointerDown);
    grid.addEventListener('click', onClick);
    grid.addEventListener('focusin', onFocusIn);

    // The grid opens scrolled to the working day, under the sticky row of day headers.
    const start = /** @type {HTMLElement | null} */ (grid.querySelector(`[data-slot="${grid.dataset.workFirst}"]`));
    const head = /** @type {HTMLElement | null} */ (grid.querySelector('[role="columnheader"]'));
    const scroller = grid.parentElement;
    if (start && head && scroller) {
        scroller.scrollTop = start.getBoundingClientRect().top - grid.getBoundingClientRect().top - head.offsetHeight;
    }

    return {
        dispose() {
            moves.dispose();
            renders.disconnect();
            grid.removeEventListener('keydown', onKeyDown);
            grid.removeEventListener('pointerdown', onPointerDown);
            grid.removeEventListener('click', onClick);
            grid.removeEventListener('focusin', onFocusIn);
            page.removeEventListener('pointermove', onPointerMove);
            page.removeEventListener('pointerup', onPointerUp);
        },
    };
}
