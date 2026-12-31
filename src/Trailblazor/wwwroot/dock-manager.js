import { callDotNet } from './dotnet-call.js';
import { createGripDrag } from './grip-drag.js';
import { viewOf, watchSizes } from './pages.js';
import { createPointerDrag, swallowedClicks } from './pointer-drag.js';
import { markScrollEdges } from './scroll-edges.js';
import { autofocusTarget, getTabbables } from './focus-scope.js';
import { hold, release } from './inert.js';
import { showInWindow } from './pop-out.js';
import { nextTab, scrollTabIntoRow, startsWithControl } from './tabs.js';
import { keepHandle } from './handles.js';

const sides = ['x', 'y', 'width', 'height'];

// A moved element loses its scroll positions, and those of what it holds. This notes them, and the returned function
// puts them back. A hidden element has none to note, and can't be given any.
function keepScrolls(element) {
    const scrolled = [element, ...element.querySelectorAll('*')].filter(each => each.scrollTop || each.scrollLeft)
        .map(each => [each, each.scrollTop, each.scrollLeft]);
    return () => {
        for (const [each, top, left] of scrolled) {
            each.scrollTop = top;
            each.scrollLeft = left;
        }
    };
}
const names = { x: 'x', y: 'y', width: 'w', height: 'h' };

// Whether the page has lost its connection to the server, and the docks that hear when that changes. Blazor shows
// a lost connection on the page only. Its own reconnect UI is an element it adds to the body when first needed, and
// shows and hides by its style. An app's own reconnect UI is told each state in an event that doesn't bubble, so
// the document listens for it in the capture phase; an app that handles reconnecting itself can send that event on
// the document.
const connection = { lost: false, heard: new Set() };
const setLost = lost => {
    if (lost !== connection.lost) {
        connection.lost = lost;
        connection.heard.forEach(hear => hear(lost));
    }
};
document.addEventListener('components-reconnect-state-changed',
    event => setLost(/** @type {CustomEvent} */ (event).detail?.state !== 'hide'), { capture: true });
const watchFrameworkUi = () => {
    const ui = document.getElementById('components-reconnect-modal');
    if (ui?.shadowRoot) {
        frameworkUi.observe(ui, { attributes: true, attributeFilter: ['style'] });
        setLost(ui.style.display !== 'none');
    }
};
const frameworkUi = new MutationObserver(watchFrameworkUi);
frameworkUi.observe(document.body, { childList: true });
// Blazor leaves the element in the body once it was needed, so it can be there before this script is.
watchFrameworkUi();

