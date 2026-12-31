import { createPointerDrag } from './pointer-drag.js';
import { createTypeahead } from './typeahead.js';
import { callDotNet } from './dotnet-call.js';
import { isComposing } from './composing.js';
import { frames, rowsNearView, watchSizes } from './pages.js';
import { createGroupDrop, createReasons, groupListAt } from './move-group.js';
import { outerDrop, treeDrop } from './tree-drop.js';
import { keepHandle } from './handles.js';

// Alt+Shift with an arrow moves the focused row: past its neighbors, into the row above, or out of its parent.
const moveKeys = { ArrowUp: 'MoveUp', ArrowDown: 'MoveDown', ArrowRight: 'Indent', ArrowLeft: 'Outdent' };
// How long, in milliseconds, a drag rests on a closed row before the row opens.
const openOnRest = 500;

// Focus moves among the rows here, at once; the keys that open, close, select or check a row go to the server.
export function createTreeView(tree, events) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!tree) {
        return null;
    }

    const typing = createTypeahead();
    // A tree inside one of this tree's rows has rows, keys and drags of its own.
    const owns = element => element.closest('.tb-tree') === tree;
    const own = selector => [...tree.querySelectorAll(selector)].filter(owns);
    const rows = () => own('[role="treeitem"][data-key]');
    // The arrows also reach a branch's loading or failed row, which has no key of its own.
    const stops = () => own('[role="treeitem"]');
    const statusRow = '[role="treeitem"]:is([data-part="loading"], [data-part="failed"])';
    const ownerOf = row => {
        const list = stops();
        return list.slice(0, list.indexOf(row)).findLast(other => level(other) < level(row));
    };
    const level = row => Number(row.getAttribute('aria-level'));
    // A virtualized tree renders only some rows, so a row next to another in the page may stand beyond rows left out.
    // It is the true neighbor only when every row between them is rendered; otherwise the server finds the row.
    // Read each time, since Virtualize can turn on after the tree attaches.
    const virtual = () => 'virtual' in tree.dataset;
    const place = row => Number(row.dataset.index);
    const total = () => Number(tree.dataset.rows);
    const joined = (from, to) => {
        const shown = stops();
        return Math.abs(place(to) - place(from)) === Math.abs(shown.indexOf(to) - shown.indexOf(from));
    };

    // Only the tab stop's own end-slot controls and move handle are in the tab order, so the tree stays one stop and
    // Tab from a row reaches its actions. A menu or other popup in a row keeps its own items' tab order, and a control
    // that keeps itself out of it, such as a number field's step button, stays out; `data-tb-tab` holds its own value.
    // A grid in a row moves its own single stop among its cells and keeps it out of the tab order unless its row is the
    // tree's tab stop.
    const ends = ':is([data-part="end"], [data-part="insert"], [data-part="failed"])';
    const grids = '[role="grid"], [role="treegrid"]';
    const endControls = () => own(`${ends} :is(a[href], button, input, select, textarea, [tabindex]), `
        + '[data-part="handle"] > [aria-haspopup="menu"]')
        .filter(control => !tree.contains(control.closest(`[popover], ${grids}`)));
    // The tree drops the records its own writes leave, so a tabindex record on an end control is the page's: the
    // control's own new value, even one the tree had already set, as when a select is disabled again.
    const keepPageTabIndexes = records => {
        const targets = records.filter(record => record.attributeName === 'tabindex').map(record => record.target);
        if (targets.length > 0) {
            endControls().filter(control => targets.includes(control)).forEach(control => {
                control.dataset.tbTab = control.getAttribute('tabindex') ?? '';
            });
        }
    };
    const syncEnds = () => {
        const stop = own('[role="treeitem"][tabindex="0"]')[0];
        own(`${ends} :is(${grids})`).forEach(grid => {
            grid.toggleAttribute('data-tb-skip-tab', grid.closest('[role="treeitem"]') !== stop);
        });
        // The page's records waiting when the tree writes are kept first, and the records of the tree's own writes go.
        const earlier = observer.takeRecords();
        keepPageTabIndexes(earlier);
        endControls().forEach(control => {
            if (!('tbTab' in control.dataset)) {
                control.dataset.tbTab = control.getAttribute('tabindex') ?? '';
            }

            const wanted = control.closest('[role="treeitem"]') === stop && control.dataset.tbTab !== '-1' ? 0 : -1;
            if (control.tabIndex !== wanted) {
                control.tabIndex = wanted;
            }
        });
        observer.takeRecords();
        if (earlier.length > 0) {
            queueMicrotask(() => onMutations([]));
        }
    };
    const makeStop = target => {
        own('[role="treeitem"][tabindex="0"]').forEach(other => { other.tabIndex = -1; });
        target.tabIndex = 0;
        syncEnds();
    };
    const focusRow = target => {
        makeStop(target);
        if (tree.ownerDocument.activeElement !== target) {
            target.focus();
        }
    };
    let order = '';
    // Blazor moves a keyed tree item's markup without telling the tree, so the order goes to the server on a change.
    const reportOrder = () => {
        const ids = own('[data-tree-item]').map(item => item.dataset.treeItem);
        if (ids.join() !== order) {
            order = ids.join();
            callDotNet(events, 'OnItemOrder', ids);
        }
    };
    // A loading or failed row goes once its branch loads or tries again, so focus in it, or the tab stop if focus has
    // left the tree, moves on to the branch's first row, or back to the row it was for.
    let focusedStatus = null;
    const keepStatusFocus = () => {
        if (!focusedStatus || focusedStatus.row.isConnected) {
            return;
        }

        const { owner } = focusedStatus;
        focusedStatus = null;
        if (!owner?.isConnected) {
            return;
        }

        const list = stops();
        const after = list[list.indexOf(owner) + 1];
        const target = after && level(after) > level(owner) ? after : owner;
        const page = tree.ownerDocument;
        if (page.activeElement === page.body || !page.activeElement) {
            focusRow(target);
        } else {
            makeStop(target);
        }
    };
    // When the focused row goes, by a delete, a filter or a row above it closing, focus moves to the nearest row above
    // it if that row closed around it, else to the row now in its place, else to the last row.
    let focusedRow = null;
    const placeOf = row => {
        const list = stops();
        const index = list.indexOf(row);
        const above = [];
        for (let at = index - 1, depth = level(row); at >= 0 && depth > 1; at--) {
            if (level(list[at]) < depth) {
                above.push(list[at]);
                depth = level(list[at]);
            }
        }

        return { row, index, above };
    };
    const keepRowFocus = () => {
        if (focusedRow?.row.isConnected) {
            focusedRow = placeOf(focusedRow.row);
            return;
        }

        if (!focusedRow) {
            return;
        }

        const { index, above } = focusedRow;
        focusedRow = null;
        const list = stops();
        const owner = above.find(row => row.isConnected);
        const target = owner?.getAttribute('aria-expanded') === 'false' ? owner : list[index] ?? list.at(-1);
        const page = tree.ownerDocument;
        if (target && (page.activeElement === page.body || !page.activeElement)) {
            focusRow(target);
        }
    };
    // A declared row whose content holds no rows has no toggle, so that content never shows; warn once per tree.
    // While the tree builds, a row's first child rows aren't rows yet, so the check waits for the build.
    let warned = false;
    const warnAboutHiddenContent = () => {
        const group = !warned && tree.getAttribute('aria-busy') !== 'true' && own('[data-part="group"]')
            .find(group => (group.firstElementChild || group.textContent.trim())
                && group.previousElementSibling?.matches('[role="treeitem"]:not([aria-expanded])'));
        if (group) {
            warned = true;
            const row = group.previousElementSibling;
            console.warn(`Trailblazor: the TbTreeItem "${row.dataset.text}" holds content but no TbTreeItems, so it `
                + 'has no toggle and the content never shows. Set HasChildren to show the content when the row opens.',
                row);
        }
    };
    const onMutations = records => {
        keepPageTabIndexes(records);
        warnAboutHiddenContent();
        keepStatusFocus();
        keepRowFocus();
        syncEnds();
        reportOrder();
        scheduleView();
    };
    const observer = new MutationObserver(onMutations);
    // Every way focus reaches a row, a click included, makes it the tree's one tab stop.
    const onFocusIn = event => {
        if (!owns(event.target)) {
            return;
        }

        const row = event.target.closest(statusRow);
        focusedStatus = row && { row, owner: ownerOf(row) };
        const item = event.target.closest('[role="treeitem"][data-key]');
        focusedRow = item && placeOf(item);
        if (event.target.matches('[role="treeitem"][data-key]')) {
            focusRow(event.target);
            callDotNet(events, 'OnFocus', event.target.dataset.key);
        } else if (event.target === row) {
            focusRow(row);
        } else if (item && item.tabIndex !== 0) {
            // Focus in a row's own control, such as a click on its end's button, makes the row the tab stop, so Tab
            // from the control reaches the row's other controls.
            makeStop(item);
            callDotNet(events, 'OnFocus', item.dataset.key);
        }
    };
    // Focus that leaves the tree for good isn't brought back when its row goes later.
    const onFocusOut = event => queueMicrotask(() => {
        if (event.target.isConnected && !tree.contains(tree.ownerDocument.activeElement)) {
            focusedRow = null;
        }
    });
    // A press on one row released on another clicks the element holding both. In a tree inside another tree's row,
    // that click would bubble up to that row and select it, and as a double-click's second click, open or close it.
    let pressedRow = null;
    let strayClick = false;
    const onPointerDown = event => {
        const row = event.target.closest('[role="treeitem"]');
        pressedRow = row && owns(row) ? row : null;
    };
    // A key's click has a detail of 0, so a press that never reached a click in this tree can't make it stray.
    const strays = event => {
        const row = event.target.closest('[role="treeitem"]');
        return Boolean(event.detail > 0 && pressedRow && !(row && owns(row)) && tree.parentElement?.closest('.tb-tree'));
    };
    const onClick = event => {
        strayClick = strays(event);
        pressedRow = null;
        if (strayClick) {
            event.stopPropagation();
        }
    };
    // A drag stops its own click before onClick sees it, so the press is still set when the double-click arrives.
    const onDoubleClick = event => {
        if (strayClick || strays(event)) {
            event.stopPropagation();
        }
    };
    const onKeyDown = event => {
        const current = event.target;
        // In a rename box the server saves on Enter and cancels on Escape, so neither key may reach a form or a dialog
        // around the tree.
        if (current.matches('[data-part="rename"]') && owns(current) && ['Enter', 'Escape'].includes(event.key)
            && !isComposing(event)) {
            event.preventDefault();
            return;
        }

        // Keys pressed in a row's own controls, such as a field in its end slot, are theirs.
        const status = current.matches(statusRow);
        if ((!current.matches('[role="treeitem"][data-key]') && !status) || !owns(current)) {
            return;
        }

        // Right to left, the arrows mirror as the chevrons do, so the server only hears the logical key.
        const mirrored = { ArrowLeft: 'ArrowRight', ArrowRight: 'ArrowLeft' };
        const key = getComputedStyle(tree).direction === 'rtl' ? mirrored[event.key] ?? event.key : event.key;
        if (event.altKey && event.shiftKey && moveKeys[key] && current.matches('[data-draggable]')) {
            event.preventDefault();
            callDotNet(events, 'OnKey', current.dataset.key, moveKeys[key], false, false);
            return;
        }

        if (event.altKey) {
            return;
        }

        const list = stops();
        const index = list.indexOf(current);
        const expanded = current.getAttribute('aria-expanded');
        // A status row moves for the row it loads for, whose next row in the server's list is the one after it.
        const id = status ? ownerOf(current)?.dataset.key : current.dataset.key;
        const send = key => callDotNet(events, 'OnKey', id, key, event.shiftKey, event.ctrlKey || event.metaKey);
        const find = key => {
            if (!virtual()) {
                return typing.find(rows(), current, key);
            }

            callDotNet(events, 'OnFind', current.dataset.key, typing.type(key));
            return null;
        };
        // Moves to a row this tree hasn't rendered are the server's, which renders the row and focuses it.
        const far = key => {
            send(key);
            return null;
        };
        // Only moving focus works on a status row, and Enter on a failed one tries again.
        if (status && !['ArrowDown', 'ArrowUp', 'Home', 'End', 'ArrowLeft'].includes(key)) {
            if (key === 'Enter' && current.matches('[data-part="failed"]')) {
                event.preventDefault();
                current.querySelector('button')?.click();
            }

            return;
        }

        let next = null;
        switch (key) {
            case 'ArrowDown':
                next = list[index + 1];
                if (virtual() && (next ? !joined(current, next) : place(current) < total() - 1)) {
                    next = far('Next');
                }

                break;
            case 'ArrowUp':
                next = list[index - 1];
                if (virtual() && (next ? !joined(current, next) : place(current) > 0)) {
                    next = status ? null : far('Previous');
                }

                break;
            case 'Home':
                next = list[0];
                if (virtual() && place(next) !== 0) {
                    next = far('First');
                }

                break;
            case 'End':
                next = list.at(-1);
                if (virtual() && place(next) !== total() - 1) {
                    next = far('Last');
                }

                break;
            case 'ArrowRight':
                if (expanded === 'false') {
                    send('ArrowRight');
                } else if (expanded === 'true' && list[index + 1] && level(list[index + 1]) > level(current)) {
                    next = list[index + 1];
                }

                break;
            case 'ArrowLeft':
                if (expanded === 'true') {
                    send('ArrowLeft');
                } else {
                    next = ownerOf(current);
                    if (virtual() && level(current) > 1 && !(next && joined(next, current))) {
                        next = status ? null : far('Parent');
                    }
                }

                break;
            case 'Enter':
            case '*':
                send(event.key);
                break;
            case 'F2':
                if (!current.matches('[data-renamable]')) {
                    return;
                }

                send('F2');
                break;
            case ' ':
                if (typing.typing()) {
                    next = find(' ');
                } else {
                    send(' ');
                }

                break;
            default:
                if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'a') {
                    send('SelectAll');
                } else if (event.key.length === 1 && !event.ctrlKey && !event.metaKey
                    && !('noTypeahead' in tree.dataset)) {
                    next = find(event.key);
                } else {
                    return;
                }
        }

        event.preventDefault();
        if (next) {
            focusRow(next);
            // Shift with an arrow, Home or End extends a multiple selection to the row focus lands on, and sends
            // the row it left in case the range has to start there.
            if (event.shiftKey && ['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key) && next.dataset.key
                && tree.getAttribute('aria-multiselectable') === 'true') {
                callDotNet(events, 'OnExtend', next.dataset.key, id);
            } else if ('followsFocus' in tree.dataset && next.dataset.key && !event.ctrlKey && !event.metaKey) {
                callDotNet(events, 'OnKey', next.dataset.key, 'Follow', false, false);
            }
        }
    };

    // A drag drops before, after or inside the row under the pointer, by where on the row it is; the server says
    // whether it may, and a refusal shows its reason beside the row.
    const reasons = createReasons();
    let sources = [];
    // The row the drag started on, which alone moves to another list of the tree's group.
    let pressed = null;
    let over = null;
    let opening = 0;
    const groupDrop = createGroupDrop(reasons, (other, key, position) =>
        callDotNet(events, 'OnDragOverList', pressed.dataset.key, other.dataset.listId, key, position));
    const clearDrop = () => {
        clearTimeout(opening);
        own('[data-drop]').forEach(row => {
            delete row.dataset.drop;
            delete row.dataset.dropRefused;
            delete row.dataset.dropLevel;
            row.style.removeProperty('--_tb-tree-drop-level');
        });
        reasons.hide(tree);
        over = null;
    };
    const endDrag = () => {
        sources.forEach(row => delete row.dataset.dragging);
        sources = [];
        pressed = null;
        delete tree.dataset.dragging;
        clearDrop();
        groupDrop.clear();
    };
    const showRefusal = (row, text) => {
        row.dataset.dropRefused = '';
        reasons.show(tree, row, text);
    };
    const selected = row => row.getAttribute('aria-selected') === 'true';
    const pointerDrag = createPointerDrag(tree, {
        itemSelector: '[role="treeitem"][data-draggable]',
        ownsPress: owns,
        ignoreSelector: ':is([data-part="toggle"], [data-part="toggle-space"], [data-part="check"], [data-part="end"], '
            + '[data-part="insert"], [data-part="rename"])',
        // Dragging a selected row moves every selected row that can move. While it runs, the insert slots on the
        // rows' edges let the pointer through to the rows.
        onStart: row => {
            pressed = row;
            sources = selected(row) ? rows().filter(other => selected(other) && other.matches('[data-draggable]'))
                : [row];
            sources.forEach(source => { source.dataset.dragging = ''; });
            tree.dataset.dragging = '';
        },
        onMove: event => {
            const element = tree.ownerDocument.elementFromPoint(event.clientX, event.clientY);
            const other = groupListAt(element, tree);
            if (other) {
                clearDrop();
                groupDrop.dragOver(other, element, event);
                return;
            }

            groupDrop.clear();
            const under = element?.closest('[role="treeitem"][data-key]');
            if (!under || !owns(under) || sources.includes(under)) {
                clearDrop();
                return;
            }

            const box = under.getBoundingClientRect();
            const list = rows();
            const places = tree.dataset.movePositions;
            const at = (event.clientY - box.top) / box.height;
            const drop = outerDrop(treeDrop(under, list[list.indexOf(under) + 1], at, places), list, event.clientX,
                places);
            if (!drop || sources.includes(drop.row)) {
                clearDrop();
                return;
            }

            const { row, position } = drop;
            const line = drop.line ?? row;
            if (over?.row === row && over.position === position) {
                return;
            }

            clearDrop();
            line.dataset.drop = position.toLowerCase();
            if (drop.line) {
                line.dataset.dropLevel = String(drop.level);
                line.style.setProperty('--_tb-tree-drop-level', String(drop.level));
            }
            const current = over = { row, position };
            // Resting on a closed row opens it, so the drop can go among its children.
            if (position === 'Inside' && row.getAttribute('aria-expanded') === 'false') {
                opening = setTimeout(
                    () => callDotNet(events, 'OnKey', row.dataset.key, 'Open', false, false), openOnRest);
            }
            callDotNet(events, 'OnDragOver', sources.map(source => source.dataset.key), row.dataset.key,
                position).then(check => {
                if (over === current && check && !check.allowed) {
                    showRefusal(line, check.reason);
                }
            });
        },
        // The server checks the drop again, and says why when it refuses.
        onDrop: () => {
            const target = over;
            const across = groupDrop.over;
            const key = pressed?.dataset.key;
            const moved = sources.map(source => source.dataset.key);
            endDrag();
            if (across && key) {
                callDotNet(events, 'OnDropList', key, across.list.dataset.listId, across.item?.dataset.key ?? null,
                    across.position);
            } else if (target) {
                tree.dispatchEvent(new CustomEvent('tb-tree-drop', {
                    bubbles: true,
                    detail: { rows: moved, target: target.row.dataset.key, position: target.position },
                }));
            }
        },
        onCancel: endDrag,
    });

    // A virtualized tree tells the server which rows are in view, with some to spare either side, as the tree or the
    // page scrolls. The tree scrolls its own rows, which start below its border, and every row is one height.
    const firstRow = () => tree.querySelector(':scope > .tb-tree__item');
    const rowSize = () => parseFloat(getComputedStyle(firstRow()).height);
    const reportView = rowsNearView(tree, () => tree.getBoundingClientRect().top + tree.clientTop - tree.scrollTop,
        rowSize, (start, count) => callDotNet(events, 'OnView', start, count));
    // With no row yet there's no height to count rows by, so the server's first window stands until rows arrive.
    const frame = frames(tree, () => firstRow() && reportView());
    const scheduleView = () => {
        if (virtual()) {
            frame.request();
        }
    };

    tree.addEventListener('focusin', onFocusIn);
    tree.addEventListener('focusout', onFocusOut);
    tree.addEventListener('pointerdown', onPointerDown);
    tree.addEventListener('click', onClick);
    tree.addEventListener('dblclick', onDoubleClick);
    tree.addEventListener('keydown', onKeyDown);
    observer.observe(tree, { childList: true, subtree: true, attributes: true, attributeFilter: ['tabindex'] });
    // A tree whose box grows, as in a pane being resized, shows more rows without anything scrolling.
    const resize = watchSizes(scheduleView);
    resize.observe(tree);
    document.addEventListener('scroll', scheduleView, { capture: true, passive: true });
    addEventListener('resize', scheduleView);
    syncEnds();
    reportOrder();
    scheduleView();
    warnAboutHiddenContent();
    tree.dataset.ready = '';
    return keepHandle(tree, {
        // A row's rename box takes focus with its text selected, so typing replaces it.
        focusRename() {
            const box = own('[data-part="rename"]')[0];
            box?.focus();
            box?.select();
        },
        dispose() {
            frame.cancel();
            resize.disconnect();
            document.removeEventListener('scroll', scheduleView, { capture: true });
            removeEventListener('resize', scheduleView);
            pointerDrag.dispose();
            reasons.hideAll();
            observer.disconnect();
            clearTimeout(opening);
            tree.removeEventListener('focusin', onFocusIn);
            tree.removeEventListener('focusout', onFocusOut);
            tree.removeEventListener('pointerdown', onPointerDown);
            tree.removeEventListener('click', onClick);
            tree.removeEventListener('dblclick', onDoubleClick);
            tree.removeEventListener('keydown', onKeyDown);
        },
    });
}
