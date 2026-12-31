import { createPointerDrag } from './pointer-drag.js';
import { callDotNet } from './dotnet-call.js';
import { stopKeepingFocusNear } from './focus-scope.js';
import { frames, rowsNearView, watchSizes } from './pages.js';
import { beforeMiddle, createGroupDrop, createReasons, groupListAt, inRow, nearest, onBothAxes, rightToLeft }
    from './move-group.js';
import { cellIndent, outerDrop, treeDrop } from './tree-drop.js';
import { keepHandle } from './handles.js';

const moveKeys = ['ArrowUp', 'ArrowDown', 'Home', 'End'];
// A tree grid's handle moves its row past its neighbors, into the row above or out of its parent, as Alt+Shift with
// an arrow does on a tree view's row.
const treeKeys = { ArrowUp: 'MoveUp', ArrowDown: 'MoveDown', ArrowRight: 'Indent', ArrowLeft: 'Outdent' };

// How long the move keys pressed during a move wait for the app to answer it.
const answerWithin = 5000;

// A key's move to another list draws the item anew there, so until the app answers, a move key pressed next would go to
// the item's old handle, or to nothing once that's gone. Such keys wait here and then go to the item's handle where it
// is by then, one at a time, since a list makes one move at a time.
let following = null;

// Follows the item of the handle whose key was sent; `moved` gives the handle it has once the app has answered, which
// gets focus unless the user has gone on to something else.
async function follow(handle, moved) {
    const own = following ??= holdKeys(handle.ownerDocument);
    const { page, keys } = own;
    own.sent(handle);
    stopKeepingFocusNear(handle);
    const next = await moved;
    // The user is moving another item by now, and only that one's answer places focus.
    if (following && own !== following) {
        return;
    }

    if (page.activeElement === handle || page.activeElement === page.body) {
        next?.focus();
    }

    // The keys no longer wait, as after a press of the pointer.
    if (!following) {
        return;
    }

    // A key that makes a move follows it in turn, and the rest wait for that one.
    own.waiting = false;
    while (keys.length > 0 && !own.waiting && page.activeElement === next) {
        next.dispatchEvent(new KeyboardEvent('keydown', { key: keys.shift(), bubbles: true, cancelable: true }));
    }

    if (!own.waiting) {
        own.stop();
    }
}

function holdKeys(page) {
    let handle = null;
    let limit = 0;
    const onKeyDown = event => {
        // The keys passed on aren't trusted.
        if (!event.isTrusted) {
            return;
        }

        if (event.target !== handle && event.target !== page.body) {
            own.stop();
        } else if ([...moveKeys, 'ArrowLeft', 'ArrowRight'].includes(event.key) && !event.altKey && !event.ctrlKey
            && !event.metaKey && !event.shiftKey) {
            event.preventDefault();
            event.stopPropagation();
            if (!event.repeat) {
                own.keys.push(event.key);
            }
        }
    };
    const own = {
        page,
        keys: [],
        waiting: false,
        sent(from) {
            handle = from;
            own.waiting = true;
            clearTimeout(limit);
            limit = setTimeout(own.stop, answerWithin);
        },
        stop() {
            clearTimeout(limit);
            page.removeEventListener('keydown', onKeyDown, { capture: true });
            page.removeEventListener('pointerdown', own.stop, { capture: true });
            following = null;
        },
    };
    page.addEventListener('keydown', onKeyDown, { capture: true });
    // A press means the user has moved on.
    page.addEventListener('pointerdown', own.stop, { capture: true });
    return own;
}

// An item that can't move has no handle, though a list inside it may have handles of its own.
const triggerIn = (list, item) => [...item?.querySelectorAll('[data-part="handle"] [data-part="trigger"]') ?? []]
    .find(trigger => trigger.closest('[data-sortable]') === list);

