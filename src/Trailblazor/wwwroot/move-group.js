import { createAnchoredPosition } from './anchored-position.js';
import { viewOf } from './pages.js';
import { outerDrop, treeDrop } from './tree-drop.js';

// Drags between the lists of a move group: sortable lists, grids' bodies, tree views and drop zones. sortable.js and
// tree-view.js share these, so an item dragged from either lands, and shows why not, the same way in each kind of list.

export const rightToLeft = element => viewOf(element).getComputedStyle(element).direction === 'rtl';
// A list with Row lays its items out in a row. With Row or Wrap, a drag looks for the nearest item on both axes.
export const inRow = list => 'row' in list.dataset;
export const onBothAxes = list => inRow(list) || 'wrap' in list.dataset;
const isTree = list => list.classList.contains('tb-tree');
// A drop zone takes an item dropped anywhere on it.
const isZone = list => list.classList.contains('tb-drop-zone');

// The list of from's group under element, other than from itself, or null.
export function groupListAt(element, from) {
    const other = element?.closest('[data-sortable], .tb-tree[data-group]');
    return other && other !== from && from.dataset.group && other.dataset.group === from.dataset.group ? other : null;
}

// The item of the list nearest the pointer, for a list on both axes, where the pointer can be between items on either
// axis.
export function nearest(items, event) {
    let found = null;
    let shortest = Infinity;
    for (const each of items) {
        const box = each.getBoundingClientRect();
        const distance = Math.hypot(Math.max(box.left - event.clientX, 0, event.clientX - box.right),
            Math.max(box.top - event.clientY, 0, event.clientY - box.bottom));
        if (distance < shortest) {
            [found, shortest] = [each, distance];
        }
    }

    return found;
}

// Whether the pointer is over the half of the item that comes first: its top half, or in a row the half that comes
// first in reading order.
export function beforeMiddle(list, item, event) {
    const box = item.getBoundingClientRect();
    if (!inRow(list)) {
        return event.clientY < box.top + box.height / 2;
    }

    const middle = box.left + box.width / 2;
    return rightToLeft(list) ? event.clientX > middle : event.clientX < middle;
}

// The nearest box that clips the element sideways, such as a grid's scroll box, which a reason stays within.
const clipOf = element => {
    for (let around = element.parentElement; around; around = around.parentElement) {
        if (viewOf(around).getComputedStyle(around).overflowX !== 'visible') {
            return around;
        }
    }

    return null;
};

// The reasons a drop is refused, each shown in its list's drop-reason box. A sortable list's or grid's box shows in the
// top layer under the refused item, so a box around the list that scrolls or clips it can't hide it, and keeps the item
// it sits under and its placement. A tree's box sits in the tree, under the refused row, or under its last row for a
// drop past them.
export function createReasons() {
    const shown = new Map();
    const boxOf = root => root.querySelector(':scope > [data-part="drop-reason"]');
    const hide = root => {
        const box = root && boxOf(root);
        if (!box) {
            return;
        }

        if (isTree(root)) {
            box.hidden = true;
            return;
        }

        shown.get(box)?.placement.dispose();
        shown.delete(box);
        if (box.matches(':popover-open')) {
            box.hidePopover();
        }
    };
    const show = (root, element, text) => {
        const box = boxOf(root);
        if (!box || !text) {
            return;
        }

        box.textContent = text;
        if (isTree(root)) {
            const rows = element === root ? [...root.querySelectorAll('[role="treeitem"][data-key]')] : [element];
            const row = rows.at(-1);
            box.style.insetBlockStart = `${row ? row.offsetTop + row.offsetHeight : 0}px`;
            box.hidden = false;
            return;
        }

        if (shown.get(box)?.element !== element) {
            hide(root);
            box.showPopover();
            const placement = createAnchoredPosition(box, element,
                { side: 'Bottom', align: 'Start', offset: 0, within: clipOf(element) });
            shown.set(box, { element, placement });
        }
    };
    return { show, hide, hideAll: () => [...shown.keys()].forEach(box => hide(box.parentElement)) };
}

