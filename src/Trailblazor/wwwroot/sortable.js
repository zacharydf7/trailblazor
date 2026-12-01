import { createAnchoredPosition } from '../Trailblazor.Primitives/anchored-position.js';
import { createPointerDrag } from '../Trailblazor.Primitives/pointer-drag.js';
import { callDotNet } from '../Trailblazor.Primitives/dotnet-call.js';
import { frames, rowsNearView, viewOf, watchSizes } from '../Trailblazor.Primitives/pages.js';
import { treeDrop } from './tree-drop.js';

const moveKeys = ['ArrowUp', 'ArrowDown', 'Home', 'End'];
// A tree grid's handle moves its row past its neighbors, into the row above or out of its parent, as Alt+Shift with
// an arrow does on a tree view's row.
const treeKeys = { ArrowUp: 'MoveUp', ArrowDown: 'MoveDown', ArrowRight: 'Indent', ArrowLeft: 'Outdent' };
const rightToLeft = element => viewOf(element).getComputedStyle(element).direction === 'rtl';
// A list with Row lays its items out in a row. With Row or Wrap, a drag looks for the nearest item on both axes.
const inRow = list => 'row' in list.dataset;
const onBothAxes = list => inRow(list) || 'wrap' in list.dataset;

// Moves the items of a list, or the rows of a grid's body, by dragging a handle or with the arrow keys on it. The
// server makes each move, so this only names the item, by its key, and where it went: before or after another item.
export function attachSortable(list, events, itemSelector = '[data-part="item"]') {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!list) {
        return null;
    }

    const rootOf = element => element.closest('.tb-sortable, .tb-data-grid') ?? element;
    const root = rootOf(list);
    // Another list of the group may be a sortable list or a grid's body, whose items are its rows.
    const items = (of = list) => [...of.children]
        .filter(item => item.matches(of === list ? itemSelector : '[data-part="item"], tr[data-part="row"]'));
    // The lists of this list's group, which an item can move between, in the order they appear.
    const group = list.dataset.group;
    const groupLists = () => group ? [...list.ownerDocument.querySelectorAll('[data-sortable]')]
        .filter(other => other.dataset.group === group) : [];
    // A list or grid inside an item has handles and items of its own, which are its business.
    const ownItem = element => {
        const item = element?.closest('[data-sortable]') === list ? element.closest(itemSelector) : null;
        return item?.parentElement === list ? item : null;
    };
    const handleOf = element => element?.closest('[data-part="handle"]');
    const triggerOf = item => item?.querySelector('[data-part="handle"] [data-part="trigger"]');
    // A tree grid's body names the places its rows may go relative to another row: before, inside or after it.
    const treePlaces = () => list.dataset.movePositions?.split(' ');
    let source = null;
    let over = null;
    // The handle a drag was released on, whose click would open its menu. A touch drag sends no click, so the next
    // press or key clears it.
    let draggedHandle = null;

    // A grid renders its reason box only once the app handles moves, so it is looked up when needed.
    const reason = (of = root) => of.querySelector(':scope > [data-part="drop-reason"]');
    // A reason shows in the top layer under the refused item, so a box around the list that scrolls or clips it can't
    // hide it. Each shown box keeps the item it sits under and its placement.
    const shown = new Map();
    // The nearest box that clips the item sideways, such as a grid's scroll box, which the reason stays within.
    const clipOf = element => {
        for (let around = element.parentElement; around; around = around.parentElement) {
            if (viewOf(around).getComputedStyle(around).overflowX !== 'visible') {
                return around;
            }
        }

        return null;
    };
    const hideReason = box => {
        shown.get(box)?.placement.dispose();
        shown.delete(box);
        if (box.matches(':popover-open')) {
            box.hidePopover();
        }
    };

    // A drag over another list of the group marks that list, or its item, and shows a refusal in its own box.
    const clearDrop = () => {
        const marked = over?.list ? [over.list, ...items(over.list)] : [];
        [...items(), ...marked].forEach(element => {
            delete element.dataset.drop;
            delete element.dataset.dropRefused;
        });
        for (const box of [reason(), over?.list && reason(rootOf(over.list))]) {
            if (box) {
                hideReason(box);
            }
        }

        over = null;
    };

    const showRefusal = (element, text, of = root) => {
        element.dataset.dropRefused = '';
        const box = reason(of);
        if (box && text) {
            box.textContent = text;
            if (shown.get(box)?.element !== element) {
                hideReason(box);
                box.showPopover();
                const placement = createAnchoredPosition(box, element,
                    { side: 'Bottom', align: 'Start', offset: 0, within: clipOf(element) });
                shown.set(box, { element, placement });
            }
        }
    };

    // The item of the list nearest the pointer, for a list on both axes, where the pointer can be between items on
    // either axis.
    const nearest = (of, event) => {
        let found = null;
        let shortest = Infinity;
        for (const each of items(of)) {
            const box = each.getBoundingClientRect();
            const distance = Math.hypot(Math.max(box.left - event.clientX, 0, event.clientX - box.right),
                Math.max(box.top - event.clientY, 0, event.clientY - box.bottom));
            if (distance < shortest) {
                [found, shortest] = [each, distance];
            }
        }

        return found;
    };

    // Whether the pointer is over the half of the item that comes first: its top half, or in a row the half that
    // comes first in reading order.
    const beforeMiddle = (of, item, event) => {
        const box = item.getBoundingClientRect();
        if (!inRow(of)) {
            return event.clientY < box.top + box.height / 2;
        }

        const middle = box.left + box.width / 2;
        return rightToLeft(of) ? event.clientX > middle : event.clientX < middle;
    };

    // Over another list of the group, the item goes before or after the item under the pointer, by the nearest gap
    // between or past its items, or into the list when it's empty.
    const dragOverList = (other, element, event) => {
        let item = element;
        while (item && item.parentElement !== other) {
            item = item.parentElement;
        }

        const all = items(other);
        const target = (item && all.includes(item) ? item : null) ?? (onBothAxes(other) ? nearest(other, event)
            : all.find(each => beforeMiddle(other, each, event)) ?? all.at(-1)) ?? null;
        const before = !!target && beforeMiddle(other, target, event);
        if (over?.list === other && over.item === target && over.before === before) {
            return;
        }

        clearDrop();
        const marked = target ?? other;
        marked.dataset.drop = target ? (before ? 'before' : 'after') : 'end';
        const current = over = { list: other, item: target, before };
        callDotNet(events, 'OnDragOverList', source.dataset.key, other.dataset.listId, target?.dataset.key ?? null,
            before).then(check => {
            if (over === current && check && !check.allowed) {
                showRefusal(marked, check.reason, rootOf(other));
            }
        });
    };

    // Over a tree grid's row, the dragged row goes before, inside or after it, as over a tree view's row.
    const dragOverTreeRow = (item, event, places) => {
        const box = item.getBoundingClientRect();
        const all = items();
        const drop = treeDrop(item, all[all.indexOf(item) + 1], (event.clientY - box.top) / box.height, places);
        if (!drop || drop.row === source) {
            clearDrop();
            return;
        }

        const { row, position } = drop;
        if (over?.item === row && over.position === position) {
            return;
        }

        clearDrop();
        row.dataset.drop = position.toLowerCase();
        const current = over = { item: row, position };
        callDotNet(events, 'OnTreeDragOver', source.dataset.key, row.dataset.key, position).then(check => {
            if (over === current && check && !check.allowed) {
                showRefusal(row, check.reason);
            }
        });
    };

    // The move key the server hears for a key pressed on a handle, or null for another key. In a row, Left and Right
    // step back or on in reading order, which the server hears as Up and Down. A tree grid's handle takes plain Up
    // and Down, as a grid's does, and Alt+Shift with any arrow, mirrored right to left, as a tree view's row does;
    // plain Left and Right are left to move between cells.
    const moveKey = event => {
        const { key } = event;
        if (treePlaces()) {
            const mirrored = { ArrowLeft: 'ArrowRight', ArrowRight: 'ArrowLeft' };
            const plain = !event.altKey && !event.shiftKey && (key === 'ArrowUp' || key === 'ArrowDown');
            return !event.ctrlKey && !event.metaKey && (plain || event.altKey && event.shiftKey)
                ? treeKeys[rightToLeft(list) ? mirrored[key] ?? key : key] ?? null : null;
        }

        if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) {
            return null;
        }

        if (!inRow(list)) {
            return moveKeys.includes(key) ? key : null;
        }

        if (key === 'ArrowLeft' || key === 'ArrowRight') {
            return (key === 'ArrowRight') !== rightToLeft(list) ? 'ArrowDown' : 'ArrowUp';
        }

        return key === 'Home' || key === 'End' ? key : null;
    };

    // Heard before the menu's own keys, which would open it on the up and down arrows.
    const onKeyDown = event => {
        draggedHandle = null;
        const item = ownItem(event.target.closest?.('[data-part="handle"] [data-part="trigger"]'));
        const key = moveKey(event);
        if (!item || !key) {
            return;
        }

        event.preventDefault();
        event.stopPropagation();
        callDotNet(events, 'OnKey', item.dataset.key, key);
    };
    // Left and Right move the item to the list before or after this one in its group, the other way around in
    // right-to-left text, and in a row Up and Down do. They're heard before the menu's own keys too. A grid's rows
    // move to the other lists from their handles' menus, since a grid's Left and Right go between cells.
    const onSideKeyDown = event => {
        const item = ownItem(event.target.closest?.('[data-part="handle"] [data-part="trigger"]'));
        const keys = inRow(list) ? ['ArrowUp', 'ArrowDown'] : ['ArrowLeft', 'ArrowRight'];
        if (!item || !group || root !== list.closest('.tb-sortable') || !keys.includes(event.key) || event.altKey
            || event.ctrlKey || event.metaKey || event.shiftKey) {
            return;
        }

        // In a board with lanes, Left and Right move a card only to the lists in its own lane.
        const laneOf = element => element.closest('[data-lane]')?.dataset.lane;
        const lists = groupLists().filter(other => laneOf(other) === laneOf(list));
        const forward = inRow(list) ? event.key === 'ArrowDown' : (event.key === 'ArrowRight') !== rightToLeft(list);
        const target = lists[lists.indexOf(list) + (forward ? 1 : -1)];
        // At the first or last list, Up and Down in a row would otherwise open the menu.
        if (target || inRow(list)) {
            event.preventDefault();
            event.stopPropagation();
        }

        if (target) {
            callDotNet(events, 'OnListKey', item.dataset.key, target.dataset.listId);
        }
    };

    // A drag's release would open the handle's menu, so that click goes nowhere.
    const onClick = event => {
        if (draggedHandle?.contains(event.target)) {
            event.preventDefault();
            event.stopPropagation();
        }

        draggedHandle = null;
    };

    const pointerDrag = createPointerDrag(list, {
        itemSelector: '[data-part="handle"] [data-part="trigger"]:not(:disabled)',
        scrollsSideways: () => onBothAxes(list),
        onStart: trigger => {
            source = ownItem(trigger);
            if (source) {
                source.dataset.dragging = '';
                root.dataset.dragging = '';
                hold(source);
            }
        },
        // The item goes before the one under the pointer when it is over that item's first half, else after it. In a
        // list on both axes, anywhere over the list points to its nearest item.
        onMove: event => {
            // Anywhere over one of this list's items counts, a list inside the item included.
            const element = list.ownerDocument.elementFromPoint(event.clientX, event.clientY);
            const other = element?.closest('[data-sortable]');
            if (source && group && other && other !== list && other.dataset.group === group) {
                dragOverList(other, element, event);
                return;
            }

            let item = element;
            while (item && item.parentElement !== list) {
                item = item.parentElement;
            }

            if (!item?.matches(itemSelector) && onBothAxes(list) && list.contains(element)) {
                item = nearest(list, event);
            }

            if (!source || !item?.matches(itemSelector) || item === source) {
                clearDrop();
                return;
            }

            const places = treePlaces();
            if (places) {
                dragOverTreeRow(item, event, places);
                return;
            }

            const before = beforeMiddle(list, item, event);
            const all = items();
            const from = all.indexOf(source);
            const slot = all.indexOf(item) + (before ? 0 : 1);
            if (slot === from || slot === from + 1) {
                clearDrop();
                return;
            }

            if (over?.item === item && over.before === before) {
                return;
            }

            clearDrop();
            item.dataset.drop = before ? 'before' : 'after';
            const current = over = { item, before };
            callDotNet(events, 'OnDragOver', source.dataset.key, item.dataset.key, before).then(check => {
                if (over === current && check && !check.allowed) {
                    showRefusal(item, check.reason);
                }
            });
        },
        onDrop: () => {
            const target = over;
            const moved = source;
            draggedHandle = handleOf(triggerOf(moved));
            endDrag();
            if (target?.list && moved) {
                callDotNet(events, 'OnDropList', moved.dataset.key, target.list.dataset.listId,
                    target.item?.dataset.key ?? null, target.before);
            } else if (target?.position && moved) {
                callDotNet(events, 'OnTreeDrop', moved.dataset.key, target.item.dataset.key, target.position);
            } else if (target && moved) {
                callDotNet(events, 'OnDrop', moved.dataset.key, target.item.dataset.key, target.before);
            }
        },
        // A drag that is called off, as by Escape, ends before its release, whose click would open the menu. A finger
        // that lifts without having moved the item has only tapped slowly, and its click opens the menu as a tap does.
        onCancel: ({ released }) => {
            draggedHandle = released ? null : handleOf(triggerOf(source));
            endDrag();
        },
    });

    function endDrag() {
        if (source) {
            delete source.dataset.dragging;
        }

        source = null;
        delete root.dataset.dragging;
        clearDrop();
    }

    const onPointerDown = () => {
        draggedHandle = null;
    };

    // A list with an item size draws only the items near the view, and tells the server which those are as the page or
    // a box around the list scrolls. Every item is the item size tall, and the list's gap apart.
    const virtual = () => 'itemSize' in list.dataset;
    const measure = rowsNearView(list, () => list.getBoundingClientRect().top,
        () => Number(list.dataset.itemSize) + (parseFloat(getComputedStyle(list).rowGap) || 0),
        (start, count) => callDotNet(events, 'OnView', start, count));
    // A render can take the item size away between the frame's request and its run.
    const frame = frames(list, () => virtual() && measure());
    const scheduleView = () => {
        if (virtual()) {
            frame.request();
        }
    };
    // The item whose handle has focus or is dragged stays drawn, so focus isn't lost when it scrolls out of view.
    const hold = item => {
        if (virtual() && item) {
            callDotNet(events, 'OnHold', item.dataset.key);
        }
    };
    const onFocusIn = event => hold(ownItem(event.target));

    list.addEventListener('keydown', onKeyDown, { capture: true });
    list.addEventListener('keydown', onSideKeyDown, { capture: true });
    list.addEventListener('click', onClick, { capture: true });
    list.addEventListener('pointerdown', onPointerDown, { capture: true });
    list.addEventListener('focusin', onFocusIn);
    // A list that grows, or a window that's resized, can show more items without anything scrolling.
    const resize = watchSizes(scheduleView);
    resize.observe(list);
    document.addEventListener('scroll', scheduleView, { capture: true, passive: true });
    addEventListener('resize', scheduleView);
    scheduleView();

    list.closest('.tb-sortable')?.setAttribute('data-ready', '');
    return {
        // Blazor may move the item's element, which takes focus off its handle, so the server gives it back here.
        focusHandle(key) {
            triggerOf(items().find(item => item.dataset.key === key))?.focus();
        },
        dispose() {
            list.removeEventListener('keydown', onKeyDown, { capture: true });
            list.removeEventListener('keydown', onSideKeyDown, { capture: true });
            list.removeEventListener('click', onClick, { capture: true });
            list.removeEventListener('pointerdown', onPointerDown, { capture: true });
            list.removeEventListener('focusin', onFocusIn);
            frame.cancel();
            resize.disconnect();
            document.removeEventListener('scroll', scheduleView, { capture: true });
            removeEventListener('resize', scheduleView);
            pointerDrag.dispose();
            [...shown.keys()].forEach(hideReason);
        },
    };
}
