import { createPointerDrag } from './pointer-drag.js';
import { isComposing } from './composing.js';
import { asciiNumber } from './digits.js';
import { textParts } from './dotnet-call.js';
import { firstTabbable } from './focus-scope.js';
import { frames, viewOf, watchSizes } from './pages.js';
import { markScrollEdges } from './scroll-edges.js';
import { matchesShortcut, parseShortcut } from './shortcuts.js';
import { isCutOff } from './tooltip.js';
import { keepHandle } from './handles.js';
import { pressedLast, userActions } from './pointer-origin.js';

const resizeShortcut = parseShortcut('Alt+R');

// Inputs that act on Enter themselves, as a button does, so the grid leaves their Enter alone.
const actOnEnter = new Set(['button', 'color', 'file', 'image', 'reset', 'submit']);

// Inputs whose value Enter doesn't commit, since it isn't typed.
const untyped = new Set(['checkbox', 'radio', 'range']);

// Canceling a key also cancels the change event that commits a field's typed text, so this sends one itself.
const cancelAndCommit = (event, input) => {
    event.preventDefault();
    event.tbGridGuarded = true;
    if (input.localName === 'textarea' || input.localName === 'input' && !untyped.has(input.type)) {
        input.dispatchEvent(new Event('change', { bubbles: true }));
    }
};

// Cut-off text takes Tab only in a table without cell navigation, so it never counts as a control of its cell.
const focusable = 'a[href], button, input, select, textarea, [tabindex]:not([data-part=cell-text]), '
    + '[contenteditable="true"]';

// Controls that Enter or Space operates without the arrow keys; a cell holding just one hands focus to it. A menu's
// button, a toolbar's buttons and a row's move handle use the arrow keys, so their cells keep focus, but a button
// opening a dialog doesn't.
const takesCellFocus = element => [null, 'false', 'dialog'].includes(element.getAttribute('aria-haspopup'))
    && !element.closest('[data-part=handle], [role=toolbar]') && (['button', 'a'].includes(element.localName)
        || element.localName === 'input' && ['checkbox', 'radio', 'button'].includes(element.type));

// The row height to assume when no rows are drawn to measure.
const fallbackRowHeight = 40;

// The row of column headers, under any rows of group headings, even before the grid has any columns.
const headerRowOf = table => [...table.tHead.rows].find(row => row.dataset.part !== 'bands');

// A virtualized grid keeps the rows being added in a body of their own, above the body of the rows it draws.
const addedBodyOf = table => table.querySelector(':scope > tbody[data-part=new-rows]');
const rowsBodyOf = table => table.tBodies[table.tBodies.length - 1];
const bodyRowsOf = table => [...table.tBodies].flatMap(body => [...body.rows]);
// The rows above those a virtualized grid draws, and how tall they are: its header and the rows being added.
const rowsAboveOf = table => table.tHead.rows.length + (addedBodyOf(table)?.rows.length ?? 0);
const heightAboveOf = table => table.tHead.offsetHeight + (addedBodyOf(table)?.offsetHeight ?? 0);

// A table's rows that hold cells, leaving out a virtualized grid's spacers and the rows it hides.
const linesOf = table => [...table.rows].filter(row => row.cells.length > 0 && !row.hasAttribute('aria-hidden'));
const isGridRole = table => ['grid', 'treegrid'].includes(table.getAttribute('role'));
const selectsMany = table => table.dataset.selection === 'multiple';
const extendTo = (row, from) => row.dispatchEvent(new CustomEvent('tb-row-extend', { bubbles: true, detail: from }));

// A row a merged cell above covers is narrower than the header row by the cells it leaves out.
const widthOf = row => [...row.cells].reduce((sum, cell) => sum + cell.colSpan, 0);
const isCovered = row => widthOf(row) < widthOf(headerRowOf(row.closest('table')));

// The merged cell from a row above that spans down over this row's place in a column.
const coverOf = (row, key) => {
    for (let above = row.previousElementSibling, gap = 1; above?.dataset.part === 'row';
        above = above.previousElementSibling, gap++) {
        const cell = [...above.cells].find(one => one.dataset.column === key);
        if (cell) {
            return cell.rowSpan > gap ? cell : null;
        }
    }

    return null;
};

// A row's cell in a column, or the merged cell that covers its place there.
const cellIn = (row, key) => key == null ? null : [...row.cells].find(one => one.dataset.column === key)
    ?? (isCovered(row) ? coverOf(row, key) : null);

// A row's cells across, with the merged cells of the rows above in the places they cover.
const cellsOf = row => {
    const cells = [...row.cells];
    if (!isCovered(row)) {
        return cells;
    }

    let at = 0;
    return [...headerRowOf(row.closest('table')).cells].flatMap(header => {
        const key = header.dataset.column;
        if (key && cells[at]?.dataset.column !== key) {
            return coverOf(row, key) ?? [];
        }

        return cells[at++] ?? [];
    });
};

// The column a cell starts at, counting the cells before it that span several.
const startOf = cell => {
    const cells = cellsOf(cell.parentElement);
    return cells.slice(0, cells.indexOf(cell)).reduce((sum, other) => sum + other.colSpan, 0);
};

const cellAt = (row, column) => {
    const cells = cellsOf(row);
    let end = 0;
    return cells.find(cell => (end += cell.colSpan) > column) ?? cells.at(-1);
};

// A grid that draws only the columns in view keeps its unpinned columns' keys and widths on the table. They start where
// the first spacer does, after the columns pinned at the start.
const drawsColumnsInView = table => table.hasAttribute('data-virtual-columns');
const unpinnedKeys = table => JSON.parse(table.dataset.columnKeys ?? '[]');
const unpinnedWidths = table => (table.dataset.columnWidths ?? '').split(',').filter(Boolean).map(Number);
// Measured from the inline start, which is the right edge in a right-to-left grid.
const unpinnedStart = table => {
    const spacer = headerRowOf(table).querySelector(':scope > [data-part=column-spacer]');
    if (!spacer) {
        return 0;
    }

    return getComputedStyle(table).direction === 'rtl' ? table.offsetWidth - spacer.offsetLeft - spacer.offsetWidth
        : spacer.offsetLeft;
};
const isSpacer = cell => cell?.dataset.part === 'column-spacer';

// The first and last unpinned columns the box shows, by place among them.
const columnsInView = (table, scroll) => {
    const widths = unpinnedWidths(table);
    // A right-to-left box scrolls into negative values, so the distance from the inline start is what counts.
    const left = Math.abs(scroll.scrollLeft);
    const right = left + scroll.clientWidth;
    let [x, first, last] = [unpinnedStart(table), -1, widths.length - 1];
    for (let at = 0; at < widths.length; at++) {
        if (first < 0 && x + widths[at] > left) {
            first = at;
        }

        if (x >= right) {
            last = Math.max(at - 1, 0);
            break;
        }

        x += widths[at];
    }

    return [Math.max(first, 0), last];
};