// Moves the items of a list, or the rows of a grid's body, by dragging a handle or with the arrow keys on it. The
// server makes each move, so this only names the item, by its key, and where it went: before or after another item. A
// drop zone's one item moves only to the other lists of its group.
export function attachSortable(list, events, itemSelector = '[data-part="item"]') {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!list) {
        return null;
    }

    const root = list.closest('.tb-sortable, .tb-data-grid, .tb-drop-zone') ?? list;
    const items = () => [...list.children].filter(item => item.matches(itemSelector));
    // The lists of this list's group that Left and Right move an item between, in the order they appear; a drop zone
    // is reached from the handle's menu instead.
    const group = list.dataset.group;
    const groupLists = () => group ? [...list.ownerDocument.querySelectorAll('[data-sortable]:not(.tb-drop-zone)')]
        .filter(other => other.dataset.group === group) : [];
    // A list or grid inside an item has handles and items of its own, which are its business.
    const ownItem = element => {
        const item = element?.closest('[data-sortable]') === list ? element.closest(itemSelector) : null;
        return item?.parentElement === list ? item : null;
    };
    const handleOf = element => element?.closest('[data-part="handle"]');
    const triggerOf = item => triggerIn(list, item);
    // A tree grid's body names the places its rows may go relative to another row: before, inside or after it.
    const treePlaces = () => list.dataset.movePositions;
    let source = null;
    let over = null;
    // The handle a drag was released on, whose click would open its menu. A touch drag sends no click, so the next
    // press or key clears it.
    let draggedHandle = null;

    // A grid renders its reason box only once the app handles moves, so it is looked up when needed.
    const reasons = createReasons();
    // A drag over another list of the group: a sortable list, a grid's body or a tree view.
    const groupDrop = createGroupDrop(reasons, (other, key, position) =>
        callDotNet(events, 'OnDragOverList', source.dataset.key, other.dataset.listId, key, position));

    // Clears the marks of a drag over this list's own items.
    const clearOwn = () => {
        items().forEach(element => {
            delete element.dataset.drop;
            delete element.dataset.dropRefused;
            delete element.dataset.dropLevel;
            element.style.removeProperty('--_tb-data-grid-drop-inset');
        });
        reasons.hide(root);
        over = null;
    };
    const clearDrop = () => {
        clearOwn();
        groupDrop.clear();
    };

    const showRefusal = (element, text) => {
        element.dataset.dropRefused = '';
        reasons.show(root, element, text);
    };

    // Over a tree grid's row, the dragged row goes before, inside or after it, as over a tree view's row, including
    // after an open row from the last row of its branch.
    const dragOverTreeRow = (item, event, places) => {
        const box = item.getBoundingClientRect();
        const all = items();
        const drop = outerDrop(treeDrop(item, all[all.indexOf(item) + 1], (event.clientY - box.top) / box.height,
            places), all, event.clientX, places, cellIndent);
        if (!drop || drop.row === source) {
            clearDrop();
            return;
        }

        const { row, position } = drop;
        const line = drop.line ?? row;
        if (over?.item === row && over.position === position) {
            return;
        }

        clearDrop();
        line.dataset.drop = position.toLowerCase();
        if (drop.line) {
            line.dataset.dropLevel = String(drop.level);
            line.style.setProperty('--_tb-data-grid-drop-inset', `${lineInset(line, drop.level)}px`);
        }

        const current = over = { item: row, position };
        callDotNet(events, 'OnTreeDragOver', source.dataset.key, row.dataset.key, position).then(check => {
            if (over === current && check && !check.allowed) {
                showRefusal(line, check.reason);
            }
        });
    };
    // How far in from its tree cell's start edge a line at this level starts.
    const lineInset = (line, level) => {
        const { start, indent } = cellIndent(line);
        const cell = line.querySelector(':scope > [data-part="tree-cell"]');
        const [box, own] = [line.getBoundingClientRect(), cell.getBoundingClientRect()];
        return start + level * indent - (rightToLeft(list) ? box.right - own.right : own.left - box.left);
    };

    // The move key the server hears for a key pressed on a handle, or null for another key. In a row, Left and Right
    // step back or on in reading order, which the server hears as Up and Down. A tree grid's handle takes plain Up
    // and Down, as a grid's does, and Alt+Shift with any arrow, mirrored right to left, as a tree view's row does;
    // plain Left and Right are left to move between cells.
    const moveKey = event => {
        const { key } = event;
        // A drop zone's item has no place to step to, so Up and Down open the handle's menu.
        if (list.classList.contains('tb-drop-zone')) {
            return null;
        }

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
        const moved = callDotNet(events, 'OnKey', item.dataset.key, key);
        if (following) {
            const handle = triggerOf(item);
            follow(handle, moved.then(() => handle));
        }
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
            const handle = triggerOf(item);
            const inTarget = key => {
                const moved = [...target.children].find(child => child.dataset.key === key);
                return triggerIn(target, moved) ?? moved;
            };
            follow(handle, callDotNet(events, 'OnListKey', item.dataset.key, target.dataset.listId)
                .then(key => key ? inTarget(key) : handle));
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
        itemSelector: '[data-part="handle"] [data-part="trigger"]:not(:disabled, [aria-disabled="true"])',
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
            const other = groupListAt(element, list);
            if (source && other) {
                clearOwn();
                groupDrop.dragOver(other, element, event);
                return;
            }

            groupDrop.clear();

            let item = element;
            while (item && item.parentElement !== list) {
                item = item.parentElement;
            }

            if (!item?.matches(itemSelector) && onBothAxes(list) && list.contains(element)) {
                item = nearest(items(), event);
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
            const across = groupDrop.over;
            const moved = source;
            draggedHandle = handleOf(triggerOf(moved));
            endDrag();
            if (across && moved) {
                callDotNet(events, 'OnDropList', moved.dataset.key, across.list.dataset.listId,
                    across.item?.dataset.key ?? null, across.position);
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

    list.closest('.tb-sortable, .tb-drop-zone')?.setAttribute('data-ready', '');
    return keepHandle(list, {
        // Blazor may move the item's element, which takes focus off its handle, so the server gives it back here. An
        // item that can't move from its new place has no handle, so it takes focus itself.
        focusHandle(key) {
            // An item is being moved by keys that wait, and only the answer to them places focus.
            if (following) {
                return;
            }

            const item = items().find(item => item.dataset.key === key);
            (triggerOf(item) ?? item)?.focus();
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
            reasons.hideAll();
        },
    });
}