// The list whose drop-reason box a drop on the list shows in: a sortable list's or a grid's root, the tree or the
// zone.
const rootOf = list => list.closest('.tb-tree, .tb-sortable, .tb-data-grid, .tb-drop-zone') ?? list;

const itemsOf = list => [...list.children].filter(item => item.matches('[data-part="item"], tr[data-part="row"]'));

// Over a sortable list or a grid, the item goes before or after the item under the pointer, by the nearest gap between
// or past its items, or into the list when it's empty.
const flatSpot = (list, element, event) => {
    let item = element;
    while (item && item.parentElement !== list) {
        item = item.parentElement;
    }

    const all = itemsOf(list);
    const target = (item && all.includes(item) ? item : null) ?? (onBothAxes(list) ? nearest(all, event)
        : all.find(each => beforeMiddle(list, each, event)) ?? all.at(-1)) ?? null;
    return { item: target, position: target && beforeMiddle(list, target, event) ? 'Before' : 'After' };
};

// Over a tree's row, the item goes before, into or after it, as a drag within the tree does, including after an open
// row from the last row of its branch. Past its rows, or in an empty tree, it goes after its last top-level row, or
// where the tree's MovePositions allow.
const treeSpot = (tree, element, event) => {
    const rows = [...tree.querySelectorAll('[role="treeitem"][data-key]')]
        .filter(row => row.closest('.tb-tree') === tree);
    const row = element.closest('[role="treeitem"][data-key]');
    if (!rows.includes(row)) {
        return { item: null, position: 'After' };
    }

    const box = row.getBoundingClientRect();
    const places = tree.dataset.movePositions;
    const drop = outerDrop(treeDrop(row, rows[rows.indexOf(row) + 1], (event.clientY - box.top) / box.height, places),
        rows, event.clientX, places);
    return drop ? { item: drop.row, position: drop.position, line: drop.line, level: drop.level } : null;
};

// A drag over the other lists of a group. Each list marks where the item would land, the item it goes before, after or
// into with data-drop, or the list itself with data-drop="end" for its end or a drop zone, and check asks the server
// whether it may, with that list, the key of the item (null for the end) and the place: Before, After or, in a tree,
// Inside.
export function createGroupDrop(reasons, check) {
    let over = null;
    const clear = () => {
        if (over) {
            delete over.marked.dataset.drop;
            delete over.marked.dataset.dropRefused;
            delete over.marked.dataset.dropLevel;
            over.marked.style.removeProperty('--_tb-tree-drop-level');
            reasons.hide(rootOf(over.list));
        }

        over = null;
    };
    const dragOver = (list, element, event) => {
        const spot = isZone(list) ? { item: null, position: 'After' }
            : isTree(list) ? treeSpot(list, element, event) : flatSpot(list, element, event);
        if (!spot) {
            clear();
            return;
        }

        if (over?.list === list && over.item === spot.item && over.position === spot.position) {
            return;
        }

        clear();
        const marked = spot.line ?? spot.item ?? list;
        marked.dataset.drop = spot.item ? spot.position.toLowerCase() : 'end';
        if (spot.line) {
            marked.dataset.dropLevel = String(spot.level);
            marked.style.setProperty('--_tb-tree-drop-level', String(spot.level));
        }

        const current = over = { list, marked, ...spot };
        check(list, spot.item?.dataset.key ?? null, spot.position).then(answer => {
            if (over === current && answer && !answer.allowed) {
                marked.dataset.dropRefused = '';
                reasons.show(rootOf(list), marked, answer.reason);
            }
        });
    };
    return {
        dragOver,
        clear,
        // Where the drag would drop now, or null when it isn't over another list.
        get over() {
            return over;
        },
    };
}