// A spreadsheet pastes either tab-separated lines, with a field that holds a tab, line break or quote put in quotes, or
// an HTML table.
const tsvField = text => /[\t\r\n"]/.test(text) ? `"${text.replaceAll('"', '""')}"` : text;
const escapeHtml = text => text.replace(/[&<>"]/g, letter =>
    ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[letter]);
const copyRows = (rows, page) => {
    const text = rows.map(row => row.map(tsvField).join('\t')).join('\r\n');
    const html = `<table>${rows.map(row => `<tr>${row.map(cell => `<td>${escapeHtml(cell)}</td>`).join('')}</tr>`)
        .join('')}</table>`;
    const fill = event => {
        event.clipboardData.setData('text/plain', text);
        event.clipboardData.setData('text/html', html);
        event.preventDefault();
    };
    // Some browsers copy only with something selected, so a hidden node holds the text while the copy runs.
    const holder = document.createElement('span');
    holder.className = 'tb-visually-hidden';
    holder.textContent = text || ' ';
    page.body.append(holder);
    const selection = page.getSelection();
    selection.selectAllChildren(holder);
    document.addEventListener('copy', fill, { capture: true });
    try {
        page.execCommand('copy');
    } finally {
        document.removeEventListener('copy', fill, { capture: true });
        selection.removeAllRanges();
        holder.remove();
    }
};

// In a table without cell navigation no cell takes focus, so text its column cuts off is a tab stop of its own, which
// shows its tooltip. The rows drawn are measured together, in the frame after they or the columns change.
function keepTextStops(table) {
    const measured = new WeakSet();
    const measure = () => {
        // A grid has data-show-delay only when a column has MaxLines.
        if (!('showDelay' in table.dataset)) {
            return;
        }

        [table, ...headerRowOf(table).cells].filter(part => !measured.has(part)).forEach(part => {
            measured.add(part);
            sizes.observe(part);
        });
        const isPlain = !isGridRole(table);
        const texts = [...table.querySelectorAll('[data-part=cell-text]')]
            .filter(text => text.closest('table') === table);
        // All are measured before any changes, so the page is laid out once.
        const changed = texts.map(text => (isPlain && isCutOff(text)) !== text.hasAttribute('tabindex'));
        texts.filter((_, at) => changed[at]).forEach(text => {
            if (text.hasAttribute('tabindex')) {
                text.removeAttribute('tabindex');
            } else {
                text.tabIndex = 0;
            }
        });
    };
    const frame = frames(table, measure);
    const sizes = watchSizes(frame.request);
    // A tooltip that comes and goes inside a text changes nothing.
    const changes = new MutationObserver(records => {
        if (records.some(({ target }) => !(/** @type {Element} */ (target)).closest?.('[data-part=cell-text]'))) {
            frame.request();
        }
    });
    changes.observe(table, { childList: true, characterData: true, subtree: true,
        attributeFilter: ['role', 'data-show-delay'] });
    measure();
    return () => {
        frame.cancel();
        sizes.disconnect();
        changes.disconnect();
    };
}

// With rows that move, the grid is ready only once their reordering is wired too, and the server says so through
// setReady.
export function createDataGrid(table, waitForReorder) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!table) {
        return null;
    }

    // A checkbox can't show "some" from markup alone, so data-mixed sets it.
    const syncMixed = () => table.querySelectorAll('input[type="checkbox"][data-part="select-all"]')
        .forEach(box => { box.indeterminate = box.hasAttribute('data-mixed'); });
    const observer = new MutationObserver(syncMixed);
    observer.observe(table, { attributes: true, subtree: true, attributeFilter: ['data-mixed'] });
    syncMixed();

    // A pinned cell sticks just after the cells pinned before it on its side, so their widths are measured into the
    // variables its style reads, numbered from that side. Scroll padding as wide as the pinned cells, and as tall as
    // the header, rows being added and totals row that stay in view, keeps a focused cell or a row scrolled to from
    // landing under them.
    const headers = headerRowOf(table);
    const scroll = table.parentElement;
    const grid = scroll.parentElement;
    const measurePins = () => {
        const place = (cells, name) => cells.reduce((offset, cell, slot) => {
            table.style.setProperty(`--_tb-data-grid-pin-${name}${slot}`, `${offset}px`);
            return offset + cell.getBoundingClientRect().width;
        }, 0);
        const cells = [...headers.cells];
        const start = place(cells.filter(cell => cell.dataset.pinned === 'start'), '');
        const end = place(cells.filter(cell => cell.dataset.pinned === 'end').reverse(), 'end-');
        const padding = start || end ? `${start}px ${end}px` : '';
        if (scroll.style.scrollPaddingInline !== padding) {
            scroll.style.scrollPaddingInline = padding;
        }

        const scrolls = scroll.parentElement.classList.contains('tb-data-grid--scrolls');
        const head = `${table.tHead.getBoundingClientRect().height}px`;
        // Where a reloading grid's bar runs, under the header.
        if (scroll.style.getPropertyValue('--_tb-data-grid-header-size') !== head) {
            scroll.style.setProperty('--_tb-data-grid-header-size', head);
        }

        const top = scrolls ? `${heightAboveOf(table)}px` : '';
        if (scroll.style.scrollPaddingBlockStart !== top) {
            scroll.style.scrollPaddingBlockStart = top;
        }

        // A totals row kept in view needs padding too; adding one resizes the watched table, so this runs again.
        const bottom = scrolls && table.tFoot ? `${table.tFoot.getBoundingClientRect().height}px` : '';
        if (scroll.style.scrollPaddingBlockEnd !== bottom) {
            scroll.style.scrollPaddingBlockEnd = bottom;
        }

        // A filling grid is at least as tall as its toolbar, its pager and its rows' box at that box's minimum height,
        // so in a short container none of them spills out over what follows.
        if (grid.classList.contains('tb-data-grid--fill')) {
            const parts = [...grid.children].filter(child => ['static', 'relative', 'sticky']
                .includes(getComputedStyle(child).position) && child.getClientRects().length > 0);
            const { paddingBlockEnd, borderBlockEndWidth } = getComputedStyle(grid);
            const extent = Math.max(...parts.map(part => part.getBoundingClientRect().bottom))
                - grid.getBoundingClientRect().top + parseFloat(paddingBlockEnd) + parseFloat(borderBlockEndWidth);
            const least = `${extent - scroll.getBoundingClientRect().height
                + parseFloat(getComputedStyle(scroll).minBlockSize)}px`;
            if (grid.style.getPropertyValue('--_tb-data-grid-fill-size') !== least) {
                grid.style.setProperty('--_tb-data-grid-fill-size', least);
            }
        }
    };
    // The box is a stop for Tab only when keys have something to scroll and cell navigation doesn't scroll it for them.
    const syncScrollStop = () => {
        const stop = !isGridRole(table)
            && (scroll.scrollWidth > scroll.clientWidth || scroll.scrollHeight > scroll.clientHeight);
        if (stop) {
            scroll.setAttribute('tabindex', '0');
        } else {
            scroll.removeAttribute('tabindex');
        }

        // A region needs a name, and a grid's AriaLabel is optional.
        const name = stop ? table.getAttribute('aria-label') : null;
        if (name) {
            scroll.setAttribute('role', 'region');
            scroll.setAttribute('aria-label', name);
        } else {
            scroll.removeAttribute('role');
            scroll.removeAttribute('aria-label');
        }
    };
    const resizes = watchSizes(() => {
        measurePins();
        syncScrollStop();
    });
    const watchPins = () => {
        resizes.disconnect();
        [...headers.cells].filter(cell => cell.dataset.pinned).forEach(cell => resizes.observe(cell));
        resizes.observe(scroll);
        resizes.observe(table);
        // A toolbar that wraps, or a part the grid adds, such as a refused delete's message, changes what a filling
        // grid holds.
        [...grid.children].filter(child => child !== scroll).forEach(child => resizes.observe(child));
        // The header always reports its size, so the padding is measured again even when nothing is left pinned.
        resizes.observe(table.tHead);
    };
    const names = new MutationObserver(syncScrollStop);
    names.observe(table, { attributes: true, attributeFilter: ['role', 'aria-label'] });
    // A failed load's Retry goes with its row as the loading row takes its place, and that row goes in turn as the load
    // ends; so does a control in the empty row. Cell navigation brings focus that fell to the page back to the rows.
    // Without it, the table holds focus while a load runs, then gives it to the first row's first control, such as
    // Retry again, or keeps it if there's none.
    const body = rowsBodyOf(table);
    let statusFocus = null;
    let holding = false;
    const noteStatusFocus = event => {
        statusFocus = event.target.closest('tr.tb-data-grid__status') ? event.target : null;
    };
    // Focus that moves on leaves its element in the page; focus that goes with its row doesn't.
    const leaveStatusFocus = event => {
        const left = event.target;
        if (left === table) {
            holding = false;
        }

        queueMicrotask(() => {
            if (left === statusFocus && left.isConnected) {
                statusFocus = null;
            }
        });
    };
    const statusRows = new MutationObserver(() => {
        const page = table.ownerDocument;
        const fell = !!statusFocus && !statusFocus.isConnected
            && (!page.activeElement || page.activeElement === page.body);
        const keepsHold = holding && page.activeElement === table;
        if (isGridRole(table) || (!fell && !keepsHold)) {
            return;
        }

        statusFocus = null;
        const row = body.querySelector(':scope > tr:is(.tb-data-grid__status, [data-part="row"])');
        const control = row && firstTabbable(row);
        holding = !control && !!row?.classList.contains('tb-data-grid__status');
        if (control) {
            control.focus();
        } else if (fell) {
            // The grid's cells give up any tab stop they're given, so the table holds focus instead.
            if (!table.hasAttribute('tabindex')) {
                table.tabIndex = -1;
                table.addEventListener('blur', () => table.removeAttribute('tabindex'), { once: true });
            }

            table.focus();
        }
    });
    statusRows.observe(body, { childList: true });
    table.addEventListener('focusin', noteStatusFocus);
    table.addEventListener('focusout', leaveStatusFocus);
    // With SelectionFollowsFocus, focus coming into one of this grid's own unselected rows selects it; a nested grid
    // handles its own. A press on a control in a row counts too, since Safari and Firefox on macOS don't focus a
    // pressed button or link.
    const selectRowOf = target => {
        const row = target.closest('tr.tb-data-grid__row');
        if (table.hasAttribute('data-selection-follows-focus') && row?.closest('table') === table
            && !row.hasAttribute('data-selected')) {
            row.dispatchEvent(new CustomEvent('tb-row-focus', { bubbles: true }));
        }
    };
    const selectFocusedRow = event => selectRowOf(event.target);
    const selectPressedRow = event => {
        const control = event.target.closest(focusable);
        if (control?.closest('tr.tb-data-grid__row')) {
            selectRowOf(control);
        }
    };
    table.addEventListener('focusin', selectFocusedRow);
    table.addEventListener('pointerdown', selectPressedRow);
    // Pinned columns stay in view whatever is past them, so the side they cover shows no fade.
    const edges = markScrollEdges(scroll, () => ({
        start: !!headers.querySelector('[data-pinned="start"]'), end: !!headers.querySelector('[data-pinned="end"]'),
    }));
    // Changes inside a header, such as its filter menu opening, leave the pins alone. Blazor rewrites the scroll
    // box's style when the grid's height changes, which drops its padding, and the grid's style when its Style
    // changes, which drops its measured minimum. A part the grid adds is watched too.
    const columns = new MutationObserver(changes => {
        if (changes.some(change => change.target === headers || change.attributeName === 'data-pinned'
            || (change.target === grid && change.type === 'childList'))) {
            watchPins();
            edges.sync();
        } else if (changes.some(change => change.target === scroll || change.target === grid)) {
            measurePins();
            syncScrollStop();
        }
    });
    columns.observe(headers, { childList: true, subtree: true, attributeFilter: ['data-pinned'] });
    columns.observe(scroll, { attributeFilter: ['style'] });
    columns.observe(grid, { childList: true, attributeFilter: ['style'] });
    watchPins();
    const stopKeepingTextStops = keepTextStops(table);

    const rowHeight = () => {
        const rows = [...rowsBodyOf(table).rows].filter(row => row.dataset.part === 'row');
        return rows.reduce((sum, row) => sum + row.getBoundingClientRect().height, 0) / rows.length || 0;
    };

    // Drawing a row can take a trip to the server, so this waits up to five seconds for it to appear, calling missed
    // each time the rows change without it. Meanwhile the table carries data-scrolling, so a test's helpers leave the
    // grid to draw the rows it asked for.
    let waits = 0;
    const waitFor = (find, missed) => find() ?? new Promise(resolve => {
        waits++;
        table.dataset.scrolling = '';
        const done = () => {
            watch.disconnect();
            clearTimeout(timer);
            if (--waits === 0) {
                delete table.dataset.scrolling;
            }

            resolve(find());
        };
        const watch = new MutationObserver(() => find() ? done() : missed?.());
        const timer = setTimeout(done, 5000);
        watch.observe(rowsBodyOf(table), { childList: true, subtree: true, attributeFilter: ['data-key'] });
    });

    // Scrolls a virtualized grid's row, counted from 0 below the header, to the top of the box, working out the distance
    // from the first row drawn.
    const aimAt = index => {
        const anchor = [...rowsBodyOf(table).rows].find(other => other.hasAttribute('aria-rowindex'));
        if (!anchor) {
            return;
        }

        const away = rowsAboveOf(table) + index + 1 - Number(anchor.getAttribute('aria-rowindex'));
        scroll.scrollTop += anchor.getBoundingClientRect().top - scroll.getBoundingClientRect().top
            - heightAboveOf(table) + away * rowHeight();
    };

    // Until Virtualize measures its rows it spaces those it hasn't drawn by its own guess at their height, so a jump can
    // land short of the row. Each time rows are drawn without it, the grid aims again, up to ten times, while the caller
    // still wants the row. A later jump, or the person scrolling or clicking anywhere, stops it and is reported as left:
    // focusing a row can scroll the page, leaving the pointer off the box while its wheel still scrolls it.
    let jumps = 0;
    const reach = async (find, index, wanted) => {
        const jump = ++jumps;
        let tries = 0;
        let touched = false;
        const touch = () => touched = true;
        const inputs = ['wheel', 'touchstart', 'pointerdown'];
        const page = table.ownerDocument;
        inputs.forEach(name => page.addEventListener(name, touch, { capture: true, passive: true }));
        aimAt(index);
        const row = await waitFor(find, () => {
            if (!touched && jump === jumps && wanted() && tries++ < 10) {
                aimAt(index);
            }
        });
        inputs.forEach(name => page.removeEventListener(name, touch, { capture: true }));
        return { row, left: touched || jump !== jumps };
    };

    // Virtualize can measure rows after a jump and redraw them elsewhere, so a row scrolled to is kept in view until
    // the rows settle, the person scrolls or clicks anywhere or presses a key in the box, or another row is asked for, at
    // most five seconds.
    // Each time the row is drawn again, redrawn gets it.
    let stopKeeping = () => {};
    let scrolls = 0;
    const keepInView = (find, index, redrawn) => {
        stopKeeping();
        const place = () => {
            const row = find();
            if (row) {
                row.scrollIntoView({ block: 'nearest' });
                redrawn?.(row);
            } else {
                aimAt(index);
            }
        };
        const inputs = ['wheel', 'touchstart', 'pointerdown'];
        const page = table.ownerDocument;
        let quiet;
        const stop = () => {
            watch.disconnect();
            clearTimeout(quiet);
            clearTimeout(limit);
            scroll.removeEventListener('keydown', stop);
            inputs.forEach(name => page.removeEventListener(name, stop, { capture: true }));
            if (stopKeeping === stop) {
                stopKeeping = () => {};
            }
        };
        const limit = setTimeout(stop, 5000);
        const settle = () => {
            clearTimeout(quiet);
            quiet = setTimeout(stop, 1000);
        };
        const watch = new MutationObserver(() => {
            place();
            settle();
        });
        watch.observe(rowsBodyOf(table), { childList: true, subtree: true, attributeFilter: ['data-key', 'style'] });
        scroll.addEventListener('keydown', stop, { passive: true });
        inputs.forEach(name => page.addEventListener(name, stop, { capture: true, passive: true }));
        stopKeeping = stop;
        settle();
    };

    const navigation = createCellNavigation(table, scroll, rowHeight, waitFor, reach, keepInView,
        () => reportAfterReveal());

    // The server draws only the unpinned columns the box shows, so tell it which those are whenever they differ from
    // the ones it last drew.
    let sentWindow = '';
    let sentRem = 0;
    const reportColumnWindow = () => {
        if (!drawsColumnsInView(table) || unpinnedWidths(table).length === 0 || navigation.revealing()) {
            return;
        }

        const [first, last] = columnsInView(table, scroll);
        const shown = `${first},${last}`;
        const remPixels = parseFloat(getComputedStyle(table.ownerDocument.documentElement).fontSize);
        if ((shown !== table.dataset.columnWindow && shown !== sentWindow) || remPixels !== sentRem) {
            sentWindow = shown;
            sentRem = remPixels;
            table.dispatchEvent(new CustomEvent('tb-column-window', { bubbles: true,
                detail: { first, last, remPixels } }));
        }
    };
    const windowFrame = frames(table, reportColumnWindow);
    const onHorizontalScroll = () => windowFrame.request();
    // A reveal draws only the columns around its own, so once it ends the box's window is sent again, even when it's
    // the one sent last.
    const reportAfterReveal = () => {
        sentWindow = '';
        onHorizontalScroll();
    };
    scroll.addEventListener('scroll', onHorizontalScroll, { passive: true });
    const windowWidths = new MutationObserver(reportColumnWindow);
    windowWidths.observe(table, { attributes: true, attributeFilter: ['data-column-widths', 'data-virtual-columns'] });
    const windowResizes = watchSizes(onHorizontalScroll);
    windowResizes.observe(scroll);

    // A resize reports every column's width, so the columns the user didn't touch keep the widths they have.
    const columnHeaders = () => [...headers.cells].filter(cell => cell.dataset.column);
    const minWidth = cell => parseFloat(getComputedStyle(cell).minInlineSize) || 0;
    const reportWidths = (changed, width) => {
        const widths = Object.fromEntries(columnHeaders().map(cell => [cell.dataset.column,
            cell === changed ? Math.max(width, minWidth(cell)) : cell.getBoundingClientRect().width]));
        table.dispatchEvent(new CustomEvent('tb-column-widths', { bubbles: true, detail: { widths } }));
    };

    // The widest of these cells' content on one line, plus each cell's own padding and border. A copy of each cell's
    // content is measured out of the flow, so the cells don't move; every copy goes in before any is read, so the page
    // lays out once. A copy has no ids or names, since a checked radio that joins its group unchecks the original.
    const widestOnOneLine = cells => {
        const probes = cells.map(cell => {
            const probe = document.createElement('div');
            probe.style.cssText =
                'position: absolute; visibility: hidden; inline-size: max-content; white-space: nowrap';
            probe.append(...[...cell.childNodes].map(node => node.cloneNode(true)));
            probe.querySelectorAll('[id], [name]').forEach(element => {
                element.removeAttribute('id');
                element.removeAttribute('name');
            });
            cell.append(probe);
            return probe;
        });
        const widths = cells.map((cell, at) => {
            const style = getComputedStyle(cell);
            return probes[at].getBoundingClientRect().width + parseFloat(style.paddingInlineStart)
                + parseFloat(style.paddingInlineEnd) + parseFloat(style.borderInlineStartWidth)
                + parseFloat(style.borderInlineEndWidth);
        });
        probes.forEach(probe => probe.remove());
        return Math.ceil(Math.max(...widths));
    };

    // A grid with group headings sizes its columns through its <col>s too, since a fixed table reads its first row.
    const setWidth = (header, width) => {
        header.style.width = width;
        const column = [...table.querySelectorAll(':scope > colgroup > col')]
            .find(col => col.dataset.column === header.dataset.column);
        column?.style.setProperty('width', width);
    };

    const edgeOf = event => {
        const edge = event.target.closest?.('[data-part=resize]');
        return edge?.closest('table') === table ? edge : null;
    };

    // A drag fixes every column at its width as it first moves, so only the dragged edge moves while it lasts, and a
    // press that doesn't move, as in a double-click, changes nothing. Only the pointer that started a drag moves or
    // ends it, and another press meanwhile doesn't start one.
    let drag = null;
    const startResize = event => {
        const edge = edgeOf(event);
        if (!edge || event.button !== 0 || drag?.edge.hasPointerCapture(drag.pointer)) {
            return;
        }

        event.preventDefault();
        const cell = edge.closest('th');
        const rtl = getComputedStyle(table).direction === 'rtl';
        drag = { pointer: event.pointerId, cell, edge, x: event.clientX, width: cell.getBoundingClientRect().width, rtl,
            moved: false };
        edge.setPointerCapture(event.pointerId);
        edge.setAttribute('data-dragging', '');
    };
    const moveResize = event => {
        if (event.pointerId !== drag?.pointer || !drag.moved && event.clientX === drag.x) {
            return;
        }

        if (!drag.moved) {
            drag.moved = true;
            const widths = columnHeaders().map(other => [other, other.getBoundingClientRect().width]);
            widths.forEach(([other, width]) => setWidth(other, `${width}px`));
            table.classList.add('tb-data-grid__table--fixed');
        }

        const delta = (event.clientX - drag.x) * (drag.rtl ? -1 : 1);
        setWidth(drag.cell, `${Math.max(drag.width + delta, minWidth(drag.cell))}px`);
    };
    const endResize = event => {
        if (event.pointerId === drag?.pointer) {
            const { cell, edge, moved } = drag;
            drag = null;
            edge.removeAttribute('data-dragging');
            if (moved) reportWidths(cell, cell.getBoundingClientRect().width);
        }
    };
    // Fits the column to its header and the cells drawn now, pinned rows and totals included, each on one line.
    const fitWidth = header => {
        const column = `td[data-column="${CSS.escape(header.dataset.column)}"]`;
        const cells = table.querySelectorAll(`:scope > :is(tbody, tfoot) > tr > ${column}, `
            + `:scope > thead > tr[data-part=pinned-row] > ${column}`);
        reportWidths(header, widestOnOneLine([header, ...cells]));
    };
    const fitAtEdge = event => {
        const edge = edgeOf(event);
        if (edge) fitWidth(edge.closest('th'));
    };
    table.addEventListener('pointerdown', startResize);
    table.addEventListener('pointermove', moveResize);
    table.addEventListener('pointerup', endResize);
    table.addEventListener('pointercancel', endResize);
    table.addEventListener('dblclick', fitAtEdge);

    // Alt+R on a resizable header resizes its column with the arrows; the server holds the widths and reads them out.
    let keyResized = null;
    const sendKeyResize = (cell, action, detail = {}) => table.dispatchEvent(new CustomEvent('tb-column-key-resize',
        { bubbles: true, detail: { column: cell.dataset.column, action, ...detail } }));
    const inKeyResized = element => keyResized?.contains(element) && !element.closest('[popover]');
    const startKeyResize = cell => {
        // A stacked grid hides the edges, and its columns take no widths.
        if (keyResized || !cell.querySelector(':scope > [data-part=resize]')?.checkVisibility()) {
            return;
        }

        keyResized = cell;
        const widths = Object.fromEntries(columnHeaders().map(other => [other.dataset.column,
            other.getBoundingClientRect().width]));
        sendKeyResize(cell, 'start', { widths, minWidth: minWidth(cell) });
    };
    const endKeyResize = action => {
        const cell = keyResized;
        keyResized = null;
        sendKeyResize(cell, action);
    };
    // Caught in the capture phase, so neither the cell navigation nor the header's buttons see the keys of a resize.
    const onResizeKey = event => {
        if (isComposing(event)) {
            return;
        }

        if (!keyResized) {
            const cell = event.target.closest?.('th[data-column]');
            if (matchesShortcut(event, resizeShortcut) && cell?.parentElement === headers
                && !event.target.closest('[popover]')) {
                event.preventDefault();
                startKeyResize(cell);
            }

            return;
        }

        if (!inKeyResized(event.target)) {
            return;
        }

        if (event.key === 'Tab') {
            endKeyResize('keep');
            return;
        }

        // Every other key stays with the resize, and only browser shortcuts, held with Ctrl, Cmd or Alt, still work.
        event.stopPropagation();
        if (event.ctrlKey || event.metaKey || event.altKey) {
            return;
        }

        event.preventDefault();
        if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') {
            sendKeyResize(keyResized, event.key === 'ArrowLeft' ? 'left' : 'right',
                { shiftKey: event.shiftKey, rightToLeft: getComputedStyle(table).direction === 'rtl' });
        } else if (event.key === 'Enter') {
            endKeyResize('keep');
        } else if (event.key === 'Escape') {
            endKeyResize('cancel');
        }
    };
    // Focus that leaves the header, by a click elsewhere or into its menu, keeps the width as Tab does.
    const leaveKeyResize = () => queueMicrotask(() => {
        if (keyResized && !inKeyResized(table.ownerDocument.activeElement)) {
            endKeyResize('keep');
        }
    });
    // A drag of the edge takes over from the keys.
    const keepBeforeDrag = event => {
        if (keyResized && event.target.closest?.('[data-part=resize]')) {
            endKeyResize('keep');
        }
    };
    table.addEventListener('keydown', onResizeKey, { capture: true });
    table.addEventListener('focusout', leaveKeyResize);
    table.addEventListener('pointerdown', keepBeforeDrag, { capture: true });

    // A dragged header moves its column among those pinned to its side, and Escape puts it back.
    let carried = null;
    let carriedX = 0;
    const sideOf = cell => columnHeaders().filter(other => other.dataset.pinned === cell.dataset.pinned);
    const passed = (x, cell) => {
        const box = cell.getBoundingClientRect();
        const middle = box.left + box.width / 2;
        return getComputedStyle(table).direction === 'rtl' ? x < middle : x > middle;
    };
    const clearDrop = () =>
        table.querySelectorAll('thead th[data-drop]').forEach(cell => cell.removeAttribute('data-drop'));
    const others = () => sideOf(carried).filter(other => other !== carried);
    const markDrop = () => {
        clearDrop();
        const rest = others();
        const at = rest.filter(other => passed(carriedX, other)).length;
        if (rest.length > 0) {
            (rest[at] ?? rest.at(-1)).setAttribute('data-drop', at < rest.length ? 'before' : 'after');
        }
    };
    const putDown = () => {
        clearDrop();
        carried?.removeAttribute('data-moving');
    };
    const reportOrder = () => {
        const side = sideOf(carried);
        const rest = others();
        rest.splice(rest.filter(other => passed(carriedX, other)).length, 0, carried);
        const keys = columnHeaders().map(other => other.dataset.column);
        const order = keys.map(key => side.some(other => other.dataset.column === key)
            ? rest.shift().dataset.column : key);
        if (order.some((key, at) => key !== keys[at])) {
            table.dispatchEvent(new CustomEvent('tb-column-order', { bubbles: true, detail: { order } }));
        }
    };
    const columnDrag = createPointerDrag(table, {
        itemSelector: 'thead th[data-column]',
        ignoreSelector: '[data-part=resize], [data-part=column-menu], [data-part=filter-menu], input',
        ownsPress: target => target.closest('table') === table && table.hasAttribute('data-reorder-columns') && !drag,
        scrolls: false,
        onStart: cell => {
            carried = cell;
            cell.setAttribute('data-moving', '');
        },
        onMove: event => {
            carriedX = event.clientX;
            markDrop();
        },
        onDrop: () => {
            putDown();
            reportOrder();
            carried = null;
        },
        onCancel: () => {
            putDown();
            carried = null;
        },
    });

    // Enter in a filter's input mustn't also submit a page's form around the grid. An Enter a widget already canceled,
    // such as an autocomplete choosing an option, is left to the widget.
    const keepPageFormUnsubmitted = event => {
        const input = event.target;
        if (event.key !== 'Enter' || isComposing(event) || event.defaultPrevented
            || input.localName !== 'input' || actOnEnter.has(input.type)
            || !input.closest('.tb-data-grid__filters, .tb-data-grid__filter-form, .tb-data-grid__editor, '
                + '.tb-data-grid__search')) {
            return;
        }

        cancelAndCommit(event, input);
    };
    // A form's fields sit in a dialog beside the table, inside the grid, so the guards listen on the grid.
    const gridRoot = table.closest('[data-part=grid]') ?? table;
    gridRoot.addEventListener('keydown', keepPageFormUnsubmitted);

    // Escape that ends a cell's edit is marked used, so a dialog around the grid stays open; one a field has already
    // used, such as a select closing its list, is already marked.
    const keepEscapeInEdit = event => {
        if (event.key === 'Escape' && !event.defaultPrevented && !isComposing(event) && !ownKey(event)
            && event.target.closest?.('.tb-data-grid__editor, .tb-data-grid__row-actions')) {
            event.preventDefault();
            event.tbGridGuarded = true;
        }
    };
    gridRoot.addEventListener('keydown', keepEscapeInEdit);

    // A key in a field's popup, such as a picker's calendar, or Enter on a field's own button belongs to the field.
    const ownKey = event => Boolean(event.target.closest?.('.tb-data-grid__editor [popover]')
        || (event.key === 'Enter' && event.target.closest?.('.tb-data-grid__editor button')));

    // Only Enter and Escape reach a cell's edit, saying whether its field used the key; the grid's own guards don't
    // count. Blazor listens on the document, so the window hears the key after a field's handlers have run. A form's
    // fields sit in a dialog beside the table, inside the grid.
    const ownsEdit = edit => edit?.closest('table') === table || (edit?.closest('[data-part=form]')
        && edit.closest('[data-part=grid]') === table.closest('[data-part=grid]'));
    const sendEditKey = event => {
        const edit = event.target.closest?.('.tb-data-grid__editor, .tb-data-grid__row-actions');
        if ((event.key === 'Enter' || event.key === 'Escape') && ownsEdit(edit) && !ownKey(event)) {
            edit.dispatchEvent(new CustomEvent('tb-edit-key', {
                bubbles: true,
                detail: {
                    key: event.key,
                    isComposing: isComposing(event),
                    handled: event.defaultPrevented && !event.tbGridGuarded,
                },
            }));
        }
    };
    window.addEventListener('keydown', sendEditKey);

    // Pressing an option in a cell's field would take focus from the field, which saves the edit before the click
    // arrives.
    const keepEditFocused = event => {
        if (event.target.closest?.('[data-part=editor] [role=listbox]')) {
            event.preventDefault();
        }
    };
    table.addEventListener('pointerdown', keepEditFocused);

    // Shift on a row selects a range, not the text it crosses. Canceling the selection, not the press, leaves focus to
    // move as usual, and editable text keeps its own.
    let pressedWithShift = false;
    const notePress = event => pressedWithShift = event.shiftKey;
    const endPress = () => pressedWithShift = false;
    const keepTextUnselected = event => {
        const target = event.target.nodeType === Node.ELEMENT_NODE ? event.target : event.target.parentElement;
        if (pressedWithShift && table.hasAttribute('data-row-click-selects') && target.closest('table') === table
            && target.closest('tr')?.dataset.part === 'row' && !target.closest('[contenteditable]')) {
            event.preventDefault();
        }
    };
    // A Shift+click on a box goes through the range, since its own toggle would turn off a box already in the range.
    // The range waits for the click to finish, since canceling it would undo a render that came during it.
    const extendFromBox = event => {
        if (event.shiftKey && selectsMany(table) && event.target.matches?.('tr[data-part=row] [data-part=select] input')
            && event.target.closest('table') === table) {
            event.preventDefault();
            setTimeout(() => extendTo(event.target.closest('tr'), null));
        }
    };
    table.addEventListener('mousedown', notePress);
    document.addEventListener('mouseup', endPress);
    table.addEventListener('selectstart', keepTextUnselected);
    table.addEventListener('click', extendFromBox);
    const setReady = ready => table.closest('[data-part="grid"]')?.toggleAttribute('data-ready', ready);
    // Decided before data-ready is set, so whoever waits for that mark finds the stop settled.
    syncScrollStop();
    setReady(!waitForReorder);
    return keepHandle(table, {
        setReady,
        // After a delete in a plain table, which has no cells to focus, focus goes to the Delete button of the row in
        // the deleted one's place, or to the table's empty row when none is left, or the table when no row left can be
        // deleted.
        focusDelete(id) {
            const row = id === null ? null : bodyRowsOf(table).find(line => line.dataset.key === id);
            const target = row?.querySelector(':scope > td > [data-part=delete]')
                ?? table.querySelector(':scope > tbody > [data-part=empty]') ?? table;
            if (!target.matches('button')) {
                target.tabIndex = -1;
            }

            target.focus();
        },
        // A cell whose edit ended takes focus back once its field is gone, or its place does when the edit moved
        // its row away, such as by its sort.
        focusCell(id, column, afterEdit = false, actions = null) {
            if (afterEdit && navigation.hasMovedOn(actions)) {
                return;
            }

            const row = bodyRowsOf(table).find(line => line.dataset.key === id);
            const cell = row && cellIn(row, column);
            if (cell) {
                navigation.focusCell(cell, row);
            } else if (row && drawsColumnsInView(table) && unpinnedKeys(table).includes(column)) {
                navigation.revealColumn(row, column);
            } else {
                navigation.focusPlace();
            }
        },
        hasMovedOn: actions => navigation.hasMovedOn(actions),
        userActions,
        // A virtualized grid draws only the rows in view, so it scrolls near a row's place before the row is drawn.
        async scrollToRow(id, index) {
            const scrolling = ++scrolls;
            stopKeeping();
            const find = () => [...rowsBodyOf(table).rows].find(row => row.dataset.key === id);
            const { row, left } = find() ? { row: find(), left: false }
                : await reach(find, index, () => scrolling === scrolls);
            if (scrolling !== scrolls || left) {
                return;
            }

            row?.scrollIntoView({ block: 'nearest' });
            if (row) {
                keepInView(find, index);
            }
        },
        focusColumnMenu(key) {
            columnHeaders().find(cell => cell.dataset.column === key)
                ?.querySelector('[data-part=column-menu] button')?.focus();
        },
        startKeyResize(key) {
            const cell = columnHeaders().find(other => other.dataset.column === key);
            if (!cell) {
                return;
            }

            // Chosen from the column's menu, whose button in the header holds focus for the resize.
            const focused = table.ownerDocument.activeElement;
            if (!cell.contains(focused) || focused.closest('[popover]')) {
                cell.querySelector('[data-part=column-menu] button')?.focus();
            }

            startKeyResize(cell);
        },
        focusColumnChooser() {
            table.closest('[data-part=grid]')?.querySelector('[data-part=column-chooser] [data-part=trigger]')?.focus();
        },
        // Says whether the column is drawn, since only a drawn one reports its width.
        resizeColumn(key, delta) {
            const cell = columnHeaders().find(other => other.dataset.column === key);
            if (cell) {
                reportWidths(cell, cell.getBoundingClientRect().width + delta);
            }

            return cell !== undefined;
        },
        fitColumn(key) {
            const header = columnHeaders().find(other => other.dataset.column === key);
            if (header) fitWidth(header);
        },
        dispose() {
            scrolls++;
            table.removeEventListener('pointerdown', startResize);
            table.removeEventListener('pointermove', moveResize);
            table.removeEventListener('pointerup', endResize);
            table.removeEventListener('pointercancel', endResize);
            table.removeEventListener('dblclick', fitAtEdge);
            table.removeEventListener('keydown', onResizeKey, { capture: true });
            table.removeEventListener('focusout', leaveKeyResize);
            table.removeEventListener('pointerdown', keepBeforeDrag, { capture: true });
            columnDrag.dispose();
            stopKeeping();
            observer.disconnect();
            resizes.disconnect();
            names.disconnect();
            statusRows.disconnect();
            table.removeEventListener('focusin', noteStatusFocus);
            table.removeEventListener('focusout', leaveStatusFocus);
            table.removeEventListener('focusin', selectFocusedRow);
            table.removeEventListener('pointerdown', selectPressedRow);
            columns.disconnect();
            stopKeepingTextStops();
            edges.dispose();
            scroll.removeEventListener('scroll', onHorizontalScroll);
            windowFrame.cancel();
            windowWidths.disconnect();
            windowResizes.disconnect();
            navigation.dispose();
            gridRoot.removeEventListener('keydown', keepPageFormUnsubmitted);
            gridRoot.removeEventListener('keydown', keepEscapeInEdit);
            window.removeEventListener('keydown', sendEditKey);
            table.removeEventListener('pointerdown', keepEditFocused);
            table.removeEventListener('mousedown', notePress);
            document.removeEventListener('mouseup', endPress);
            table.removeEventListener('selectstart', keepTextUnselected);
            table.removeEventListener('click', extendFromBox);
        },
    });
}

