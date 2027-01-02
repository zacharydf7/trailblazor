import { callDotNet } from './dotnet-call.js';
import { dayTarget } from './date-grid.js';
import { attachMoves, shownSlots } from './scheduler-move.js';
import { timelineOf, watchTimeline } from './scheduler-timeline.js';
import { keepHandle } from './handles.js';
import { watchSizes } from './pages.js';

const dayMs = 24 * 60 * 60 * 1000;
const toDate = iso => new Date(`${iso}T00:00:00Z`);
const toIso = date => date.toISOString().slice(0, 10);

/** @param {EventTarget | null} target */
const elementOf = target =>
    /** @type {Element | null} */ (typeof /** @type {any} */ (target)?.closest === 'function' ? target : null);

// The keys, slot selection and focus of a scheduler's grid. Each cell carries its date and slot, -1 for a day's all-day
// cell or a month's day, and in a resource's column or timeline row the resource's place among the resources; the
// server writes every name and time, so the script works only in whole days, slot numbers and places.
export function attachScheduler(grid, events) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!grid) {
        return null;
    }

    const page = grid.ownerDocument;
    const timeline = timelineOf(grid);
    // The cell the keys moved to in a period, or a timeline row or column, the server hasn't drawn yet; focus lands
    // there once it renders.
    /** @type {{ date: string, slot: number, resource?: string } | { row: number, day: number, slot: number } | null} */
    let intended = null;
    // The nearest slot shown, focused while the period's events load, since they can bring back the hour asked for.
    /** @type {HTMLElement | null} */
    let standIn = null;
    /** @type {HTMLElement | null} */
    let current = null;
    // Whether focus is in the grid, or was until a render took away the slot that had it.
    let inGrid = false;
    /** @type {{ date: string, resource: string | undefined, from: number, to: number } | null} */
    let selection = null;
    /** @type {{ date: string, resource: string | undefined, slot: number, dragged: boolean } | null} */
    let drag = null;
    let skipClick = false;
    // Set by a press that may open a slot's menu and is about to focus the slot, so a selected one keeps the selection
    // the menu is for.
    let forMenu = false;

    /** @returns {HTMLElement | null} */
    const cellAt = (date, slot, resource = undefined) => grid.querySelector(`[role="gridcell"][data-date="${date}"]`
        + `[data-slot="${slot}"]${resource === undefined ? '' : `[data-resource="${resource}"]`}`);
    // The columns shown: each day's, or with resource columns each resource's within each day.
    const shownColumns = () => [...grid.querySelectorAll('[role="columnheader"][data-date]')]
        .map(header => ({ date: /** @type {HTMLElement} */ (header).dataset.date,
            resource: /** @type {HTMLElement} */ (header).dataset.resource }));
    const slotOf = cell => Number(cell.dataset.slot);
    const sameColumn = (cell, date, resource) => cell.dataset.date === date && cell.dataset.resource === resource;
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
        // The browser's own scroll on focus can leave the slot under the headings.
        cell.scrollIntoView({ block: 'nearest', inline: 'nearest' });
    };

    // The selection's first and last slot, whichever end it started from.
    const ends = () => [Math.min(selection.from, selection.to), Math.max(selection.from, selection.to)];
    const isSelected = cell => selection !== null && sameColumn(cell, selection.date, selection.resource)
        && slotOf(cell) >= ends()[0] && slotOf(cell) <= ends()[1];
    // With SlotMenuTemplate, a cell's key names its own slot, or every selected slot when it's one of them.
    const setMenuKey = (cell, first, last) => {
        if (cell.dataset.contextKey) {
            cell.dataset.contextKey = `slot:${cell.dataset.date}:${first}:${last}:${cell.dataset.resource ?? ''}`;
        }
    };
    const mark = () => {
        grid.querySelectorAll('[role="gridcell"][aria-selected]').forEach(cell => {
            cell.removeAttribute('aria-selected');
            setMenuKey(cell, slotOf(cell), slotOf(cell));
        });
        if (!selection) {
            return;
        }

        grid.querySelectorAll(`[role="gridcell"][data-date="${selection.date}"]`).forEach(cell => {
            if (isSelected(cell)) {
                cell.setAttribute('aria-selected', 'true');
                setMenuKey(cell, ...ends());
            }
        });
    };
    const select = (date, from, to, resource) => {
        selection = { date, resource, from, to };
        mark();
        callDotNet(events, 'OnSelect', date, ...ends(), resource === undefined ? -1 : Number(resource));
    };
    const drop = () => {
        selection = null;
        mark();
    };

    // The date a step lands on past the shown days; a work week skips the days off.
    const stepped = (iso, days) => {
        const workDays = grid.dataset.workDays?.split(' ').map(Number);
        let date = new Date(+toDate(iso) + days * dayMs);
        while (workDays && !workDays.includes(date.getUTCDay())) {
            date = new Date(+date + Math.sign(days) * dayMs);
        }

        return toIso(date);
    };
    const showDate = (date, asked) => {
        [intended, standIn] = [asked, null];
        callDotNet(events, 'OnShowDate', date).then(() => {
            if (standIn && intended === asked) {
                [intended, standIn] = [null, null];
            }
        });
    };
    const goTo = (date, slot, resource = undefined) => {
        const shown = cellAt(date, slot, resource);
        if (shown) {
            focusCell(shown);
            return;
        }

        showDate(date, { date, slot, resource });
    };

    // A timeline cell by its row and column, scrolled into view and focused once drawn.
    const goToPlace = (row, at) => {
        timeline.reveal(row, at);
        const drawn = timeline.cellAt(row, at);
        if (drawn) {
            focusCell(drawn);
        } else {
            intended = { row, ...timeline.timeOf(at) };
        }
    };

    // The timeline's moves, by row and column: Up and Down between resources, Left and Right between slots across the
    // days shown, and Home and End to the day's first and last slot. Null where a key goes nowhere.
    const timelineTarget = (event, row, at, key) => {
        const { first, last } = shownSlots(grid);
        const { day } = timeline.timeOf(at);
        return {
            ArrowUp: row > 0 ? { row: row - 1, at } : null,
            ArrowDown: row < timeline.rows() - 1 ? { row: row + 1, at } : null,
            ArrowLeft: at > 0 ? { row, at: at - 1 } : null,
            ArrowRight: at < timeline.total() - 1 ? { row, at: at + 1 } : null,
            Home: { row, at: timeline.columnAt({ day, slot: event.ctrlKey ? Number(grid.dataset.workFirst) : first }) },
            End: { row, at: timeline.columnAt({ day, slot: event.ctrlKey ? Number(grid.dataset.workLast) : last }) },
        }[key];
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
            showDate(toIso(target), { date: toIso(target), slot: -1 });
        } else {
            goTo(toIso(target), -1);
        }
    };

    const onCellKey = (event, cell) => {
        const date = cell.dataset.date;
        const slot = slotOf(cell);
        const { first: firstSlot, last } = shownSlots(grid);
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

        const resource = cell.dataset.resource;
        const along = timeline.isOn();
        const { row, slot: at } = along ? timeline.placeOf(cell) : { row: -1, slot: -1 };
        // Shift widens the selection along the time: down a day's column, or across the timeline within the day.
        const widen = (along ? { ArrowLeft: -1, ArrowRight: 1 } : { ArrowUp: -1, ArrowDown: 1 })[key];
        if (event.shiftKey && widen && slot >= 0) {
            event.preventDefault();
            const next = slot + widen;
            if (next >= firstSlot && next <= last) {
                const from = selection && sameColumn(cell, selection.date, selection.resource) ? selection.from : slot;
                selection = { date, resource, from, to: next };
                mark();
                if (along) {
                    goToPlace(row, at + widen);
                } else {
                    focusCell(cellAt(date, next, resource));
                }
            }

            return;
        }

        const widened = selection !== null && sameColumn(cell, selection.date, selection.resource)
            && selection.from !== selection.to;
        const first = buttonsIn(cell)[0];
        if (key === 'Enter' && first && !widened) {
            event.preventDefault();
            first.focus();
            return;
        }

        if (key === 'Enter' || key === ' ') {
            event.preventDefault();
            if (widened) {
                select(date, selection.from, selection.to, resource);
            } else {
                select(date, slot, slot, resource);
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

        if (along) {
            // Page Up and Page Down show the period before or after, at the same resource and time.
            if (key === 'PageUp' || key === 'PageDown') {
                event.preventDefault();
                drop();
                const days = (key === 'PageUp' ? -1 : 1) * Number(grid.dataset.step);
                showDate(stepped(grid.dataset.firstDate, days), { row, ...timeline.timeOf(at) });
                return;
            }

            const place = timelineTarget(event, row, at, key);
            if (place === undefined) {
                return;
            }

            event.preventDefault();
            if (place) {
                drop();
                goToPlace(place.row, place.at);
            }

            return;
        }

        // Left and Right move a column, past the shown days into the next period: to the first resource's column going
        // right, or the last one's going left, so the keys retrace their steps.
        const shown = shownColumns();
        const step = key === 'ArrowLeft' ? -1 : 1;
        const sameDay = shown.filter(column => column.date === date);
        const beside = shown[shown.findIndex(column => column.date === date && column.resource === resource) + step]
            ?? { date: stepped(date, step), resource: sameDay[step > 0 ? 0 : sameDay.length - 1]?.resource };
        const target = {
            ArrowUp: slot > -1 ? { date, slot: slot === firstSlot ? -1 : slot - 1, resource } : null,
            ArrowDown: slot < last ? { date, slot: slot < 0 ? firstSlot : slot + 1, resource } : null,
            ArrowLeft: { ...beside, slot },
            ArrowRight: { ...beside, slot },
            Home: { date, slot: event.ctrlKey ? Number(grid.dataset.workFirst) : firstSlot, resource },
            End: { date, slot: event.ctrlKey ? Number(grid.dataset.workLast) : last, resource },
            PageUp: { date: stepped(date, -Number(grid.dataset.step)), slot, resource },
            PageDown: { date: stepped(date, Number(grid.dataset.step)), slot, resource },
        }[key];
        if (target === undefined) {
            return;
        }

        event.preventDefault();
        if (target) {
            drop();
            goTo(target.date, target.slot, target.resource);
        }
    };

    // While an event's tooltip shows, on whichever event, Escape only hides it, which tooltip.js does.
    const hidesTooltip = event =>
        event.key === 'Escape' && grid.querySelector('[data-part="tooltip"]:popover-open') !== null;

    const onKeyDown = event => {
        if (event.altKey || event.metaKey) {
            return;
        }

        // The agenda's events sit in no cell and keep the browser's own keys.
        const button = buttonOf(event.target);
        if (button && grid.contains(button) && cellOf(button)) {
            if (!moves.onKey(event, button) && !hidesTooltip(event)) {
                onEventKey(event, button);
            }

            return;
        }

        const cell = cellOf(event.target);
        if (cell && cell === event.target && !hidesTooltip(event)) {
            onCellKey(event, cell);
        }
    };

    // A mouse or pen dragged up or down a day selects the slots it crosses; a touch drag scrolls instead.
    const onPointerDown = event => {
        skipClick = false;
        const cell = cellOf(event.target);
        // On a Mac, a press with Ctrl is a right-press, and a pen opens the menu by resting.
        forMenu = cell !== null && cell !== page.activeElement
            && (event.button === 2 || event.ctrlKey || event.pointerType === 'pen');
        if (event.button !== 0 || event.pointerType === 'touch' || !cell || controlOf(event.target)) {
            return;
        }

        drag = { date: cell.dataset.date, resource: cell.dataset.resource, slot: slotOf(cell), dragged: false };
        page.addEventListener('pointermove', onPointerMove);
        page.addEventListener('pointerup', onPointerUp);
    };
    const onPointerMove = event => {
        const cell = cellUnder(event.clientX, event.clientY);
        if (!drag || drag.slot < 0 || !cell || !sameColumn(cell, drag.date, drag.resource) || slotOf(cell) < 0) {
            return;
        }

        if (drag.dragged || slotOf(cell) !== drag.slot) {
            drag.dragged = true;
            selection = { date: drag.date, resource: drag.resource, from: drag.slot, to: slotOf(cell) };
            mark();
        }
    };
    const endDrag = () => {
        page.removeEventListener('pointermove', onPointerMove);
        page.removeEventListener('pointerup', onPointerUp);
        drag = null;
    };
    const onPointerUp = () => {
        const dragged = drag?.dragged;
        endDrag();
        if (dragged && selection) {
            skipClick = true;
            select(selection.date, selection.from, selection.to, selection.resource);
        }
    };
    const onClick = event => {
        const cell = cellOf(event.target);
        if (skipClick) {
            skipClick = false;
            return;
        }

        if (cell && grid.contains(cell) && !controlOf(event.target)) {
            select(cell.dataset.date, slotOf(cell), slotOf(cell), cell.dataset.resource);
        }
    };

    const onFocusIn = event => {
        // A menu gives focus back as it closes, straight from its item.
        const kept = forMenu || Boolean(elementOf(event.relatedTarget)?.closest('[role="menu"]'));
        forMenu = false;
        const cell = cellOf(event.target);
        if (!cell) {
            return;
        }

        // Focus on an event makes its cell the tab stop too, so focus goes there if the event is removed.
        current = cell;
        inGrid = true;
        setStop(cell);
        if (cell === event.target && selection && !(isSelected(cell) && (kept || slotOf(cell) === selection.to))) {
            drop();
        }
    };

    const onFocusOut = event => {
        if (event.relatedTarget && !grid.contains(event.relatedTarget)) {
            inGrid = false;
            // The press of a resting pen opens the menu, so it no longer drags.
            if (event.relatedTarget.closest('[role="menu"]')) {
                endDrag();
            }
        }
    };
    // A press outside the grid moves the user on, so a render that follows leaves focus alone.
    const onPagePointerDown = event => {
        if (!grid.contains(event.target)) {
            inGrid = false;
        }
    };
    const isLeftOut = slot => slot < shownSlots(grid).first || slot > shownSlots(grid).last;
    // A cell of a day, or the nearest one shown when DayStart or DayEnd leaves its slot out.
    const nearestAt = (date, slot, resource) => {
        const { first, last } = shownSlots(grid);
        return cellAt(date, slot < 0 ? -1 : Math.min(Math.max(slot, first), last), resource);
    };

    // Before the observer below, so the view keeps its time before focus scrolls it.
    const windows = watchTimeline(grid, timeline,
        (firstRow, lastRow, firstColumn, lastColumn) => callDotNet(events, 'OnWindow', firstRow, lastRow, firstColumn,
            lastColumn));

    // A render can show another period in the same cells, or other timeline rows and columns, so focus moves to the
    // cell the keys asked for, the tab stop stays on one drawn cell, and a selection shows only on its own day.
    const renders = new MutationObserver(() => {
        const focused = page.activeElement;
        if (standIn && focused !== standIn) {
            [intended, standIn] = [null, null];
        }

        if (intended) {
            const cell = 'row' in intended ? timeline.cellAt(intended.row, timeline.columnAt(intended))
                : nearestAt(intended.date, intended.slot, intended.resource);
            if (cell) {
                standIn = slotOf(cell) === intended.slot ? null : cell;
                intended = standIn && intended;
                // Moving the tab stop runs this again, so a slot that already stands in is left alone.
                if (cell !== focused || !standIn) {
                    focusCell(cell);
                }
            }
        } else if (inGrid && focused === page.body && current && !current.isConnected
            && grid.dataset.firstSlot !== undefined && (!timeline.isOn() || isLeftOut(slotOf(current)))) {
            // The hours can narrow under the slot that had focus, as when the event that showed them is removed.
            nearestAt(current.dataset.date, slotOf(current), current.dataset.resource)?.focus();
        }

        const keep = current?.isConnected && grid.contains(current) ? current
            : /** @type {HTMLElement | null} */ (grid.querySelector('[data-home]')
                ?? grid.querySelector('[role="gridcell"]'));
        const stops = grid.querySelectorAll('[role="gridcell"][tabindex="0"]');
        if (keep && (stops.length !== 1 || stops[0] !== keep)) {
            setStop(keep);
        }

        mark();
    });
    renders.observe(grid, { subtree: true, childList: true, attributes: true,
        attributeFilter: ['data-date', 'data-slot', 'data-home', 'tabindex'] });

    const moves = attachMoves(grid, events, timeline);
    // Only .NET holds this script's handle, so the Playwright driver dispatches a DOM event to ask where a timeline
    // event is.
    const onFindEvents = event => event.detail.found(callDotNet(events, 'FindEvents', event.detail.text));
    grid.addEventListener('tb-find-events', onFindEvents);
    grid.addEventListener('keydown', onKeyDown);
    grid.addEventListener('pointerdown', onPointerDown);
    grid.addEventListener('click', onClick);
    grid.addEventListener('focusin', onFocusIn);
    grid.addEventListener('focusout', onFocusOut);
    page.addEventListener('pointerdown', onPagePointerDown);

    // The grid opens scrolled to the working day under the sticky row of day headers, with the label that sits on its
    // first line shown in full.
    const start = /** @type {HTMLElement | null} */ (grid.querySelector(`[data-slot="${grid.dataset.workFirst}"]`));
    const head = /** @type {HTMLElement | null} */ (grid.querySelector('[role="columnheader"]'));
    const scroller = /** @type {HTMLElement} */ (grid.parentElement);
    if (start && head && !timeline.isOn()) {
        const label = start.closest('[role="row"]')?.querySelector('[role="rowheader"]');
        const above = label ? Math.max(0, start.getBoundingClientRect().top - label.getBoundingClientRect().top) : 0;
        scroller.scrollTop = start.getBoundingClientRect().top - grid.getBoundingClientRect().top - head.offsetHeight
            - above;
    }

    // Scroll padding keeps what scrolls into view clear of the headings and times that stay over the grid's edges.
    // Watching the grid is enough, since its size changes with theirs and with the view.
    const edges = watchSizes(() => {
        const corners = /** @type {HTMLElement[]} */ ([...grid.querySelectorAll('.tb-scheduler__corner')]);
        scroller.style.scrollPaddingBlockStart = `${corners.reduce((sum, corner) => sum + corner.offsetHeight, 0)}px`;
        scroller.style.scrollPaddingInlineStart = `${corners[0]?.offsetWidth ?? 0}px`;
    });
    edges.observe(grid);

    return keepHandle(grid, {
        dispose() {
            edges.disconnect();
            moves.dispose();
            windows.dispose();
            renders.disconnect();
            grid.removeEventListener('tb-find-events', onFindEvents);
            grid.removeEventListener('keydown', onKeyDown);
            grid.removeEventListener('pointerdown', onPointerDown);
            grid.removeEventListener('click', onClick);
            grid.removeEventListener('focusin', onFocusIn);
            grid.removeEventListener('focusout', onFocusOut);
            page.removeEventListener('pointerdown', onPagePointerDown);
            endDrag();
        },
    });
}