// The dock renders its groups, panels and separators as siblings, each placed by a box in percent of the dock. This
// script keeps each panel after its group's tabs, so Tab and screen readers meet them in reading order; moves
// between tabs with the arrow keys; closes a tab with Delete, Backspace or a middle click; and moves the separators,
// by dragging or with the keys, showing the new boxes at once and reporting the move when it stops; moves a panel
// where its tab is dragged to; has a double-clicked tab's group fill the dock; and moves and resizes the floating
// windows. `reporter` hears it all.
export function attachDock(root, reporter) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!root) {
        return null;
    }

    const parts = name => [...root.children].filter(child => child.dataset.part === name);
    const storageKey = key => `tb-dock:${key}`;
    // The dock's own tab, separator or grip under a target, not one of a dock, tabs or a splitter inside a panel.
    const ownPart = (target, name) => {
        const part = target.closest?.(`.tb-dock__${name}`);
        return part?.closest('.tb-dock') === root ? part : null;
    };

    // Blazor never moves a panel, since a moved element loses its scroll positions, its focus and what its iframes
    // loaded. A panel that joins another group is moved here, with moveBefore where the browser has it, which keeps
    // the iframes. Scroll positions and focus are put back either way, since not every moveBefore keeps them.
    const place = (panel, before) => {
        const putScrollsBack = keepScrolls(panel);
        const active = root.ownerDocument.activeElement;
        const focused = panel.contains(active) ? active : null;
        if (root.moveBefore) {
            root.moveBefore(panel, before);
        } else {
            root.insertBefore(panel, before);
        }

        putScrollsBack();
        if (focused && root.ownerDocument.activeElement !== focused) {
            focused.focus({ preventScroll: true });
        }
    };
    // The groups' rows by their numbers: the docked groups, then the windows. A row needn't have been rendered in
    // that place, since a window can be older than a docked group.
    const groupsInOrder = () => parts('group').sort((a, b) => Number(a.dataset.group) - Number(b.dataset.group));
    // How high a part draws: a window's layer, and below every window for what is docked.
    const layerOf = part => part?.hasAttribute('data-floating')
        ? Number(part.style.getPropertyValue('--tb-dock-z')) : -1;
    // What the dock holds, in reading order: each group's row, its panels, then the separator after the group and
    // that separator's grip.
    const inReadingOrder = () => {
        const [panels, separators, grips, corners] = ['panel', 'separator', 'grip', 'window-grip'].map(parts);
        const edges = [...parts('slide-separator'), ...parts('slide-grip')];
        const after = index => [separators, grips].map(list => list.find(each => Number(each.dataset.index) === index));
        return groupsInOrder().flatMap(group => [group,
            ...panels.filter(panel => panel.dataset.dockGroup === group.dataset.group),
            ...after(Number(group.dataset.group)).filter(Boolean),
            ...corners.filter(corner => corner.dataset.group === group.dataset.group),
            ...(group.hasAttribute('data-edge') ? edges : [])]);
    };
    // Where the browser has no moveBefore, a move reloads an iframe, so a panel that holds one costs far more to move
    // than another panel, and a panel more than a row of tabs or a separator.
    const cost = part => part.dataset.part !== 'panel' ? 1 : part.querySelector('iframe') ? 1000 : 10;
    // Puts the parts in reading order by moving the cheapest set of them: the costliest run of parts already in
    // order stays where it is, and each other part goes before the part that follows it.
    const order = () => {
        const wanted = inReadingOrder();
        const now = [...root.children];
        const places = wanted.map(part => now.indexOf(part));
        const kept = /** @type {number[]} */ (wanted.map(cost));
        const before = wanted.map(() => -1);
        wanted.forEach((part, at) => {
            for (let earlier = 0; earlier < at; earlier++) {
                if (places[earlier] < places[at] && kept[earlier] + cost(part) > kept[at]) {
                    kept[at] = kept[earlier] + cost(part);
                    before[at] = earlier;
                }
            }
        });
        const stays = new Set();
        for (let at = kept.indexOf(Math.max(...kept)); at >= 0; at = before[at]) {
            stays.add(wanted[at]);
        }

        let next = null;
        for (const part of [...wanted].reverse()) {
            if (!stays.has(part)) {
                place(part, next);
            }

            next = part;
        }
    };
    // A tab selected from code may sit outside a row that overflows. Scrolling only the row leaves the page alone.
    // A tab is revealed only as it becomes its row's selected one, so a row the user has since scrolled stays put.
    // A row that changes width before the user scrolls it reveals its tab again from its start, so it keeps no
    // scroll it no longer needs.
    const revealed = new WeakMap();
    // A row with no width yet can't be measured, so it isn't taken as revealed.
    const reveal = row => {
        const tab = row.querySelector(':scope > [aria-selected="true"]');
        const last = revealed.get(row);
        const resized = tab && last?.id === tab.id && last.width !== row.clientWidth && !last.scrolled;
        if (tab && row.clientWidth > 0 && (last?.id !== tab.id || resized)) {
            if (resized) {
                row.scrollTo({ left: 0, behavior: 'instant' });
            }
            scrollTabIntoRow(row, tab);
            revealed.set(row, { id: tab.id, width: row.clientWidth, left: row.scrollLeft, scrolled: false });
        }
    };
    // A scroll away from where the tab was revealed is the user's. The browser's own, as a row can't scroll as far
    // as it was, only brings it as near to there as it can go.
    const noteScroll = event => {
        const [row, last] = [event.currentTarget, revealed.get(event.currentTarget)];
        const nearest = last && Math.min(Math.abs(last.left), row.scrollWidth - row.clientWidth);
        if (last && Math.abs(Math.abs(row.scrollLeft) - nearest) >= 1) {
            last.scrolled = true;
        }
    };
    const rowSizes = watchSizes(entries => entries.forEach(entry => reveal(entry.target)));
    // A tab selected in place changes its attribute. One that arrives already selected changes none, but its panel
    // arrives or moves with it, which changes the dock's children, and every row is looked at again then.
    const selected = new MutationObserver(records => {
        for (const row of new Set(records.map(record => record.target.parentElement))) {
            reveal(row);
        }
    });
    // A row that holds more tabs than fit scrolls with no scrollbar, so each row's sides are marked to fade where
    // tabs are past them.
    const edges = new Map();
    const watchGroups = () => {
        for (const group of parts('group')) {
            const row = group.querySelector('.tb-dock__tabs');
            selected.observe(row, { subtree: true, attributes: true, attributeFilter: ['aria-selected'] });
            rowSizes.observe(row);
            reveal(row);
            if (!edges.has(row)) {
                edges.set(row, markScrollEdges(row));
                row.addEventListener('scroll', noteScroll);
            }
        }

        for (const [row, marks] of [...edges].filter(([row]) => !row.isConnected)) {
            marks.dispose();
            rowSizes.unobserve(row);
            row.removeEventListener('scroll', noteScroll);
            edges.delete(row);
        }
    };
    const added = new MutationObserver(() => {
        order();
        watchGroups();
        stateLimits();
    });
    added.observe(root, { childList: true });
    const regrouped = new MutationObserver(order);
    regrouped.observe(root, { subtree: true, attributes: true, attributeFilter: ['data-dock-group', 'data-group'] });
    order();
    watchGroups();

    // The boxes the separators have moved to since the app last rendered. The app's render of an earlier move would
    // put them back, so they show until data-report says the app has rendered the last move reported.
    const moved = new Map();
    const movedSides = new Map();
    let reports = 0;
    const boxOf = element => moved.get(element) ?? Object.fromEntries(sides.map(side =>
        [side, Number(element.style.getPropertyValue(`--_tb-dock-${names[side]}`))]));
    const sidesOf = separator => movedSides.get(separator) ?? Object.fromEntries(['before', 'after'].map(side => {
        const [x, y, width, height] = separator.dataset[side].split(' ').map(Number);
        return [side, { x, y, width, height }];
    }));
    // A grip sits on its separator's line, so it goes where the separator goes.
    const withGrip = element => element.dataset.part !== 'separator' ? [element]
        : [element, ...parts('grip').filter(grip => grip.dataset.index === element.dataset.index)];
    const show = () => {
        for (const [element, box] of moved) {
            for (const shown of withGrip(element)) {
                for (const side of sides) {
                    shown.style.setProperty(`--_tb-dock-live-${names[side]}`, String(box[side]));
                }
            }
        }
    };
    const settle = () => {
        if (Number(root.dataset.report ?? 0) < reports) {
            show();
            return;
        }

        const separators = [...moved.keys()].filter(element => element.dataset.part === 'separator');
        for (const shown of [...moved.keys()].flatMap(withGrip)) {
            for (const side of sides) {
                shown.style.removeProperty(`--_tb-dock-live-${names[side]}`);
            }
        }

        moved.clear();
        movedSides.clear();
        // A render that keeps the sizes, as after a refused move, leaves the value set during the move, so reset it.
        for (const separator of separators) {
            const { before, after } = sidesOf(separator);
            const length = vertical(separator) ? 'height' : 'width';
            const share = before[length] / (before[length] + after[length]);
            separator.setAttribute('aria-valuenow', String(Math.round(share * 100)));
        }
    };
    const rendered = new MutationObserver(settle);
    rendered.observe(root, { attributes: true, attributeFilter: ['data-report'] });

    const vertical = separator => separator.getAttribute('aria-orientation') === 'horizontal';
    const within = (box, region) => box.x >= region.x - 0.01 && box.y >= region.y - 0.01
        && box.x + box.width <= region.x + region.width + 0.01 && box.y + box.height <= region.y + region.height + 0.01;
    // How far a separator's edge can go along its split, from low to high in percent of the dock: as far as the
    // smallest group on each side allows. When low is past high, nothing can move.
    const reachOf = separator => {
        const [start, length] = vertical(separator) ? ['y', 'height'] : ['x', 'width'];
        const { before, after } = sidesOf(separator);
        // A window floats over the docked parts and keeps its box as they resize.
        const others = [...root.children].filter(child => child !== separator
            && ['group', 'panel', 'separator'].includes(child.dataset.part) && !child.hasAttribute('data-floating'));
        const least = Number(root.dataset.minSize) / (vertical(separator) ? root.clientHeight : root.clientWidth) * 100;
        // The smallest a part can be: the size at which its narrowest group, scaled with the part, is down to the
        // least size.
        const floor = part => least / Math.min(...others
            .filter(element => element.dataset.part === 'group' && within(boxOf(element), part))
            .map(element => boxOf(element)[length] / part[length]));
        return { start, length, before, after, others, low: before[start] + floor(before),
            high: after[start] + after[length] - floor(after) };
    };
    // Where an edge that is sent to a place ends up: as near as its reach lets it, or null when nothing can move.
    const withinReach = ({ low, high }, to) => low <= high ? Math.min(Math.max(to, low), high) : null;
    // Moves a separator's edge to a place along its split, in percent of the dock, as far as it can go. Everything
    // inside the two parts keeps its share of its part. Gives the share the part before has of the two, or null when
    // nothing can move.
    const moveTo = (separator, to) => {
        const reach = reachOf(separator);
        const { start, length, before, after, others } = reach;
        const edge = withinReach(reach, to);
        if (edge === null) {
            return null;
        }

        const parts = /** @type {[object, object][]} */ ([
            [before, { ...before, [length]: edge - before[start] }],
            [after, { ...after, [start]: edge, [length]: after[start] + after[length] - edge }],
        ]);
        const scale = (box, [from, into]) => ({
            ...box,
            [start]: into[start] + (box[start] - from[start]) * into[length] / from[length],
            [length]: box[length] * into[length] / from[length],
        });
        for (const part of parts) {
            for (const element of others.filter(each => within(boxOf(each), part[0]))) {
                // A separator inside the part, or along its far edge, has a side of its own that the part holds.
                if (element.dataset.part === 'separator') {
                    const own = sidesOf(element);
                    movedSides.set(element, {
                        before: within(own.before, part[0]) ? scale(own.before, part) : own.before,
                        after: within(own.after, part[0]) ? scale(own.after, part) : own.after,
                    });
                }

                moved.set(element, scale(boxOf(element), part));
            }
        }

        moved.set(separator, { ...boxOf(separator), [start]: edge });
        movedSides.set(separator, { before: parts[0][1], after: parts[1][1] });
        show();
        const share = parts[0][1][length] / (parts[0][1][length] + parts[1][1][length]);
        separator.setAttribute('aria-valuenow', String(Math.round(share * 100)));
        return share;
    };
    const report = (separator, share) => {
        if (share !== null) {
            reports++;
            callDotNet(reporter, 'OnResize', Number(separator.dataset.index), share, reports);
        }
    };
    // Where the pointer is along a separator's split, in percent of the dock from the side its boxes count from.
    const along = (separator, event) => {
        const box = root.getBoundingClientRect();
        if (vertical(separator)) {
            return (event.clientY - box.top) / box.height * 100;
        }

        return getComputedStyle(root).direction === 'rtl' ? (box.right - event.clientX) / box.width * 100
            : (event.clientX - box.left) / box.width * 100;
    };
    const edgeOf = separator => boxOf(separator)[vertical(separator) ? 'y' : 'x'];
    // The place a separator's edge moves to with a step of this many percent of what its two parts take together, so
    // aria-valuenow moves by as much.
    const stepped = (separator, percent) => {
        const { before, after } = sidesOf(separator);
        const length = vertical(separator) ? 'height' : 'width';
        return edgeOf(separator) + percent * (before[length] + after[length]) / 100;
    };
    // The separator that a press on it, or on its grip's button, drags.
    const pressed = event => {
        const separator = ownPart(event.target, 'separator');
        const grip = separator ? null : ownPart(event.target, 'grip');
        const trigger = grip && event.target.closest('[data-part="trigger"]');
        if (separator || !trigger) {
            return separator ? { separator, grip: null } : null;
        }

        return { separator: parts('separator').find(each => each.dataset.index === grip.dataset.index), grip: trigger };
    };

    // A window moves by the button that starts its row or by the empty part of the row, and resizes by the grip in
    // its corner. Its row, its panels and its grip take the new box at once, as the parts beside a separator do.
    const isRtl = () => getComputedStyle(root).direction === 'rtl';
    const between = (value, low, high) => Math.min(Math.max(value, low), Math.max(low, high));
    // As the stylesheet does, a compact dock draws a window at least 18rem by 14rem but no larger than the dock,
    // moved back inside it. Moves and resizes start from that box, so the window follows the pointer at once.
    const leastWindow = () => {
        const rem = parseFloat(getComputedStyle(root.ownerDocument.documentElement).fontSize);
        return root.hasAttribute('data-compact')
            ? { width: Math.min(100, 18 * rem / root.clientWidth * 100),
                height: Math.min(100, 14 * rem / root.clientHeight * 100) }
            : { width: 0, height: 0 };
    };
    const drawn = box => {
        const least = leastWindow();
        const [width, height] = [Math.max(box.width, least.width), Math.max(box.height, least.height)];
        return { ...box, width, height, x: Math.min(box.x, 100 - width), y: Math.min(box.y, 100 - height) };
    };
    // A side the move or resize left as drawn keeps the size the layout has, so the layout gets no size that a
    // compact dock only drew.
    const toSave = (box, start, stored) => ({ ...box, width: box.width === start.width ? stored.width : box.width,
        height: box.height === start.height ? stored.height : box.height });
    const rowOf = index => groupsInOrder().find(each => each.dataset.group === String(index));
    // A window's row, its panels and its grip, which all carry the row's number.
    const windowParts = row => [...root.children].filter(child => child.hasAttribute('data-floating')
        && (child.dataset.group ?? child.dataset.dockGroup) === row.dataset.group);
    // The box after a move, or after a resize, by this many percent of the dock: whole inside the dock, and no
    // smaller than a group may be or than a layout keeps a window.
    const changed = (start, dx, dy, resize) => {
        if (!resize) {
            return { ...start, x: between(start.x + dx, 0, 100 - start.width),
                y: between(start.y + dy, 0, 100 - start.height) };
        }

        const [least, drawnLeast] = [Number(root.dataset.minSize), leastWindow()];
        return { ...start,
            width: between(start.width + dx, Math.max(10, least / root.clientWidth * 100, drawnLeast.width),
                100 - start.x),
            height: between(start.height + dy, Math.max(10, least / root.clientHeight * 100, drawnLeast.height),
                100 - start.y) };
    };
    const placeWindow = (row, box) => {
        for (const part of windowParts(row)) {
            moved.set(part, box);
        }

        show();
    };
    const reportWindow = (row, box, resize) => {
        reports++;
        callDotNet(reporter, 'OnFloat', tabsOf(row)[0].dataset.panel, box.x, box.y, box.width, box.height, resize,
            reports);
    };
    // Left and Right are sides of the screen, while a window's box counts from the side where text starts.
    const windowStep = (row, step, percent) => {
        const [dx, dy] = { left: [-1, 0], right: [1, 0], up: [0, -1], down: [0, 1], wider: [1, 0], narrower: [-1, 0],
            taller: [0, 1], shorter: [0, -1] }[step];
        const resize = ['wider', 'narrower', 'taller', 'shorter'].includes(step);
        const sideways = (step === 'left' || step === 'right') && isRtl() ? -dx : dx;
        const [stored, start] = [boxOf(row), drawn(boxOf(row))];
        const side = resize ? (dx ? 'width' : 'height') : (dx ? 'x' : 'y');
        const box = changed(start, sideways * percent, dy * percent, resize);
        return { resize, side, from: start[side], asked: start[side] + (dx ? sideways : dy) * percent, box,
            saved: toSave(box, start, stored) };
    };
    const stepWindow = (row, step, percent) => {
        const { resize, saved } = windowStep(row, step, percent);
        placeWindow(row, saved);
        reportWindow(row, saved, resize);
    };
    // A slid-out panel resizes by its inner edge, the one away from its strip. Its box grows from the dock's edge by
    // a percent of the dock, and stays between nine tenths of the dock and a tenth, or the smallest a group may be if
    // that is more.
    const slideRow = () => parts('group').find(row => row.hasAttribute('data-edge'));
    const upright = edge => edge === 'start' || edge === 'end';
    const smallest = edge =>
        Math.max(10, Number(root.dataset.minSize) / (upright(edge) ? root.clientWidth : root.clientHeight) * 100);
    const slid = (start, edge, by) => {
        const size = between((upright(edge) ? start.width : start.height) + by, smallest(edge), 90);
        return upright(edge) ? { ...start, width: size, x: edge === 'end' ? 100 - size : 0 }
            : { ...start, height: size, y: edge === 'bottom' ? 100 - size : 0 };
    };
    // How far a move across the screen takes the edge away from its strip.
    const outward = (edge, dx, dy) =>
        ({ start: isRtl() ? -dx : dx, end: isRtl() ? dx : -dx, top: dy, bottom: -dy })[edge];
    const reportSlide = (row, box) => {
        reports++;
        callDotNet(reporter, 'OnSlide', tabsOf(row)[0].dataset.panel,
            upright(row.dataset.edge) ? box.width : box.height, reports);
    };
    const stepSlide = by => {
        const row = slideRow();
        if (row) {
            const box = slid(boxOf(row), row.dataset.edge, by);
            placeWindow(row, box);
            reportSlide(row, box);
        }
    };
    // Each separator states the least and the most its value can be, as the window splitter pattern asks, and so
    // does a slid-out panel's edge. The script does it, since the limits follow from the dock's size in pixels.
    const stateLimits = () => {
        // A value always lies within its limits: a separator that can't move states the value it has for both, and
        // a value that a smaller dock has left out of reach counts as a limit until the separator moves.
        for (const separator of parts('separator')) {
            const { start, length, before, after, low, high } = reachOf(separator);
            const share = edge => Math.round((edge - before[start]) / (before[length] + after[length]) * 100);
            const now = Number(separator.getAttribute('aria-valuenow'));
            const [least, most] = low <= high ? [Math.min(share(low), now), Math.max(share(high), now)] : [now, now];
            separator.setAttribute('aria-valuemin', String(least));
            separator.setAttribute('aria-valuemax', String(most));
        }

        for (const edge of parts('slide-separator')) {
            const now = Number(edge.getAttribute('aria-valuenow'));
            edge.setAttribute('aria-valuemin', String(Math.min(Math.round(smallest(edge.dataset.edge)), now)));
        }
    };
    // A step that can't go the way it says gets aria-disabled when its menu opens, and a click on it is stopped. The
    // script does it, since the limits follow from the dock's size in pixels and from which way the text runs.
    const stepMenus = '.tb-dock__grip, .tb-dock__slide-grip, .tb-dock__window-move, .tb-dock__window-grip';
    const stepMenuOf = element => {
        const holder = element.closest?.(stepMenus);
        return holder?.closest('.tb-dock') === root ? holder : null;
    };
    // Whether a value that was asked to go toward another got anywhere that way. A value that a smaller dock has left
    // past a limit can only come back, which is the other way.
    const went = (from, toward, reached) => (reached - from) * Math.sign(toward - from) >= 0.01;
    const stepMoves = (holder, step) => {
        const by = step === 'larger' ? 10 : -10;
        if (holder.dataset.part === 'grip') {
            const separator = parts('separator').find(each => each.dataset.index === holder.dataset.index);
            const to = stepped(separator, by);
            const edge = withinReach(reachOf(separator), to);
            return edge !== null && went(edgeOf(separator), to, edge);
        }

        if (holder.dataset.part === 'slide-grip') {
            const row = slideRow();
            const start = boxOf(row);
            const side = upright(row.dataset.edge) ? 'width' : 'height';
            return went(start[side], start[side] + by, slid(start, row.dataset.edge, by)[side]);
        }

        const row = holder.dataset.part === 'window-grip' ? rowOf(holder.dataset.group) : ownPart(holder, 'group');
        const { side, from, asked, box } = windowStep(row, step, 10);
        return went(from, asked, box[side]);
    };
    const markSteps = menu => {
        const holder = stepMenuOf(menu);
        for (const item of holder ? menu.querySelectorAll('[data-step]') : []) {
            if (stepMoves(holder, item.dataset.step)) {
                item.removeAttribute('aria-disabled');
            } else {
                item.setAttribute('aria-disabled', 'true');
            }
        }
    };
    const onStepClick = event => {
        if (stepMenuOf(event.target) && event.target.closest('[data-step][aria-disabled="true"]')) {
            event.stopPropagation();
        }
    };
    // A dock narrower than its compact width shows its docked panels as the tabs of one group, which the app draws
    // once it hears. The panel that holds the focus, in its tab or inside it, goes along, so it stays in front.
    let narrow = false;
    const fit = () => {
        // The frame's width counts, so a strip that comes or goes along a side doesn't change the dock's form.
        const width = root.parentElement.getBoundingClientRect().width;
        // A dock that isn't laid out has no width to go by, and keeps the form it has.
        if (width === 0 || (width < Number(root.dataset.compactBelow ?? 0)) === narrow) {
            return;
        }

        narrow = !narrow;
        const active = root.ownerDocument.activeElement;
        const tab = ownPart(active, 'tab');
        const holder = tab ?? parts('panel').find(panel => panel.contains(active));
        callDotNet(reporter, 'OnNarrow', narrow, holder?.dataset.panel ?? null, Boolean(tab));
    };
    // The limits change when a separator's sides or its value do, when the slid-out panel's edge changes, when the
    // least size does, and when the dock is resized, and the compact width can change too. A panel's content can
    // have such attributes of its own, which don't count.
    const limited = new MutationObserver(records => {
        if (records.some(record => record.target === root || record.target.parentElement === root)) {
            stateLimits();
            fit();
        }
    });
    limited.observe(root, { subtree: true, attributes: true, attributeFilter: ['aria-valuenow', 'data-before',
        'data-after', 'data-edge', 'data-min-size', 'data-compact-below'] });
    const sized = watchSizes(() => {
        stateLimits();
        fit();
    });
    sized.observe(root);
    // The edge a press is on: the separator itself, which drags at once, or the button of its grip's menu.
    const slideHandle = target => {
        const part = ownPart(target, 'slide-separator') ?? ownPart(target, 'slide-grip');
        const handle = part?.dataset.part === 'slide-grip' ? target.closest('[data-part="trigger"]') : part;
        return handle && slideRow() ? { row: slideRow(), edge: part.dataset.edge, handle, atOnce: handle === part }
            : null;
    };
    // The handle a press or a key is on: the button of a window's Move menu or of its grip, not the menu's items.
    const windowHandle = target => {
        const corner = ownPart(target, 'window-grip');
        const mover = corner ? null : ownPart(target, 'window-move');
        const handle = (corner ?? mover) && target.closest('[data-part="trigger"]');
        return handle ? { row: corner ? rowOf(corner.dataset.group) : ownPart(mover, 'group'),
            resize: Boolean(corner), handle } : null;
    };
    // The window a press moves or resizes: by a handle, or by the empty part of its row.
    const windowPress = event => {
        const row = ownPart(event.target, 'group');
        return slideHandle(event.target) ?? windowHandle(event.target)
            ?? (row?.hasAttribute('data-floating') && !row.hasAttribute('data-edge')
            && event.target.matches('.tb-dock__group, .tb-dock__tab-area, .tb-dock__tabs')
            ? { row, resize: false, handle: null } : null);
    };

    let drag = null;
    let windowDrag = null;
    const grips = createGripDrag(root);
    const onPointerDown = event => {
        // Only the pointer that started a drag moves or ends it, and another press meanwhile doesn't start one.
        const running = windowDrag ?? drag;
        if (running?.captured.hasPointerCapture(running.pointer)) {
            return;
        }

        grips.pressed();
        const lifted = event.button === 0 ? windowPress(event) : null;
        if (lifted) {
            if (!lifted.handle) {
                // The row's empty part would otherwise start a selection of the tabs' text.
                event.preventDefault();
            }

            if (lifted.atOnce) {
                // As on a separator between groups: the drag selects no text, and the focus shows no highlight.
                event.preventDefault();
                lifted.handle.dataset.pointerFocus = '';
                lifted.handle.focus();
            }

            // Captured where it was pressed, inside the tab menu's area, so that menu still hears the press end.
            const captured = lifted.handle ?? event.target;
            captured.setPointerCapture(event.pointerId);
            windowDrag = { ...lifted, pointer: event.pointerId, captured, x: event.clientX, y: event.clientY,
                stored: boxOf(lifted.row), start: lifted.edge ? boxOf(lifted.row) : drawn(boxOf(lifted.row)),
                box: null, dragged: false };
            return;
        }

        const press = event.button === 0 ? pressed(event) : null;
        if (!press?.separator) {
            return;
        }

        const { separator, grip } = press;
        if (!grip) {
            event.preventDefault();
            // Focus from script counts as keyboard focus, so the mark keeps a press from showing the focus highlight.
            separator.dataset.pointerFocus = '';
            separator.focus();
        }

        const captured = grip ?? separator;
        captured.setPointerCapture(event.pointerId);
        drag = { pointer: event.pointerId, captured, separator, grip,
            grab: along(separator, event) - edgeOf(separator), share: null,
            start: vertical(separator) ? event.clientY : event.clientX, dragged: false };
    };
    const onPointerMove = event => {
        if (event.pointerId === windowDrag?.pointer) {
            const [dx, dy] = [event.clientX - windowDrag.x, event.clientY - windowDrag.y];
            windowDrag.dragged ||= windowDrag.atOnce || grips.isDrag(Math.hypot(dx, dy), event);
            if (windowDrag.dragged && windowDrag.row.isConnected) {
                // A panel's iframe would take the pointer as it crosses.
                root.dataset.resizing = '';
                const [across, down] = [dx / root.clientWidth * 100, dy / root.clientHeight * 100];
                windowDrag.box = windowDrag.edge
                    ? slid(windowDrag.start, windowDrag.edge, outward(windowDrag.edge, across, down))
                    : toSave(changed(windowDrag.start, isRtl() ? -across : across, down, windowDrag.resize),
                        windowDrag.start, windowDrag.stored);
                placeWindow(windowDrag.row, windowDrag.box);
            }

            return;
        }

        if (event.pointerId !== drag?.pointer) {
            return;
        }

        const moved = (vertical(drag.separator) ? event.clientY : event.clientX) - drag.start;
        drag.dragged ||= !drag.grip || grips.isDrag(moved, event);
        if (drag.dragged) {
            // A panel's iframe would take the pointer as it crosses, so the panels let it through while a drag runs.
            root.dataset.resizing = '';
            drag.share = moveTo(drag.separator, along(drag.separator, event) - drag.grab) ?? drag.share;
        }
    };
    const onPointerUp = event => {
        if (event.pointerId === windowDrag?.pointer) {
            const { row, handle, box, resize, dragged, edge } = windowDrag;
            windowDrag = null;
            grips.released(dragged ? handle : null);
            delete root.dataset.resizing;
            // The app can take the window away while it is dragged.
            if (box && row.isConnected) {
                (edge ? reportSlide : reportWindow)(row, box, resize);
            }
        }

        if (event.pointerId === drag?.pointer) {
            grips.released(drag.dragged ? drag.grip : null);
            delete root.dataset.resizing;
            report(drag.separator, drag.share);
            drag = null;
        }
    };

    const onKeyDown = event => {
        if (event.altKey || event.ctrlKey || event.metaKey) {
            return;
        }

        const separator = ownPart(event.target, 'separator');
        if (separator === event.target) {
            delete separator.dataset.pointerFocus;
            const rtl = !vertical(separator) && getComputedStyle(root).direction === 'rtl';
            const grow = vertical(separator) ? 'ArrowDown' : rtl ? 'ArrowLeft' : 'ArrowRight';
            const shrink = vertical(separator) ? 'ArrowUp' : rtl ? 'ArrowRight' : 'ArrowLeft';
            const step = event.shiftKey ? 10 : 1;
            const to = { [grow]: stepped(separator, step), [shrink]: stepped(separator, -step), Home: 0,
                End: 100 }[event.key];
            if (to !== undefined) {
                event.preventDefault();
                report(separator, moveTo(separator, to));
            }

            return;
        }

        const tab = ownPart(event.target, 'tab');
        if (tab !== event.target) {
            return;
        }

        // Prevented on every tab, closable or not, so an app's shortcut that skips prevented keys leaves these alone.
        if (event.key === 'Delete' || event.key === 'Backspace') {
            event.preventDefault();
            // A held key repeats, and each repeat would ask to close the tab again while the first close runs.
            if (tab.hasAttribute('aria-keyshortcuts') && !event.repeat) {
                callDotNet(reporter, 'OnClose', tab.dataset.panel, true);
            }

            return;
        }

        const next = nextTab(tab.parentElement, event);
        if (next) {
            event.preventDefault();
            next.focus();
            callDotNet(reporter, 'OnSelect', next.dataset.panel);
        }
    };
    // The arrow keys on a window's Move button move it, and on its grip resize it, by a percent of the dock, or by
    // ten with Shift. This runs before the menu's own keys, which would open it on Up and Down.
    const onWindowKey = event => {
        const way = { ArrowLeft: 'left', ArrowRight: 'right', ArrowUp: 'up', ArrowDown: 'down' }[event.key];
        const pressed = way && !event.altKey && !event.ctrlKey && !event.metaKey && windowHandle(event.target);
        if (!pressed) {
            return;
        }

        event.preventDefault();
        event.stopPropagation();
        // On the grip, the arrows pull the corner, which sits where the window's box ends.
        const step = !pressed.resize ? way : { left: isRtl() ? 'wider' : 'narrower',
            right: isRtl() ? 'narrower' : 'wider', up: 'shorter', down: 'taller' }[way];
        stepWindow(pressed.row, step, event.shiftKey ? 10 : 1);
    };
    // On a slid-out panel's edge, the arrows that cross it move it by 1% of the dock, or 10% with Shift, and Home and
    // End take the panel to its smallest and its largest.
    const onSlideKey = event => {
        const separator = ownPart(event.target, 'slide-separator');
        if (separator !== event.target || event.altKey || event.ctrlKey || event.metaKey) {
            return;
        }

        delete separator.dataset.pointerFocus;
        const edge = separator.dataset.edge;
        const arrows = upright(edge) ? { ArrowLeft: outward(edge, -1, 0), ArrowRight: outward(edge, 1, 0) }
            : { ArrowUp: outward(edge, 0, -1), ArrowDown: outward(edge, 0, 1) };
        const by = { Home: -100, End: 100 }[event.key] ?? (arrows[event.key] ?? 0) * (event.shiftKey ? 10 : 1);
        if (by) {
            event.preventDefault();
            stepSlide(by);
        }
    };
    // The browser would take a finger's drag on the empty part of a window's row for scrolling, and end it.
    const onTouchMove = event => {
        if (windowDrag) {
            event.preventDefault();
        }
    };
    const onFocusOut = event =>
        delete (ownPart(event.target, 'separator') ?? ownPart(event.target, 'slide-separator'))?.dataset.pointerFocus;
    // A middle click closes a closable tab, as in a browser. Its press would start the browser's scrolling mode.
    const closable = event => event.button === 1 && ownPart(event.target, 'tab')?.hasAttribute('aria-keyshortcuts')
        ? ownPart(event.target, 'tab') : null;
    // A press on a close mark would focus its tab in some browsers and not in others, so in all of them the focus
    // stays where it is, as for a middle click, and for the right press that opens a tab's menu.
    const onMouseDown = event => {
        if (closable(event) || (event.button === 0 && ownPart(event.target, 'close'))
            || (event.button === 2 && ownPart(event.target, 'tab-area'))) {
            event.preventDefault();
        }
    };
    // A double click on a tab has its group fill the dock, or shows every group again. The first click can close a
    // tab and bring the next one under the pointer, so both clicks have to land on the one tab.
    let clicked = [null, null];
    const onClick = event => {
        clicked = [clicked[1], ownPart(event.target, 'tab')];
    };
    const onDoubleClick = () => {
        const [first, second] = clicked;
        if (second && first === second) {
            callDotNet(reporter, 'OnMaximize', second.dataset.panel);
        }
    };
    // Dragging a tab moves its panel: beside another tab, to a new group on one side of a group or along an edge of
    // the dock, or out into a window of its own. The mark shows where the panel would land, and nothing changes
    // until the drop.
    const mark = parts('drop-mark')[0];
    const edgeReach = 8;
    // Where the pointer is on the row of a window a tab is pulled out into, in pixels from where the row starts and
    // from its top, and the window's width and height in percent of the dock, which are those Float gives.
    const pulledOut = { along: 48, down: 16, size: 50 };
    let carried = null;
    let landing = null;
    let slidBack = false;
    // The strips lie around the dock's area, in the frame they share with it.
    const strips = () => [...root.parentElement.children].filter(each => each.dataset.part === 'strip');
    const inside = (box, x, y) => x >= box.left && x <= box.right && y >= box.top && y <= box.bottom;
    const tabsOf = group => [...group.querySelectorAll('.tb-dock__tabs > .tb-dock__tab')];
    // The side of a box that a point is nearest, when it is within reach of it.
    const nearSide = (box, x, y, reachX, reachY) => {
        const gaps = /** @type {[string, number][]} */ ([['left', (x - box.left) / reachX],
            ['right', (box.right - x) / reachX], ['top', (y - box.top) / reachY],
            ['bottom', (box.bottom - y) / reachY]]);
        const [side, gap] = gaps.reduce((nearest, each) => each[1] < nearest[1] ? each : nearest);
        return gap < 1 ? side : null;
    };
    // This share of a box, along one of its sides.
    const sideOf = (box, side, share) => {
        const [width, height] = [box.width * share, box.height * share];
        return {
            left: side === 'right' ? box.right - width : box.left,
            top: side === 'bottom' ? box.bottom - height : box.top,
            width: side === 'left' || side === 'right' ? width : box.width,
            height: side === 'top' || side === 'bottom' ? height : box.height,
        };
    };
    const positionOn = side => ({ left: isRtl() ? 'End' : 'Start', right: isRtl() ? 'Start' : 'End', top: 'Top',
        bottom: 'Bottom' })[side];
    // The window a tab pulled out of its group would float in: whole inside the dock, with the pointer on its row a
    // little way in from where the row starts.
    const windowAt = (x, y) => {
        const dock = root.getBoundingClientRect();
        const [left, top] = [dock.left + root.clientLeft, dock.top + root.clientTop];
        const along = isRtl() ? left + root.clientWidth - x : x - left;
        const float = changed({ x: (along - pulledOut.along) / root.clientWidth * 100,
            y: (y - top - pulledOut.down) / root.clientHeight * 100, width: pulledOut.size,
            height: pulledOut.size }, 0, 0, false);
        const fromLeft = isRtl() ? 100 - float.x - float.width : float.x;
        return { float, box: { left: left + fromLeft / 100 * root.clientWidth,
            top: top + float.y / 100 * root.clientHeight, width: float.width / 100 * root.clientWidth,
            height: float.height / 100 * root.clientHeight } };
    };
    // Where the carried tab's or strip button's panel would land from a point: on a strip, which has no mark, beside
    // a target panel, along an edge of the dock when there is no target, or in a window of its own, with the box its
    // mark takes. Null where a drop would change nothing.
    const landingAt = (x, y) => {
        const strip = strips().find(each => inside(each.getBoundingClientRect(), x, y));
        if (strip) {
            // A strip takes the panel after its last button, unless it has the panel already.
            const has = [...strip.children].some(button => button.dataset.panel === carried.dataset.panel);
            return has ? null : { strip };
        }

        const dock = root.getBoundingClientRect();
        const groups = parts('group');
        if (!inside(dock, x, y)) {
            return null;
        }

        // The pointer is over the part drawn highest there: a window in front, or else a docked row or panel.
        const over = [...groups, ...parts('panel').filter(panel => !panel.classList.contains('tb-dock__panel--hidden'))]
            .filter(part => inside(part.getBoundingClientRect(), x, y))
            .sort((a, b) => layerOf(b) - layerOf(a))[0];
        // A slid-out panel covers the dock where it lies and takes no drop.
        if (over?.hasAttribute('data-edge')) {
            return null;
        }

        // A compact dock shows one group, so a new one, along an edge or beside a group, would show nowhere.
        const compact = root.hasAttribute('data-compact');
        // An edge would give the only docked panel the group it has.
        const docked = groups.filter(group => layerOf(group) < 0).flatMap(tabsOf);
        const edge = !compact && layerOf(over) < 0 && !(docked.length === 1 && docked[0] === carried)
            && nearSide(dock, x, y, edgeReach, edgeReach);
        if (edge) {
            // With nothing docked, the new group takes the whole dock.
            return { target: null, position: positionOn(edge), box: sideOf(dock, edge, docked.length ? 0.25 : 1) };
        }

        // With nothing docked, all of the dock's empty area takes the panel, as the one group.
        if (!over && !docked.length) {
            return { target: null, position: positionOn('left'), box: sideOf(dock, 'left', 1) };
        }

        const own = carried.closest('.tb-dock__group');
        const row = over?.dataset.part === 'group' ? over : null;
        if (row) {
            // The tab goes after the last tab whose middle the pointer has passed, or before the first one.
            const all = tabsOf(row);
            const others = all.filter(tab => tab !== carried);
            const passed = others.filter(tab => {
                const box = tab.getBoundingClientRect();
                return isRtl() ? x < box.left + box.width / 2 : x > box.left + box.width / 2;
            }).length;
            if (!others.length || (row === own && passed === all.indexOf(carried))) {
                return null;
            }

            const beside = others[Math.max(passed - 1, 0)];
            const box = beside.getBoundingClientRect();
            const atLeft = (passed === 0) !== isRtl();
            return { target: beside.dataset.panel, position: passed === 0 ? 'Before' : 'After', line: true,
                box: { left: (atLeft ? box.left : box.right) - 1, top: box.top, width: 2, height: box.height } };
        }

        const shown = over;
        const group = shown && groups.find(each => each.dataset.group === shown.dataset.dockGroup);
        const others = group ? tabsOf(group).filter(tab => tab !== carried) : [];
        // A tab alone in its window is where a drop here would put it.
        if (!group || (!others.length && layerOf(group) >= 0)) {
            return null;
        }

        // The group's box is its row and the panel under it.
        const [top, body] = [group.getBoundingClientRect(), shown.getBoundingClientRect()];
        const whole = { left: body.left, right: body.right, top: top.top, bottom: body.bottom, width: body.width,
            height: body.bottom - top.top };
        // A window has no sides to split off, so all of it takes the panel as a tab, and a tab alone in its group has
        // no tabs to split off from.
        const side = !compact && others.length && layerOf(group) < 0
            && nearSide(body, x, y, body.width / 4, body.height / 4);
        if (side) {
            const beside = others.find(tab => tab.getAttribute('aria-selected') === 'true') ?? others[0];
            return { target: beside.dataset.panel, position: positionOn(side), box: sideOf(whole, side, 0.5) };
        }

        // The middle of the tab's own group pulls its panel out into a window there, and the middle of another
        // group takes the panel as its last tab.
        return group === own ? windowAt(x, y)
            : { target: others.at(-1).dataset.panel, position: 'After', box: whole };
    };
    const showMark = () => {
        for (const strip of strips()) {
            strip.toggleAttribute('data-drop', strip === landing?.strip);
        }

        if (!landing?.box) {
            delete mark.dataset.show;
            return;
        }

        const dock = root.getBoundingClientRect();
        mark.style.left = `${landing.box.left - dock.left - root.clientLeft}px`;
        mark.style.top = `${landing.box.top - dock.top - root.clientTop}px`;
        mark.style.width = `${landing.box.width}px`;
        mark.style.height = `${landing.box.height}px`;
        mark.dataset.show = landing.line ? 'line' : 'box';
    };
    const endCarry = () => {
        if (carried) {
            delete carried.dataset.dragging;
        }

        carried = landing = null;
        delete root.dataset.moving;
        showMark();
    };
    const carrying = {
        scrolls: false,
        onStart: item => {
            carried = item;
            item.dataset.dragging = '';
            // A panel's iframe would take the pointer as it crosses, so the panels let it through meanwhile.
            root.dataset.moving = '';
            slidBack = false;
        },
        onMove: event => {
            // A panel that is out would cover where a strip's button can go, so it slides back once the button moves.
            // Waiting for a move keeps a slow tap a tap: a resting finger picks the button up without moving it.
            if (!slidBack && carried.dataset.part === 'strip-button' && slidOut().length) {
                slidBack = true;
                callDotNet(reporter, 'OnConceal', false);
            }

            landing = landingAt(event.clientX, event.clientY);
            showMark();
        },
        onDrop: () => {
            const [panel, to] = [carried.dataset.panel, landing];
            endCarry();
            if (to?.strip) {
                callDotNet(reporter, 'OnAutoHide', panel, to.strip.dataset.edge);
            } else if (to?.float) {
                callDotNet(reporter, 'OnPullOut', panel, to.float.x, to.float.y, to.float.width, to.float.height);
            } else if (to) {
                callDotNet(reporter, 'OnMove', panel, to.target, to.position);
            }
        },
        onCancel: endCarry,
    };
    // A locked dock keeps its panels where they are, so its tabs and strip buttons don't drag.
    const unlocked = () => !('locked' in root.dataset);
    const tabDrag = createPointerDrag(root, { ...carrying, itemSelector: '.tb-dock__tab',
        ignoreSelector: '[data-part="close"]', ownsPress: target => unlocked() && Boolean(ownPart(target, 'tab')) });
    // A strip's button drags as a tab does: into the dock, to where the mark shows, or onto another strip.
    const stripDrag = createPointerDrag(root.parentElement, { ...carrying, itemSelector: '[data-part="strip-button"]',
        ownsPress: target => unlocked()
            && target.closest('[data-part="strip"]')?.parentElement === root.parentElement });

    // The tab menu that last opened and what held the focus then. The menu gives the focus back a moment after it
    // closes, and in WebAssembly the dock asks who holds the focus before that, so until the menu has closed this is
    // the answer. A menu whose group has gone never tells the dock that it closed, so it only counts while it's on
    // the page.
    let beforeMenu = null;
    const ownTabMenu = menu =>
        menu.matches('.tb-dock__tab-area > [role="menu"]') && menu.closest('.tb-dock') === root;
    // A finger resting longer than a pickup opens the tab's menu, which takes the press from the drag.
    const onMenuOpening = event => {
        if (event.newState !== 'open') {
            return;
        }

        markSteps(event.target);
        if (ownTabMenu(event.target)) {
            beforeMenu = { menu: event.target, holder: root.ownerDocument.activeElement };
            tabDrag.cancel();
        }
    };
    const onMenuToggled = event => {
        if (event.newState === 'closed' && ownTabMenu(event.target)) {
            beforeMenu = null;
        }
    };

    const holdsFocus = tab => {
        const page = root.ownerDocument;
        const holder = beforeMenu?.menu.isConnected ? beforeMenu.holder : page.activeElement;
        return tab === holder || Boolean(page.getElementById(tab.getAttribute('aria-controls'))?.contains(holder));
    };
    // The showing panel of the group a press or the focus went to, through its row or its panel.
    const engagedPanel = target => {
        const row = ownPart(target, 'group');
        const panel = row ? null : ownPart(target, 'panel');
        const group = row ?? groupsInOrder().find(each => panel && each.dataset.group === panel.dataset.dockGroup);
        return group ? tabsOf(group).find(tab => tab.getAttribute('aria-selected') === 'true')?.dataset.panel : null;
    };
    const onEngage = event => {
        // The dock renders its ActivePanel on the root, so the script tells it only of a change.
        const engaged = engagedPanel(event.target);
        if (engaged && engaged !== root.dataset.activePanel) {
            callDotNet(reporter, 'OnEngage', engaged);
        }

        // A press or the focus inside a window that isn't in front brings it forward. A slid-out panel and the panels
        // the strips keep hidden are drawn as windows, in front of them all.
        const floating = [...root.children].filter(child => child.hasAttribute('data-floating')
            && !child.hasAttribute('data-edge') && !child.classList.contains('tb-dock__panel--hidden'));
        const part = floating.find(child => child.contains(event.target));
        if (part && layerOf(part) < Math.max(...floating.map(layerOf))) {
            const group = groupsInOrder().find(each =>
                each.dataset.group === (part.dataset.dockGroup ?? part.dataset.group));
            callDotNet(reporter, 'OnRaise', tabsOf(group)[0].dataset.panel);
        }
    };
    // A slid-out panel slides back on Escape, and when a press or the focus goes anywhere but it and the strips.
    const slidOut = () => [...root.children].filter(child => child.hasAttribute('data-edge'));
    const onRevealedKey = event => {
        if (event.key === 'Escape' && !event.defaultPrevented && !root.hasAttribute('data-moving')
            && !event.target.closest('[role="menu"]') && slidOut().some(part => part.contains(event.target))) {
            callDotNet(reporter, 'OnConceal', true);
        }
    };
    const onElsewhere = event => {
        const parts = slidOut();
        const strip = event.target.closest?.('[data-part="strip"]');
        if (parts.length && !parts.some(part => part.contains(event.target))
            && strip?.parentElement !== root.parentElement) {
            callDotNet(reporter, 'OnConceal', false);
        }
    };
    const onAuxClick = event => {
        const tab = closable(event);
        if (tab) {
            event.preventDefault();
            // The click left the focus where it was, so it moves only if the closing tab or its panel holds it.
            callDotNet(reporter, 'OnClose', tab.dataset.panel, holdsFocus(tab));
        }
    };

    root.addEventListener('pointerdown', onPointerDown);
    root.addEventListener('pointermove', onPointerMove);
    root.addEventListener('pointerup', onPointerUp);
    root.addEventListener('pointercancel', onPointerUp);
    root.addEventListener('keydown', onKeyDown);
    root.addEventListener('keydown', onWindowKey, { capture: true });
    root.addEventListener('touchmove', onTouchMove, { passive: false });
    root.addEventListener('focusout', onFocusOut);
    root.addEventListener('mousedown', onMouseDown);
    root.addEventListener('auxclick', onAuxClick);
    root.addEventListener('click', onClick);
    root.addEventListener('click', onStepClick, { capture: true });
    root.addEventListener('keydown', onRevealedKey);
    root.addEventListener('keydown', onSlideKey);
    document.addEventListener('pointerdown', onElsewhere, { capture: true });
    document.addEventListener('focusin', onElsewhere, { capture: true });
    root.addEventListener('dblclick', onDoubleClick);
    root.addEventListener('pointerdown', onEngage, { capture: true });
    root.addEventListener('focusin', onEngage, { capture: true });
    // A popover's toggle events don't bubble, so they are heard on their way down.
    root.addEventListener('beforetoggle', onMenuOpening, { capture: true });
    root.addEventListener('toggle', onMenuToggled, { capture: true });

    // The panels that show in browser windows of their own, by their element ids. A browser lets a page open a
    // window only while it handles what the user did, so the window opens here, in the click on the menu's item or on
    // the tab or button of a panel that the user last had in a window, and the dock then says which panel goes into it.
    const windows = new Map();
    // The windows whose panels are still on their way, waiting for their style sheets, by the same ids as `windows`.
    const arriving = new Map();
    const unclaimedLimit = 10000;
    const smallestWindow = { width: 320, height: 240 };
    // The windows that clicks opened and the dock hasn't asked for yet, by the element id of the panel each is
    // for, and the panels whose windows closed because the dock took too long to ask.
    const opened = new Map();
    const lapsed = new Set();
    // Where each panel's browser window last was on the screen and how large, by the panel's id. It is kept for the
    // browser session, or beside the saved layout when the dock has a PersistenceKey. Without one, the dock's name
    // keeps it apart from another dock's panel of the same id; the address doesn't, so one dock shown at several
    // addresses keeps one place. Storage can be full or turned off, and then a window opens over the dock each time.
    const boxStore = () => 'persistenceKey' in root.dataset ? localStorage : sessionStorage;
    const boxKey = panel => 'persistenceKey' in root.dataset
        ? `tb-dock-window:${root.dataset.persistenceKey}:${panel}`
        : `tb-dock-window::${root.getAttribute('aria-label') ?? ''}:${panel}`;
    const keptBox = panel => {
        try {
            const box = JSON.parse(boxStore().getItem(boxKey(panel)));
            return ['width', 'height', 'left', 'top'].every(side => Number.isFinite(box?.[side])) ? box : null;
        } catch {
            return null;
        }
    };
    const keptBoxes = new Map();
    const keepBox = (panel, other) => {
        // A minimized window can say it is far off every screen, and a window out of view can't have been moved.
        if (other.document.visibilityState === 'hidden') {
            return;
        }

        const [key, box] = [boxKey(panel), JSON.stringify({
            width: other.innerWidth, height: other.innerHeight, left: other.screenX, top: other.screenY,
        })];
        if (keptBoxes.get(key) === box) {
            return;
        }

        keptBoxes.set(key, box);
        try {
            boxStore().setItem(key, box);
        } catch {
        }
    };
    // Nothing tells a page that a window moved, and a window that is closing no longer says where it is (WebKit
    // answers the screen's corner), so a window's box is noted as it is resized and this often while it is open,
    // in milliseconds, and not as it closes.
    const boxEvery = 500;
    // While the connection is lost nothing in a panel's own window works, and Blazor says why on the page only. So
    // the window says it too, over everything it holds, which takes no input until the connection is back.
    const sayLost = (shown, lost) => {
        if (lost === Boolean(shown.lost)) {
            return;
        }

        const page = shown.other.document;
        if (lost) {
            const [elements, focused] = [[...page.body.children], page.activeElement];
            hold(elements);
            const notice = page.body.appendChild(page.createElement('div'));
            notice.className = 'tb-dock__connection-lost';
            notice.dataset.part = 'connection-lost';
            notice.setAttribute('role', 'alert');
            notice.popover = 'manual';
            notice.showPopover();
            // Screen readers announce an alert's text when it's added, not text the alert already had.
            notice.appendChild(page.createElement('p')).textContent = root.dataset.connectionLost;
            shown.lost = { elements, focused, notice };
        } else {
            release(shown.lost.elements);
            shown.lost.notice.remove();
            // The focused element lost the focus when it became inert.
            if (shown.lost.focused?.isConnected) {
                shown.lost.focused.focus({ preventScroll: true });
            }

            shown.lost = null;
        }
    };
    // Only a dock that runs on the server has the notice's text, and stops working with the connection.
    const lostHere = () => connection.lost && 'connectionLost' in root.dataset;
    // The panels whose windows closed while the connection was lost, each with whether the browser was leaving the
    // page. The dock can't hear of a return then, so it is told once the connection is back, and draws those panels as
    // its own again.
    const unheardReturns = new Map();
    // How long, in milliseconds, the page must outlive a panel's window for the dock to take it that the user closed it.
    // A browser that quits closes a page's windows just before the page.
    const quitting = 500;
    const outliving = new Set();
    const tellReturn = (panel, leftPage) => {
        callDotNet(reporter, 'OnReturn', panel, leftPage);
        if (!leftPage) {
            const timer = setTimeout(() => {
                outliving.delete(timer);
                callDotNet(reporter, 'OnWindowClosed', panel);
            }, quitting);
            outliving.add(timer);
        }
    };
    const showConnection = () => {
        const lost = lostHere();
        windows.forEach(shown => sayLost(shown, lost));
        if (!lost) {
            unheardReturns.forEach((leftPage, panel) => tellReturn(panel, leftPage));
            unheardReturns.clear();
        }
    };
    connection.heard.add(showConnection);
    // The windows that stay open for panels the app took away, by the panels' element ids. Each says that its panel
    // isn't open and waits in `opened` for the dock to ask for it, as a window that a click opened does.
    const kept = new Map();
    const keepWindow = (id, text, lifetime) => {
        const shown = windows.get(id);
        windows.delete(id);
        sayLost(shown, false);
        const page = shown.other.document;
        const note = page.body.appendChild(page.createElement('p'));
        note.className = 'tb-dock__empty-window';
        note.dataset.part = 'empty-window';
        note.setAttribute('role', 'status');
        // Screen readers say a status's text when it's added, not text the status arrives with.
        shown.other.requestAnimationFrame(() => {
            note.textContent = text;
        });
        // The window's own timer runs on time while the page is in the background.
        const closing = lifetime === null ? null : shown.other.setTimeout(() => shown.other.close(), lifetime);
        const release = () => {
            shown.stop();
            shown.other.clearTimeout(closing);
        };
        opened.set(id, shown.other);
        kept.set(id, { other: shown.other, panel: shown.panel.dataset.panel, release });
    };
    const forgetKept = (id, other) => {
        if (kept.get(id)?.other === other) {
            kept.get(id).release();
            // The dock stops counting on the window, so the panel shows where it was docked when it is made again.
            callDotNet(reporter, 'OnKeptWindowClosed', kept.get(id).panel);
            kept.delete(id);
            // A click may have opened another window for the panel since.
            if (opened.get(id) === other) {
                opened.delete(id);
            }
        }
    };
    // A panel on its way to a window is hidden first, with no scroll positions left to note, so every panel's are
    // noted in the click. On its way back the dock draws it as its own before it moves, which loses them too, so
    // they are noted in the click on its Return button. Each panel's are used once, and only for that panel.
    const scrollsAtClick = new WeakMap();
    const notedScrolls = panel => {
        const putBack = scrollsAtClick.get(panel);
        scrollsAtClick.delete(panel);
        return putBack;
    };
    const onReturnClick = event => {
        const panel = event.target.closest?.('[data-part="return"]')?.closest('[data-part="panel"]');
        if (panel && [...windows.values()].some(shown => shown.panel === panel)) {
            scrollsAtClick.set(panel, keepScrolls(panel));
        }
    };
    const onPopOutClick = event => {
        // The item of a dock nested in one of this dock's panels is that dock's to answer. A click that ended a drag,
        // or that closes the panel, opens no window. This listens on both the dock and its frame: the dock takes the
        // clicks inside it, once its drag code has marked those that ended a drag, and the frame takes those on the
        // strips and the row above.
        const item = event.target.closest?.('[data-pop]');
        const frame = root.parentElement;
        if (item?.closest('.tb-dock-frame') !== frame || swallowedClicks.has(event)
            || event.target.closest('[data-part="close"]')
            || event.currentTarget !== (root.contains(item) ? root : frame)) {
            return;
        }

        // A panel already on its way is hidden by now, and keeps what was noted for it.
        for (const panel of parts('panel').filter(each => !('popped' in each.dataset))) {
            scrollsAtClick.set(panel, keepScrolls(panel));
        }

        // A second click for the same panel replaces the window the first click opened; another panel's window
        // is left alone.
        const id = item.dataset.pop;
        // The second click of a double click on a tab leaves the window that the first one opened.
        if (item.dataset.move !== 'pop-out' && (opened.get(id)?.closed === false || arriving.has(id) || windows.has(id))) {
            return;
        }

        kept.get(id)?.release();
        kept.delete(id);
        opened.get(id)?.close();
        lapsed.delete(id);
        // The dock's own window opens it: a dock inside a panel that shows in a window is in that window, and the
        // browser only lets the window the click was in open another.
        const view = viewOf(root);
        const dock = root.getBoundingClientRect();
        // The window opens where the panel's last one was, and the first time over the middle of the dock at half
        // the dock's size. The browser keeps it on a screen that is still there.
        const { width, height, left, top } = keptBox(item.dataset.popPanel) ?? {
            width: Math.max(smallestWindow.width, Math.round(dock.width / 2)),
            height: Math.max(smallestWindow.height, Math.round(dock.height / 2)),
            left: Math.round(view.screenX + dock.left + dock.width / 4),
            top: Math.round(view.screenY + dock.top + dock.height / 4),
        };
        const unclaimed = view.open('', '', `popup,width=${width},height=${height},left=${left},top=${top}`);
        opened.set(id, unclaimed);
        // A window the dock doesn't ask for within ten seconds, because the click led nowhere or the page is slow,
        // doesn't stay open and empty.
        setTimeout(() => {
            if (unclaimed && opened.get(id) === unclaimed) {
                unclaimed.close();
                opened.delete(id);
                lapsed.add(id);
            }
        }, unclaimedLimit);
    };
    // Puts a panel back in the dock and closes its window. With `report`, the dock hears of it too: the window, or
    // the page (`leftPage`), went without the dock asking.
    const bringBack = (id, report, leftPage = false) => {
        const shown = windows.get(id);
        if (!shown) {
            return;
        }

        windows.delete(id);
        // A panel that Blazor removed while it was away is gone, and stays gone.
        if (shown.panel.isConnected) {
            const putScrollsBack = notedScrolls(shown.panel) ?? keepScrolls(shown.panel);
            root.appendChild(shown.panel);
            order();
            // When its window was closed, and not left by its Return button, the panel is hidden until the dock draws
            // it as its own again.
            if ('popped' in shown.panel.dataset) {
                const drawn = new MutationObserver(() => {
                    drawn.disconnect();
                    putScrollsBack();
                });
                drawn.observe(shown.panel, { attributes: true, attributeFilter: ['data-popped'] });
            } else {
                putScrollsBack();
            }
        }

        sayLost(shown, false);
        shown.stop();
        shown.other.close();
        if (report && lostHere()) {
            unheardReturns.set(shown.panel.dataset.panel, leftPage);
        } else if (report) {
            tellReturn(shown.panel.dataset.panel, leftPage);
        }
    };
    // The windows go with the page, and with the dock. Their panels come back first, so a page that the browser
    // keeps to show again when the user goes back still has them, and only such a page's dock is told.
    const closeWindows = report => {
        kept.forEach(each => each.release());
        kept.clear();
        opened.forEach(other => other?.close());
        opened.clear();
        arriving.forEach(other => other.close());
        for (const id of [...windows.keys()]) {
            bringBack(id, report, true);
        }
    };
    // A panel's window comes to the front in the click on its menu's item, while the browser still lets the page
    // that opened a window focus it.
    const onShowWindowClick = event => {
        const item = event.target.closest?.('[data-away="show"]');
        if (item?.closest('[data-part="away"]')?.parentElement === root.parentElement) {
            windows.get(item.dataset.window)?.other.focus();
        }
    };
    const onPageHide = event => closeWindows(event.persisted);
    root.addEventListener('click', onPopOutClick, { capture: true });
    root.parentElement.addEventListener('click', onPopOutClick, { capture: true });
    root.parentElement.addEventListener('click', onShowWindowClick, { capture: true });
    document.addEventListener('click', onReturnClick, { capture: true });
    window.addEventListener('pagehide', onPageHide);

    // The server makes every showing panel a tab stop unless FocusablePanels is Never. With Auto, a panel that
    // starts with a control gives its stop up, since Tab reaches that control, and gets it back when it no longer
    // does. A panel in a window of its own starts with its Return button. The stop goes to -1 and not away, so the
    // panel keeps the focus it has and script can still focus it.
    const settleStops = () => {
        const stops = root.dataset.focusablePanels;
        for (const panel of [...parts('panel'), ...[...windows.values()].map(shown => shown.panel)]) {
            if (panel.hasAttribute('tabindex')) {
                const stop = stops === 'always' || stops !== 'never' && !('popped' in panel.dataset)
                    && !startsWithControl(panel);
                panel.tabIndex = stop ? 0 : -1;
            }
        }
    };
    // Attributes and text too: showing a panel again, disabling or hiding a control, changing FocusablePanels, or text
    // that fills in before a panel's first control adds no node.
    const stopsWatch = new MutationObserver(settleStops);
    stopsWatch.observe(root, {
        childList: true, subtree: true, characterData: true, attributes: true,
        attributeFilter: ['disabled', 'hidden', 'inert', 'data-popped', 'data-focusable-panels'],
    });
    settleStops();

    stateLimits();
    // Marks that the keys and drags work, which tests wait for.
    root.dataset.ready = '';
    return keepHandle(root, {
        // The layout saved under the key, as text. Storage can be turned off.
        saved(key) {
            try {
                return localStorage.getItem(storageKey(key));
            } catch {
                return null;
            }
        },
        // Storage can be full or turned off, and then the layout just isn't kept.
        save(key, layout) {
            try {
                localStorage.setItem(storageKey(key), layout);
            } catch {
            }
        },
        // A grip's menu moves its separator by this many percent, as its keys do.
        step(index, percent) {
            const separator = parts('separator').find(each => Number(each.dataset.index) === index);
            if (separator) {
                report(separator, moveTo(separator, stepped(separator, percent)));
            }
        },
        // The menu of the grip on a slid-out panel's edge moves the edge by this many percent, as its keys do.
        stepSlide,
        // A window's Move menu and its grip's menu move or resize it by a tenth of the dock.
        stepWindow(index, step) {
            const row = rowOf(index);
            if (row) {
                stepWindow(row, step, 10);
            }
        },
        // Whether the tab with this id, or its panel, holds the focus. The dock asks when the tab's close mark is
        // clicked, or Close is chosen in its own menu.
        holdsFocus(id) {
            const tab = root.ownerDocument.getElementById(id);
            return Boolean(tab) && holdsFocus(tab);
        },
        // Moves the panel with this element id into the window its menu item, tab or button opened. The answer is what
        // went wrong, and null when nothing did: a browser can refuse to open the window (`blocked`), the window can close
        // because the dock asked for it too late (`lapsed`), it can close before the panel gets there (`closed`), no
        // click may have opened one for this panel (`unasked`), and a later ask for the panel may have taken over
        // (`replaced`).
        async popOut(id) {
            // A second click on a group's item reaches the dock after the first has made the item the next panel's,
            // while the click's window was opened for the first panel. Nothing was refused, so nothing is said.
            // The app can take a panel away and make it again before this script hears that it had gone. The window
            // is still counted as showing the old panel, which Blazor removed, and takes the new one.
            const left = windows.get(id);
            if (left && !left.panel.isConnected) {
                windows.delete(id);
                left.stop();
                opened.set(id, left.other);
            }

            if (!opened.has(id) && !lapsed.has(id)) {
                return 'unasked';
            }

            const [other, panel] = [opened.get(id), root.ownerDocument.getElementById(id)];
            opened.delete(id);
            // A window kept for this panel is written anew as the panel moves in, which drops what it said.
            kept.get(id)?.release();
            kept.delete(id);
            // The window opened and then closed because the dock asked too late; the browser didn't refuse it.
            if (lapsed.delete(id)) {
                return 'lapsed';
            }

            if (!other || other.closed || !panel) {
                other?.close();
                return 'blocked';
            }

            // A window still loading for an earlier ask is closed, so it can't take the panel after this one has.
            arriving.get(id)?.close();
            arriving.set(id, other);
            const unfollow = await showInWindow(other, panel, panel.getAttribute('aria-label'), 'tb-dock-window');
            // The panel can have been asked for again while this window loaded, as when the app brought it back and
            // the user opened it once more. That later ask answers for the panel, whose window isn't this one.
            if (arriving.get(id) !== other) {
                return 'replaced';
            }

            arriving.delete(id);
            if (!unfollow) {
                return 'closed';
            }

            notedScrolls(panel)?.();

            // The window has the panel's title, and keeps it as the title changes. The panel loses its `aria-label`
            // as it is drawn for the dock again, and the window then keeps the title it had.
            const titled = new MutationObserver(() => {
                other.document.title = panel.getAttribute('aria-label') ?? other.document.title;
            });
            titled.observe(panel, { attributes: true, attributeFilter: ['aria-label'] });
            const keep = () => keepBox(panel.dataset.panel, other);
            keep();
            other.addEventListener('resize', keep);
            // A dock can leave the page without being told to: after a lost connection, a new circuit can draw the page
            // again with a new dock. Nothing draws this one's panels then, so its windows close.
            const noting = other.setInterval(() => root.isConnected ? keep() : closeWindows(false), boxEvery);
            const stop = () => {
                unfollow();
                titled.disconnect();
                other.clearInterval(noting);
                other.removeEventListener('resize', keep);
            };
            windows.set(id, { other, panel, stop });
            settleStops();
            // Closing the window puts the panel back, while the window still holds it.
            other.addEventListener('pagehide', () => {
                bringBack(id, true);
                forgetKept(id, other);
            });
            panel.focus({ preventScroll: true });
            // The connection may have been lost while the panel was on its way. The notice comes after the focus, which
            // it gives back to the panel later.
            showConnection();
            return null;
        },
        // Moves the focus into a panel that shows: to the control marked autofocus, its first control or the panel.
        focusPanel(id) {
            const panel = windows.get(id)?.panel ?? root.ownerDocument.getElementById(id);
            const controls = panel ? getTabbables(panel) : [];
            const first = controls.find(each => !each.closest('[data-part=return-bar]'));
            (autofocusTarget(panel) ?? first ?? panel)?.focus();
        },
        // Notes a panel's scroll positions in its window, before the dock draws it as its own for a return that
        // the page asked for.
        noteScrolls(id) {
            const shown = windows.get(id);
            if (shown) {
                scrollsAtClick.set(shown.panel, keepScrolls(shown.panel));
            }
        },
        // The element ids of the panels that still show in windows of their own. Any other comes back to the dock.
        popped(ids, keep = []) {
            for (const id of [...windows.keys()].filter(each => !ids.includes(each))) {
                // A window is kept only for a panel the app took away, which is gone from the window by now.
                const stay = keep.find(each => each.id === id);
                if (stay && !windows.get(id).panel.isConnected) {
                    keepWindow(id, stay.text, stay.lifetime);
                } else {
                    bringBack(id, false);
                }
            }

            for (const [id, other] of arriving) {
                if (!ids.includes(id)) {
                    other.close();
                }
            }
        },
        // Closes the window kept for a panel that may no longer show in one.
        unkeep(id) {
            kept.get(id)?.other.close();
        },
        dispose() {
            root.removeEventListener('click', onPopOutClick, { capture: true });
            root.parentElement.removeEventListener('click', onPopOutClick, { capture: true });
            root.parentElement.removeEventListener('click', onShowWindowClick, { capture: true });
            document.removeEventListener('click', onReturnClick, { capture: true });
            window.removeEventListener('pagehide', onPageHide);
            closeWindows(false);
            outliving.forEach(clearTimeout);
            connection.heard.delete(showConnection);
            added.disconnect();
            regrouped.disconnect();
            selected.disconnect();
            rowSizes.disconnect();
            rendered.disconnect();
            limited.disconnect();
            sized.disconnect();
            edges.forEach((marks, row) => {
                marks.dispose();
                row.removeEventListener('scroll', noteScroll);
            });
            stopsWatch.disconnect();
            root.removeEventListener('pointerdown', onPointerDown);
            root.removeEventListener('pointermove', onPointerMove);
            root.removeEventListener('pointerup', onPointerUp);
            root.removeEventListener('pointercancel', onPointerUp);
            root.removeEventListener('keydown', onKeyDown);
            root.removeEventListener('keydown', onWindowKey, { capture: true });
            root.removeEventListener('touchmove', onTouchMove);
            root.removeEventListener('focusout', onFocusOut);
            root.removeEventListener('mousedown', onMouseDown);
            root.removeEventListener('auxclick', onAuxClick);
            root.removeEventListener('click', onClick);
            root.removeEventListener('click', onStepClick, { capture: true });
            root.removeEventListener('keydown', onRevealedKey);
            root.removeEventListener('keydown', onSlideKey);
            document.removeEventListener('pointerdown', onElsewhere, { capture: true });
            document.removeEventListener('focusin', onElsewhere, { capture: true });
            root.removeEventListener('dblclick', onDoubleClick);
            root.removeEventListener('pointerdown', onEngage, { capture: true });
            root.removeEventListener('focusin', onEngage, { capture: true });
            root.removeEventListener('beforetoggle', onMenuOpening, { capture: true });
            root.removeEventListener('toggle', onMenuToggled, { capture: true });
            grips.dispose();
            tabDrag.dispose();
            stripDrag.dispose();
        },
    });
}