// With cell navigation the grid is one stop for Tab; fields in popups, such as a filter menu, keep their usual keys and
// Tab order.
function createCellNavigation(table, scroll, rowHeight, waitFor, reach, keepInView, revealed) {
    const isGrid = () => isGridRole(table);
    // A paged grid numbers its rows too, but draws every row of its page.
    const isVirtual = () => table.hasAttribute('data-virtual-rows');
    const originalTabIndex = element => 'tbTab' in element.dataset ? element.dataset.tbTab
        : element.getAttribute('tabindex');
    // A tree sets this on a grid in a row that isn't the tree's tab stop, so the grid's own stop leaves the tab order.
    const stopTabIndex = () => table.hasAttribute('data-tb-skip-tab') ? -1 : 0;
    const controlsOf = cell => [...cell.querySelectorAll(focusable)].filter(element =>
        element.closest('td, th') === cell && !element.closest('[popover]') && !element.disabled
        && originalTabIndex(element) !== '-1');
    const loneControl = cell => {
        const controls = controlsOf(cell);
        return controls.length === 1 && takesCellFocus(controls[0]) ? controls[0] : null;
    };
    // A row's details can hold anything, even another grid with cut-off text, so they keep their own Tab stops.
    const isDetail = cell => cell.parentElement.dataset.part === 'detail';
    const firstStopIn = cell => [...cell.querySelectorAll(`${focusable}, [data-part=cell-text][tabindex]`)]
        .find(element => !element.disabled && !element.closest('[popover]') && element.tabIndex >= 0);
    const stopOf = cell => isDetail(cell) ? cell : loneControl(cell) ?? cell;
    // A virtualized grid numbers its rows, since the rows drawn are only some of them.
    const indexOf = (row, rows) => isVirtual() ? Number(row.getAttribute('aria-rowindex')) : rows.indexOf(row) + 1;
    const rowAt = (index, rows) => isVirtual()
        ? rows.find(row => Number(row.getAttribute('aria-rowindex')) === index) : rows[index - 1];
    const rowCount = rows => isVirtual() ? Number(table.getAttribute('aria-rowcount')) : rows.length;
    let stop = null;
    // Until a cell takes focus, the stop is on the column headers, found each time since columns can come later.
    let place = { key: null, index: null, column: 0 };
    const placeIndex = rows => place.index ?? (indexOf(headerRowOf(table), rows) || 1);
    // While the grid moves focus itself, a move up or down keeps its column, even through a group's heading.
    let steering = false;
    let moves = 0;
    let holdsFocus = false;
    // How often the person has moved focus out of the grid.
    let departures = 0;
    // The control focused in one of this grid's edits, and the stop that took focus back when that control went. Until
    // the server says where focus goes after the edit, focus the user moves from that stop stays where they put it.
    let editFocus = null;
    let returned = null;
    let returnedMoves = 0;
    // While a column is scrolled into view, the cell that had focus can leave with the columns behind it; focus waits
    // for the column rather than falling back to the place it left.
    let revealing = false;
    // The move whose column is on its way. Focus landing on a cell after it, from a click or a key, supersedes it; a key
    // still waiting for its row doesn't.
    let revealMove = 0;
    let landedMove = 0;
    const awaitingColumn = () => revealing && landedMove < revealMove;

    // A grid that selects cells keeps the cell its range started at; the server marks the cells from it to focus.
    const selectsCells = () => table.hasAttribute('data-cell-selection');
    let anchor = null;
    let end = null;
    let ranged = false;
    let extending = false;
    const bodyCellOf = target => {
        const cell = target?.closest?.('td');
        return cell?.closest('table') === table && cell.parentElement.dataset.part === 'row' && cell.dataset.column
            ? cell : null;
    };
    const spotOf = cell => ({ row: cell.parentElement.dataset.key, column: cell.dataset.column });
    // When a filter, a page change or a removal takes away the row the range started on, or hiding takes away its
    // column, the range starts again where focus is. In a virtualized grid that still shows the range, the row has only
    // scrolled out of view.
    const startsAgain = () => !ranged
        || ![...headerRowOf(table).cells].some(cell => cell.dataset.column === anchor.column)
        || !linesOf(table).some(row => row.dataset.key === anchor.row)
            && (!isVirtual() || !table.hasAttribute('data-cell-range'));
    // A cell drawn by a template copies its field's text, as a range does, and cut-off text goes without its tooltip.
    const copyTextOf = cell => cell.dataset.copy
        ?? (cell.querySelector(':scope > [data-part=cell-text]')?.firstChild ?? cell).textContent.trim();
    const reportRange = to => {
        end = to;
        ranged = to.row !== anchor.row || to.column !== anchor.column;
        table.dispatchEvent(new CustomEvent('tb-cell-range', { bubbles: true, detail: { fromRow: anchor.row,
            fromColumn: anchor.column, toRow: to.row, toColumn: to.column } }));
    };
    const clearRange = () => {
        if (ranged) {
            ranged = false;
            table.dispatchEvent(new CustomEvent('tb-cell-range', { bubbles: true, detail: {} }));
        }
    };
    // The server's copy holds rows a virtualized grid hasn't drawn, but until it has caught up with the range last
    // reported, the drawn cells of that range are copied instead, since the copy can't wait.
    const nameOf = spot => `${spot.row}:${spot.column}`;
    const drawnRange = () => {
        const rows = linesOf(table).filter(row => row.dataset.part === 'row');
        const [top, bottom] = [anchor, end].map(spot => rows.findIndex(row => row.dataset.key === spot.row));
        const columns = [...headerRowOf(table).cells].map(cell => cell.dataset.column).filter(Boolean);
        const [start, stop] = [anchor, end].map(spot => columns.indexOf(spot.column));
        if (top < 0 || bottom < 0 || start < 0 || stop < 0) {
            return null;
        }

        const keys = columns.slice(Math.min(start, stop), Math.max(start, stop) + 1);
        return rows.slice(Math.min(top, bottom), Math.max(top, bottom) + 1).map(row => keys.map(key =>
            cellIn(row, key)).map(one => one ? copyTextOf(one) : ''));
    };
    // Ctrl+V pastes into what has focus, and a cell takes no text, so the paste goes to a hidden box that hands its
    // text to the server and focus back to the cell. With nothing to paste no paste event comes, so the box also goes
    // after 200 ms. A modal dialog leaves everything outside it inert, so the box goes in the grid's dialog or popup.
    const pasteAt = cell => {
        const box = table.ownerDocument.createElement('textarea');
        box.className = 'tb-visually-hidden';
        box.tabIndex = -1;
        box.setAttribute('aria-hidden', 'true');
        // Chromium blurs the box as it's removed, so leave could run twice.
        let left = false;
        const leave = () => {
            if (!left) {
                left = true;
                box.remove();
                cell.focus({ preventScroll: true });
            }
        };
        box.addEventListener('paste', event => {
            event.preventDefault();
            const text = event.clipboardData?.getData('text/plain') ?? '';
            leave();
            const spot = spotOf(cell);
            for (const part of text ? textParts(text) : []) {
                table.dispatchEvent(new CustomEvent('tb-cells-paste', { bubbles: true, detail: { ...spot, ...part } }));
            }
        }, { once: true });
        box.addEventListener('blur', leave, { once: true });
        setTimeout(leave, 200);
        (table.closest('dialog, [popover]') ?? table.ownerDocument.body).append(box);
        box.focus({ preventScroll: true });
    };

    const copyCells = cell => {
        const copy = table.closest('[data-part=grid]')?.querySelector(':scope > [data-part=copy]');
        const current = copy?.dataset.from === nameOf(anchor ?? {}) && copy?.dataset.to === nameOf(end ?? {});
        const range = !ranged ? null
            : current ? [...copy.rows].map(row => [...row.cells].map(one => one.textContent)) : drawnRange();
        copyRows(range ?? [[copyTextOf(cell)]], cell.ownerDocument);
        table.dispatchEvent(new CustomEvent('tb-cells-copy', { bubbles: true }));
    };

    // A press on a cell starts a range there and a drag across cells grows it; Shift with a press grows it from where it
    // started. Focus ends on the cell the drag reached, so Shift and the arrow keys carry on from there.
    let dragged = null;
    const startCellDrag = event => {
        const cell = bodyCellOf(event.target);
        table.removeAttribute('data-cell-gesture');
        const control = event.target.closest?.(focusable);
        if (!selectsCells() || event.button !== 0 || !cell || event.target.closest('[data-part=editor]')
            || control && control !== cell && cell.contains(control)) {
            return;
        }

        extending = false;
        if (event.shiftKey) {
            const focused = bodyCellOf(table.ownerDocument.activeElement);
            if (startsAgain()) {
                anchor = spotOf(focused ?? cell);
            }

            table.setAttribute('data-cell-gesture', '');
            reportRange(spotOf(cell));
            return;
        }

        clearRange();
        anchor = spotOf(cell);
        dragged = { from: cell, to: cell };
    };
    const moveCellDrag = event => {
        const cell = dragged && bodyCellOf(event.target);
        if (cell && cell !== dragged.to) {
            dragged.to = cell;
            reportRange(spotOf(cell));
        }
    };
    const endCellDrag = () => {
        if (dragged && dragged.to !== dragged.from) {
            table.setAttribute('data-cell-gesture', '');
            focusCell(dragged.to);
        }

        dragged = null;
    };
    const keepCellsUnselected = event => {
        const target = event.target.nodeType === Node.ELEMENT_NODE ? event.target : event.target.parentElement;
        if (selectsCells() && (dragged || ranged) && bodyCellOf(target) && !target.closest('[data-part=editor]')) {
            event.preventDefault();
        }
    };

    const makeStop = (element, cell) => {
        if (stop && stop !== element) {
            setTabIndex(stop, -1);
        }

        stop = element;
        setTabIndex(element, stopTabIndex());
        place = { ...place, key: cell.parentElement.dataset.key ?? null,
            index: indexOf(cell.parentElement, linesOf(table)) };
    };

    // A grid inside a row's details keeps the stops its own script gave it.
    const own = element => element.closest('table') === table;
    const restoreTabStops = () => {
        table.querySelectorAll('[data-tb-tab]').forEach(element => {
            if (!own(element)) {
                return;
            }

            const before = element.dataset.tbTab;
            delete element.dataset.tbTab;
            if (before === '') {
                element.removeAttribute('tabindex');
            } else {
                element.setAttribute('tabindex', before);
            }
        });
        table.querySelectorAll('td[tabindex], th[tabindex]').forEach(cell => {
            if (own(cell)) {
                cell.removeAttribute('tabindex');
            }
        });
        stop = null;
    };

    // Only one cell or control is a stop for Tab. A stop that is gone, disabled or no longer its cell's lone control
    // gives way to whatever now holds its place, found by its row's key or position.
    const updateTabStops = () => {
        if (!isGrid()) {
            restoreTabStops();
            return;
        }

        const rows = linesOf(table);
        let refocus = false;
        // An edit's field, or the stop that took focus back from it, has gone.
        const returning = editFocus?.isConnected === false
            || returned?.isConnected === false && moves === returnedMoves;
        for (const row of rows) {
            if (row.dataset.part === 'detail') {
                row.cells[0].tabIndex = -1;
                continue;
            }

            for (const cell of row.cells) {
                if (isSpacer(cell)) {
                    continue;
                }

                const controls = controlsOf(cell);
                for (const control of controls) {
                    if (!('tbTab' in control.dataset)) {
                        control.dataset.tbTab = control.getAttribute('tabindex') ?? '';
                    }

                    setTabIndex(control, -1);
                }

                if (controls.length === 1 && takesCellFocus(controls[0])) {
                    cell.removeAttribute('tabindex');
                } else {
                    cell.tabIndex = -1;
                }
            }
        }

        if (!stop?.isConnected || !table.contains(stop) || stop.disabled || stopOf(stop.closest('td, th')) !== stop) {
            if (stop?.isConnected) {
                setTabIndex(stop, -1);
            }

            const row = rows.find(line => place.key !== null && line.dataset.key === place.key)
                ?? rowAt(placeIndex(rows), rows) ?? rows.at(-1);
            // A grid that draws only the columns in view finds the column by key, since its cells' places shift as it
            // scrolls, and a spacer is never a stop.
            const keyed = row && drawsColumnsInView(table) ? cellIn(row, place.columnKey) : null;
            // A column the box scrolled away from mustn't pull focus to whichever column now holds its place.
            const columnScrolledAway = drawsColumnsInView(table) && place.columnKey != null && !keyed
                && unpinnedKeys(table).includes(place.columnKey);
            const placed = row ? keyed ?? cellAt(row, place.column) : null;
            stop = placed ? stopOf(isSpacer(placed) ? [...row.cells].find(one => !isSpacer(one)) : placed) : null;
            // Focus that fell to the page with its row goes to what takes the row's place. A virtualized grid also drops
            // rows as it scrolls, which leaves nothing in that place and mustn't pull focus back.
            const page = table.ownerDocument;
            if (page.activeElement === page.body) {
                refocus = holdsFocus && !awaitingColumn() && !columnScrolledAway
                    && (!isVirtual() || !!rowAt(placeIndex(rows), rows));
                // A window sent before focus moved can be drawn after it and drop the cell just focused; while that
                // cell's column is still in view, it's drawn again and takes focus back.
                const at = columnScrolledAway ? unpinnedKeys(table).indexOf(place.columnKey) : -1;
                const [first, last] = at >= 0 ? columnsInView(table, scroll) : [0, -1];
                if (holdsFocus && !awaitingColumn() && row && at >= first && at <= last) {
                    revealColumn(row, place.columnKey);
                }
                holdsFocus = refocus;
            }
        } else if (holdsFocus && editFocus && !editFocus.isConnected
            && stop.ownerDocument.activeElement === stop.ownerDocument.body) {
            // The edit's field went as the edit ended. Focus comes back to its cell at once, not a round trip later,
            // so a key pressed meanwhile reaches the grid.
            refocus = true;
        }

        if (stop) {
            setTabIndex(stop, stopTabIndex());
            if (refocus) {
                stop.focus();
                // The focus counts as a move, so the count after it tells whether a key has moved on since.
                if (returning) {
                    returned = stop;
                    returnedMoves = moves;
                }
            }
        }
    };

    // Newly drawn rows give up their tab stops before the next key can reach them; changes inside popups don't count.
    // The grid drops the records its own tabindex writes leave, so a tabindex record on a control in one of its cells
    // is the page's: the control's own new value, even one the grid had set, as when a select is disabled again. A
    // row's details, and a plain table, leave tabindex to others, such as a tree in the details or around the table.
    const counts = record => {
        const target = /** @type {Element} */ (record.target);
        const cell = target.parentElement?.closest('td, th');
        return !target.closest?.('[popover], [data-part=cell-text]') && (record.attributeName !== 'tabindex'
            || isGrid() && cell?.closest('table') === table && !isDetail(cell));
    };
    const keepPageTabIndexes = records => records
        .filter(record => record.attributeName === 'tabindex' && counts(record))
        .forEach(record => {
            const control = /** @type {HTMLElement} */ (record.target);
            control.dataset.tbTab = control.getAttribute('tabindex') ?? '';
        });
    const observer = new MutationObserver(records => {
        keepPageTabIndexes(records);
        if (records.some(counts)) {
            updateTabStops();
        }
    });
    // The page's records waiting when the grid writes are kept first, and the record of the grid's own write goes.
    const setTabIndex = (element, value) => {
        const earlier = observer.takeRecords();
        keepPageTabIndexes(earlier);
        element.tabIndex = value;
        observer.takeRecords();
        if (earlier.some(counts)) {
            queueMicrotask(updateTabStops);
        }
    };
    observer.observe(table, { childList: true, subtree: true,
        attributeFilter: ['role', 'disabled', 'tabindex', 'data-tb-skip-tab'] });

    // The row a merged cell was reached through, which the keys go on from while focus stays on that cell.
    let lane = null;
    const focusCell = (cell, through = cell.parentElement) => {
        ++moves;
        lane = through;
        const element = stopOf(cell);
        makeStop(element, cell);
        steering = true;
        element.focus();
        steering = false;
    };

    // A column not drawn yet is drawn first; focusing it then scrolls it into view, and the window follows the box.
    const revealColumn = async (row, key) => {
        if (key === undefined) {
            return;
        }

        const move = ++moves;
        // Windows sent before this one can still be drawn after it, so the cell counts only once the server has drawn
        // this window, and in its own row, since a header or filter row can change while no body row does.
        let drawn = () => cellIn(row, key);
        if (!drawn()) {
            const at = unpinnedKeys(table).indexOf(key);
            table.dispatchEvent(new CustomEvent('tb-column-window', { bubbles: true, detail: { first: at, last: at } }));
            drawn = () => table.dataset.columnWindow === `${at},${at}` ? cellIn(row, key) : null;
        }

        revealing = true;
        revealMove = move;
        const target = drawn() ?? await new Promise(resolve => {
            const done = () => {
                watch.disconnect();
                clearTimeout(timer);
                resolve(row.isConnected ? drawn() : null);
            };
            const watch = new MutationObserver(() => drawn() && done());
            const timer = setTimeout(done, 5000);
            watch.observe(row, { childList: true });
            watch.observe(table, { attributes: true, attributeFilter: ['data-column-window'] });
        });
        if (revealMove === move) {
            revealing = false;
        }

        // A later key or click, or focus moving out of the grid, wins over a column that was slow to come.
        const page = table.ownerDocument;
        const focused = page.activeElement;
        if (move === moves && (!focused || focused === page.body || table.contains(focused)) && target) {
            place.column = startOf(target);
            place.columnKey = key;
            focusCell(target, row);
            // WebKit can scroll the focused cell into view a frame late, and columns sent for the box's scroll
            // position before then would leave the cell out.
            target.scrollIntoView({ block: 'nearest', inline: 'nearest' });
        }

        revealed();
    };
    updateTabStops();
    // A move onto a spacer goes on to the unpinned column beside the cell it left, or from a pinned or leading cell to
    // the nearest unpinned column; Home and End go to the first or last.
    const beyondSpacer = (from, step, edge) => {
        const keys = unpinnedKeys(table);
        const at = keys.indexOf(from.dataset.column);
        return edge ? (step > 0 ? keys.at(-1) : keys[0]) : at >= 0 ? keys[at + step] : step > 0 ? keys[0] : keys.at(-1);
    };
    // The cell a move up or down lands on keeps the column, found by its key since the drawn columns may have moved.
    const landingCell = row => {
        const keyed = drawsColumnsInView(table) ? cellIn(row, place.columnKey) : null;
        if (keyed) {
            return keyed;
        }

        const cell = cellAt(row, place.column);
        if (isSpacer(cell)) {
            revealColumn(row, place.column === 0 ? unpinnedKeys(table)[0] : unpinnedKeys(table).at(-1));
            return null;
        }

        return cell;
    };

    const focusIn = row => {
        const cell = landingCell(row);
        if (cell) {
            focusCell(cell, row);
        }
    };

    // A virtualized grid scrolls to a row it hasn't drawn and waits for it; a later key, or focus moving elsewhere,
    // wins over a row that was slow to come. Focus that fell back to the page because its row scrolled out of view
    // doesn't count as moving elsewhere. If the row never comes, focus goes to the drawn row nearest it. Once the person
    // scrolls, clicks or moves focus out of the grid, the move gives up.
    const moveToRow = async (index, rows) => {
        const move = ++moves;
        const stayed = departures;
        index = Math.min(Math.max(index, 1), rowCount(rows));
        let row = rowAt(index, rows);
        if (!row && isVirtual()) {
            const find = () => rowAt(index, linesOf(table));
            const at = index - rowsAboveOf(table) - 1;
            const reached = await reach(find, at, () => move === moves);
            const page = table.ownerDocument;
            const focused = page.activeElement;
            if (move !== moves || reached.left || departures !== stayed
                || focused && focused !== page.body && !table.contains(focused)) {
                return;
            }

            row = reached.row;
            // A row redrawn after it was focused takes focus back from the page, unless the person moved focus there.
            keepInView(find, at, drawn => departures === stayed && page.activeElement === page.body && focusIn(drawn));
            const distance = line => Math.abs(indexOf(line) - index);
            row ??= linesOf(table).filter(line => line.hasAttribute('aria-rowindex'))
                .reduce((near, line) => !near || distance(line) < distance(near) ? line : near, null);
        }

        if (row) {
            focusIn(row);
        }

        return row;
    };

    const startEdit = cell => cell.dispatchEvent(new CustomEvent('tb-edit-start', { bubbles: true }));

    // What's typed on a cell replaces its field's value once the server has drawn it. It goes in as typing does, since a
    // number box drops a lone minus sign set through its value. A number box gets ASCII digits, the only ones it takes.
    // A select or a checkbox just opens.
    let typed = null;
    const takeTyped = field => {
        const { cell, text } = typed;
        typed = null;
        if (field.closest('td, th') === cell && field.closest('[data-part=editor]')
            && field.matches('input, textarea') && !field.readOnly) {
            field.select();
            field.ownerDocument.execCommand('insertText', false, field.type === 'number' ? asciiNumber(text) : text);
        }
    };

    const onKeyDown = event => {
        // Escape anywhere in a row's details, even in a grid inside them, comes back to the details' cell.
        const detail = event.target.closest?.('tr[data-part=detail]');
        if (isGrid() && event.key === 'Escape' && !event.defaultPrevented && detail?.closest('table') === table
            && event.target !== detail.cells[0] && !event.target.closest('[popover]')) {
            event.preventDefault();
            focusCell(detail.cells[0]);
            return;
        }

        const cell = event.target.closest?.('td, th');
        if (!isGrid() || event.defaultPrevented || event.altKey || isComposing(event) || !cell
            || cell.closest('table') !== table || event.target.closest('[popover]')
            || isDetail(cell) && event.target !== cell) {
            return;
        }

        // A grid inside a row's details can hold an edit of its own, which isn't this grid's.
        const inDetail = isDetail(cell);

        // A row's edit keeps Tab among its fields and its Save and Cancel buttons.
        if (event.key === 'Tab' && !inDetail && cell.parentElement.querySelector('[data-part=row-actions]')) {
            const stops = [...cell.parentElement.cells].flatMap(controlsOf)
                .filter(element => element.closest('[data-part=editor], [data-part=row-actions]'));
            const at = stops.indexOf(event.target);
            event.preventDefault();
            stops[(at + (event.shiftKey ? stops.length - 1 : 1)) % stops.length]?.focus();
            return;
        }

        // Tab in a cell's edit moves through its field's controls, such as a date box, its calendar button and a time
        // box. From its last control it opens the next editable cell, which saves this one first; past the last cell
        // it leaves the grid.
        if (event.key === 'Tab' && !inDetail && cell.querySelector('[data-part=editor]')) {
            const stops = controlsOf(cell).filter(element => element.closest('[data-part=editor]'));
            const at = stops.indexOf(event.target);
            const inner = at < 0 ? null : stops[at + (event.shiftKey ? -1 : 1)];
            if (inner) {
                event.preventDefault();
                inner.focus();
                return;
            }

            const editable = linesOf(table).filter(line => line.dataset.part === 'row')
                .flatMap(line => [...line.cells]).filter(one => one.hasAttribute('data-editable'));
            const next = editable[editable.indexOf(cell) + (event.shiftKey ? -1 : 1)];
            if (next) {
                cancelAndCommit(event, event.target);
                startEdit(next);
            }

            return;
        }

        // A cell being edited leaves Enter and Escape to its edit, and Enter or F2 on an editable cell starts one.
        const editing = !inDetail && cell.querySelector('[data-part=editor], [data-part=row-actions]');
        if (editing && ['Enter', 'Escape'].includes(event.key)) {
            return;
        }

        // Ctrl+Enter and the like are left to the page's hotkeys.
        if (['Enter', 'F2'].includes(event.key) && (event.ctrlKey || event.metaKey)) {
            return;
        }

        // Enter on a link or button in the cell, such as a tree row's, presses it, so only F2 edits the cell around it.
        if (cell.hasAttribute('data-editable') && ['Enter', 'F2'].includes(event.key)
            && !(event.key === 'Enter' && event.target.closest('a[href], button'))) {
            if (!editing) {
                event.preventDefault();
                startEdit(cell);
            }

            return;
        }

        if (event.target !== stopOf(cell)) {
            const controls = controlsOf(cell);
            if (event.key === 'Escape') {
                event.preventDefault();
                focusCell(cell);
            } else if (event.key === 'Tab' && controls.length > 0) {
                event.preventDefault();
                const at = controls.indexOf(event.target);
                controls[(at + (event.shiftKey ? controls.length - 1 : 1)) % controls.length].focus();
            }

            return;
        }

        // A typed character starts the edit, but Space selects the row unless it's part of an edit already starting.
        // A tree row's button holds its first cell's focus, so typing there edits the cell too.
        const onCell = event.target === cell || event.target.closest('[data-part=tree-toggle]');
        if (onCell && cell.hasAttribute('data-editable') && event.key.length === 1
            && !event.ctrlKey && !event.metaKey && (event.key !== ' ' || typed?.cell === cell)) {
            event.preventDefault();
            typed = { cell, text: (typed?.cell === cell ? typed.text : '') + event.key };
            startEdit(cell);
            return;
        }

        // Held Enter acts once: it would click a row over and over, or delete each row as focus reaches its button.
        if (event.key === 'Enter' && event.repeat) {
            event.preventDefault();
            return;
        }

        const rows = linesOf(table);
        // A merged cell reached through a row it covers acts for that row.
        const row = lane?.isConnected && lane !== cell.parentElement && cellsOf(lane).includes(cell) ? lane
            : cell.parentElement;
        const index = indexOf(row, rows);
        const cells = cellsOf(row);
        const rtl = getComputedStyle(table).direction === 'rtl';
        const across = (cellIndex, edge = false) => {
            const at = Math.min(Math.max(cellIndex, 0), cells.length - 1);
            const next = cells[at];
            if (isSpacer(next)) {
                const step = cellIndex > cells.indexOf(cell) ? 1 : -1;
                const key = beyondSpacer(cell, step, edge);
                const over = cells[at + step];
                // Past the first or last unpinned column, the move steps over the spacer to a pinned or leading cell.
                if (key === undefined && over && !isSpacer(over)) {
                    place.column = startOf(over);
                    place.columnKey = over.dataset.column ?? null;
                    focusCell(over, row);
                } else {
                    revealColumn(row, key);
                }

                return;
            }

            place.column = startOf(next);
            place.columnKey = next.dataset.column ?? null;
            focusCell(next, row);
        };
        const page = () => Math.max(1, Math.floor(Math.min(scroll.clientHeight, viewOf(scroll).innerHeight)
            / (rowHeight() || fallbackRowHeight)) - 1);
        const control = event.ctrlKey || event.metaKey;
        // Delete on a row's cell presses the row's Delete button, as long as the cell isn't being edited.
        const deleteButton = bodyCellOf(cell)?.parentElement.querySelector(':scope > td > [data-part=delete]');
        if (event.key === 'Delete' && !control && !event.shiftKey && deleteButton
            && !event.target.closest('[data-part=editor]')) {
            event.preventDefault();
            // A held Delete acts once: it would delete each row as focus reaches it.
            if (!event.repeat) {
                deleteButton.click();
            }

            return;
        }

        if (control && !event.shiftKey && event.key.toLowerCase() === 'v' && table.hasAttribute('data-paste')
            && bodyCellOf(cell) && !event.target.closest('[data-part=editor]')) {
            pasteAt(cell);
            return;
        }

        // In a grid that edits in batches, Ctrl+Z undoes a change, Ctrl+Y or Ctrl+Shift+Z redoes it, and Ctrl+D fills a
        // range down from its first row. A cell's open field keeps these keys for its own text.
        const letter = event.key.toLowerCase();
        const step = letter === 'z' ? (event.shiftKey ? 'tb-cells-redo' : 'tb-cells-undo')
            : event.shiftKey ? null
            : letter === 'y' ? 'tb-cells-redo'
            : letter === 'd' && table.hasAttribute('data-cell-range') ? 'tb-cells-fill' : null;
        if (control && step && table.hasAttribute('data-batch') && bodyCellOf(cell)
            && !event.target.closest('[data-part=editor]')) {
            event.preventDefault();
            table.dispatchEvent(new CustomEvent(step, { bubbles: true }));
            return;
        }

        if (selectsCells() && control && !event.shiftKey && event.key.toLowerCase() === 'c') {
            event.preventDefault();
            copyCells(cell);
            return;
        }

        // Shift with a key that moves focus grows the range to the cell focus reaches; the key alone clears it.
        extending = false;
        if (selectsCells() && ['ArrowRight', 'ArrowLeft', 'ArrowDown', 'ArrowUp', 'PageDown', 'PageUp', 'Home', 'End']
            .includes(event.key)) {
            if (!event.shiftKey) {
                clearRange();
            } else if (bodyCellOf(cell)) {
                if (startsAgain()) {
                    anchor = spotOf(cell);
                }

                extending = true;
            }
        }

        if (selectsCells() && event.key === 'Escape' && ranged) {
            event.preventDefault();
            clearRange();
            return;
        }

        if (control && event.key.toLowerCase() === 'a') {
            if (table.hasAttribute('data-select-all')) {
                event.preventDefault();
                table.dispatchEvent(new CustomEvent('tb-select-all', { bubbles: true }));
            }

            return;
        }

        // A tree row's aria-expanded changes as soon as a key toggles it, but its new rows arrive only once the server
        // redraws its button to match, or, for children it loads, once the row is no longer busy.
        const toggling = () => row.hasAttribute('aria-expanded') && (row.getAttribute('aria-busy') === 'true'
            || row.getAttribute('aria-expanded')
                !== row.querySelector('[data-part=tree-toggle]')?.getAttribute('aria-expanded'));
        // Shift with an arrow, a page key, or Ctrl+Home or End extends the range to the row that takes focus, once a
        // virtualized grid has drawn it.
        const moveVertically = async to => {
            if (toggling()) {
                // A cell chosen while the toggled row's children arrive wins over the move, as it does for a row still on its way.
                const before = moves;
                await waitFor(() => !toggling() || null);
                if (moves !== before) {
                    return;
                }
            }

            const reached = await moveToRow(to, linesOf(table));
            if (!reached || !event.shiftKey || !selectsMany(table) || selectsCells()) {
                return;
            }

            // A group's heading isn't a row to select, so the range stops at the nearest row on the way back to the
            // row focus left, and picks up again past the heading.
            const lines = linesOf(table);
            const back = to > index ? -1 : 1;
            let at = lines.indexOf(reached);
            while (lines[at] && lines[at].dataset.part !== 'row' && (indexOf(lines[at], lines) - index) * back < 0) {
                at += back;
            }

            if (lines[at]?.dataset.part === 'row') {
                extendTo(lines[at], row.dataset.key);
            }
        };
        // Shift with a page key, or Ctrl+Home or End, from a row selects as far as the first or last row, not onto the
        // headers, the pinned rows or the totals.
        const selecting = event.shiftKey && row.parentElement !== table.tHead && row.parentElement !== table.tFoot
            && (selectsMany(table) || selectsCells());
        const inBody = to => {
            const head = rows.filter(line => line.parentElement === table.tHead).length;
            const foot = rows.filter(line => line.parentElement === table.tFoot).length;
            return selecting ? Math.min(Math.max(to, head + 1), rowCount(rows) - foot) : to;
        };
        // On a tree row's first cell, the key toward the reading direction's end opens the row, and the key toward its
        // start closes it, or on a closed row goes to the row's parent.
        if (cell.dataset.part === 'tree-cell' && !control && !event.shiftKey
            && (event.key === 'ArrowRight' || event.key === 'ArrowLeft')) {
            const forward = (event.key === 'ArrowRight') !== rtl;
            const open = row.getAttribute('aria-expanded');
            // The row shows its new state before the server draws it, so a quick second press acts on that state.
            if (open === (forward ? 'false' : 'true')) {
                event.preventDefault();
                cell.querySelector('[data-part=tree-toggle]').click();
                row.setAttribute('aria-expanded', forward ? 'true' : 'false');
                return;
            }

            const level = Number(row.getAttribute('aria-level'));
            const parent = level > 1 ? rows.slice(0, rows.indexOf(row)).findLast(line =>
                Number(line.getAttribute('aria-level')) === level - 1) : null;
            const to = parent ? indexOf(parent, rows) : Number(row.dataset.parentRow ?? 0);
            if (!forward && to > 0) {
                event.preventDefault();
                moveToRow(to, rows);
                return;
            }
        }

        switch (event.key) {
            case 'ArrowRight':
                across(cells.indexOf(cell) + (rtl ? -1 : 1));
                break;
            case 'ArrowLeft':
                across(cells.indexOf(cell) + (rtl ? 1 : -1));
                break;
            // A merged cell moves as one: down goes past its last row, and up above its first.
            case 'ArrowDown':
                moveVertically(indexOf(cell.parentElement, rows) + cell.rowSpan);
                break;
            case 'ArrowUp':
                moveVertically(indexOf(cell.parentElement, rows) - 1);
                break;
            case 'PageDown':
                moveVertically(inBody(index + page()));
                break;
            case 'PageUp':
                moveVertically(inBody(index - page()));
                break;
            case 'Home':
                place.column = 0;
                place.columnKey = null;
                if (control) {
                    moveVertically(inBody(1));
                } else {
                    across(0, true);
                }
                break;
            case 'End':
                place.column = Number.MAX_SAFE_INTEGER;
                place.columnKey = null;
                if (control) {
                    moveVertically(inBody(rowCount(rows)));
                } else {
                    across(cells.length - 1, true);
                }
                break;
            case 'Enter':
            case 'F2':
                if (stopOf(cell) !== cell) {
                    return;
                }

                if (isDetail(cell)) {
                    firstStopIn(cell)?.focus();
                    break;
                }

                if (controlsOf(cell).length > 0) {
                    controlsOf(cell)[0].focus();
                    break;
                }

                if (event.key === 'F2' || row.dataset.part !== 'row') {
                    return;
                }

                // A cell with nothing to go into clicks its row; for a merged cell that's its first row, the same one a
                // mouse click goes to.
                cell.parentElement.click();
                break;
            case ' ': {
                // Space clicks a body row's box to select or unselect it, but not the header's, which would select every
                // row; on any other cell it does nothing rather than scroll the page.
                if (stopOf(cell) !== cell) {
                    return;
                }

                const box = row.dataset.part === 'row' ? row.querySelector('[data-part=select] input') : null;
                box?.click();
                break;
            }
            default:
                return;
        }

        event.preventDefault();
    };

    // Focus that lands in a cell, by a click or from code, makes it the grid's stop.
    const followFocus = event => {
        if (typed) {
            takeTyped(event.target);
        }

        const isBack = event.target === keptFocus;
        keptFocus = null;

        // A grid inside a row's details has edits of its own.
        const edit = event.target.closest?.('[data-part=editor], [data-part=row-actions]');
        editFocus = edit?.closest('table') === table ? event.target : null;
        if (editFocus) {
            returned = null;
            // Safari scrolls only to a text field's caret, leaving most of a field past the edge out of view.
            if (!pressedLast()) {
                editFocus.scrollIntoView({ block: 'nearest', inline: 'nearest' });
            }
        }

        const cell = event.target.closest?.('td, th');
        if (isGrid() && cell?.closest('table') === table && !event.target.closest('[popover]')) {
            holdsFocus = true;
            makeStop(stopOf(cell), cell);
            // Focus the grid didn't move itself, such as a click, wins over a row or column still on its way.
            if (!steering && !isBack) {
                ++moves;
                lane = null;
                place.column = startOf(cell);
                place.columnKey = cell.dataset.column ?? null;
            }

            landedMove = moves;

            if (extending && bodyCellOf(cell)) {
                extending = false;
                reportRange(spotOf(cell));
            }
        }
    };

    // What loses focus with its window stays the active element, and the focus it gets back with the window is no move.
    let keptFocus = null;
    // A focused element that is removed may report losing focus too, so what counts is focus that left a live element.
    const onFocusOut = event => {
        keptFocus = event.target === table.ownerDocument.activeElement ? event.target : null;
        queueMicrotask(() => {
            if (event.target.isConnected && !table.contains(table.ownerDocument.activeElement)) {
                holdsFocus = false;
                departures++;
            }
        });
    };

    table.addEventListener('keydown', onKeyDown);
    table.addEventListener('focusin', followFocus);
    table.addEventListener('focusout', onFocusOut);
    table.addEventListener('pointerdown', startCellDrag);
    table.addEventListener('pointerover', moveCellDrag);
    document.addEventListener('pointerup', endCellDrag);
    table.addEventListener('selectstart', keepCellsUnselected);
    return {
        focusCell,
        // Whether focus moved on from the stop that took it back, and so the server's own focus would undo the move.
        // Focus that fell to the page because that stop scrolled out of a virtualized grid doesn't count. When no stop
        // took it back, as after a form's edit, what counts is whether the user did anything since `actions`.
        hasMovedOn(actions) {
            if (returned === null) {
                return actions !== null && userActions() !== actions;
            }

            const { activeElement, body } = table.ownerDocument;
            return moves !== returnedMoves
                || activeElement !== returned && (returned.isConnected || activeElement !== body);
        },
        revealColumn,
        // Reporting the box's columns while a column is being drawn for a key press would undo it before the column
        // takes focus.
        revealing: () => revealing,
        focusPlace() {
            const rows = linesOf(table);
            const row = rowAt(placeIndex(rows), rows) ?? rows.at(-1);
            const cell = row && landingCell(row);
            if (cell) {
                focusCell(cell, row);
            }
        },
        dispose() {
            observer.disconnect();
            table.removeEventListener('keydown', onKeyDown);
            table.removeEventListener('focusin', followFocus);
            table.removeEventListener('focusout', onFocusOut);
            table.removeEventListener('pointerdown', startCellDrag);
            table.removeEventListener('pointerover', moveCellDrag);
            document.removeEventListener('pointerup', endCellDrag);
            table.removeEventListener('selectstart', keepCellsUnselected);
        },
    };
}
