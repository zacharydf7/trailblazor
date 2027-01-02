import { callDotNet } from './dotnet-call.js';
import { isTabbable } from './focus-scope.js';
import { keepHandle } from './handles.js';
import { watchSizes } from './pages.js';
import { createPointerDrag } from './pointer-drag.js';
import { markScrollEdges } from './scroll-edges.js';

// A tab that's off with a reason to show is only aria-disabled: arrow keys stop on it, but nothing selects or moves it.
const isOff = tab => tab.matches(':disabled, [aria-disabled="true"]');
const enabledTab = '[role="tab"]:not(:disabled, [aria-disabled="true"])';

// The arrow keys, Home and End move focus between the tabs that take it; with automatic activation they also select an
// enabled one, through `order` rather than a click, so the tab's OnClick hears only clicks. The headers follow the order
// in which tabs register, so the tabs' order in the markup is reported to `order` too. Delete or Backspace on a closable
// tab closes it, as on a chip. In a list with data-reorderable, a drag along the list or Alt+Shift with an arrow along
// it, Home or End moves a tab as it does a tree's row: the move is reported to `order`, and the app makes it. The tabs'
// menu asks for the same moves through the handle.
export function attachTabs(list, order, followsSelection) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!list) {
        return null;
    }

    const reorderable = () => 'reorderable' in list.dataset;
    let moved = null;
    // One move at a time, so the next counts from the order the app's answer to the last one leaves. The list carries
    // data-moving until that answer arrives, which tests wait for before the next key.
    const move = (tab, method, ...args) => {
        if ('moving' in list.dataset) {
            return;
        }

        list.dataset.moving = '';
        const at = [...list.children].indexOf(tab);
        moved = { tab, at };
        callDotNet(order, method, ...args).finally(() => {
            delete list.dataset.moving;
            // A move the app didn't make leaves the tab in place, and no order report will come to clear it.
            const headers = headerIds();
            if (moved?.tab === tab && headers.indexOf(tab.id) === at
                && anchorIds(headers).join(' ') === headers.join(' ')) {
                moved = null;
            }
        });
    };
    // Whether the moved tab just took its place; if so, it's scrolled into view. A drop leaves it in view under the
    // pointer, and a move key leaves it in view with focus, which Blazor keeps on it. A move from the menu can put it
    // out of view, since Safari doesn't focus a pressed tab.
    const justMoved = () => {
        if (!moved?.tab.isConnected || [...list.children].indexOf(moved.tab) === moved.at) {
            return false;
        }

        scrollIntoList(moved.tab);
        moved = null;
        return true;
    };

    const onKeyDown = event => {
        const tab = event.target;
        const key = reorderable() && tab.parentElement === list ? moveKey(list, event) : null;
        if (key) {
            event.preventDefault();
            const [at, last] = [[...list.children].indexOf(tab), list.children.length - 1];
            // A key that can't move the tab, such as Home on the first one, asks the server nothing.
            const stays = isOff(tab) || at === 0 && ['ArrowUp', 'Home'].includes(key)
                || at === last && ['ArrowDown', 'End'].includes(key);
            if (!stays) {
                move(tab, 'OnMove', tab.id, key, nameOf(tab), 'keyboard');
            }

            return;
        }

        // Prevented on every tab, closable or not, so an app's shortcut that skips prevented keys leaves these alone.
        if ((event.key === 'Delete' || event.key === 'Backspace') && !event.altKey && !event.ctrlKey && !event.metaKey
            && tab.parentElement === list) {
            event.preventDefault();
            // A held key repeats, and each repeat would ask to close the tab again while the first close runs.
            if (tab.querySelector('[data-part="close"]') && !event.repeat) {
                callDotNet(order, 'OnClose', tab.id);
            }

            return;
        }

        const next = nextTab(list, event);
        if (!next) {
            return;
        }

        event.preventDefault();
        next.focus();
        if (list.dataset.activation === 'automatic' && !isOff(next)) {
            callDotNet(order, 'OnSelect', next.id);
        }
    };

    // Scrolling only the list leaves the page where it is. A tab is revealed only as it becomes selected or moves, so a
    // row the user has since scrolled stays put. A hidden row can't be measured, so it waits until it's shown. A move
    // the user just made leaves the row as it is, with the moved tab in view, and only notes the selected tab's place.
    let revealed = null;
    const revealSelected = (scroll = true) => {
        const tab = list.querySelector(':scope > [aria-selected="true"]');
        if (!tab) {
            revealed = null;
            return;
        }

        const place = `${tab.id} ${[...list.children].indexOf(tab)}`;
        if (list.clientWidth === 0 || place === revealed) {
            return;
        }

        revealed = place;
        if (scroll) {
            scrollIntoList(tab);
        }
    };
    const scrollIntoList = tab => inColumn() ? scrollTabIntoColumn(list, tab) : scrollTabIntoRow(list, tab);
    // Scroll buttons show while the row overflows, each turned off at its own end; a click scrolls by most of the row.
    // A column scrolls up and down instead.
    const scrollStep = 0.8;
    // Some zoom levels leave the row a fraction of a pixel from its end.
    const tolerance = 1;
    const root = list.parentElement;
    const inColumn = () => list.getAttribute('aria-orientation') === 'vertical';
    const scrollers = () => [...root.querySelectorAll(':scope > .tb-tabs__scroll')];
    const updateScrollers = () => {
        const column = inColumn();
        const overflow = column ? list.scrollHeight - list.clientHeight : list.scrollWidth - list.clientWidth;
        // Right-to-left rows scroll to negative positions.
        const along = column ? list.scrollTop : Math.abs(list.scrollLeft);
        for (const cell of scrollers()) {
            const hide = overflow <= tolerance;
            if (cell.hidden !== hide) {
                cell.hidden = hide;
            }

            const toStart = cell.classList.contains('tb-tabs__scroll--start');
            cell.querySelector('button').disabled = toStart ? along <= tolerance : along >= overflow - tolerance;
        }
    };
    const scrollerOf = event => {
        const cell = event.target.closest?.('.tb-tabs__scroll');
        return cell?.parentElement === root ? cell : null;
    };
    const onScrollerClick = event => {
        const cell = scrollerOf(event);
        if (!cell) {
            return;
        }

        const toStart = cell.classList.contains('tb-tabs__scroll--start');
        const behavior = matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth';
        if (inColumn()) {
            list.scrollBy({ top: (toStart ? -1 : 1) * list.clientHeight * scrollStep, behavior });
            return;
        }

        const backward = toStart !== (getComputedStyle(list).direction === 'rtl');
        list.scrollBy({ left: (backward ? -1 : 1) * list.clientWidth * scrollStep, behavior });
    };
    // A press leaves focus where it was, as on a number field's step buttons.
    const onScrollerPress = event => {
        if (scrollerOf(event)) {
            event.preventDefault();
        }
    };
    // A row that grows for a moment, as when its dialog is restored from minimized or maximized, can lose the scroll
    // that showed the selected tab, so a resize that cuts off a tab that showed whole brings it back. A row the user
    // scrolled away from the selected tab stays put.
    let selectedShown = false;
    const selectedFits = () => {
        const tab = selectedTab();
        if (!tab) {
            return false;
        }

        const [own, row] = [tab.getBoundingClientRect(), list.getBoundingClientRect()];
        return inColumn() ? own.top >= row.top - tolerance && own.bottom <= row.bottom + tolerance
            : own.left >= row.left - tolerance && own.right <= row.right + tolerance;
    };
    const noteSelected = () => {
        if (list.clientWidth > 0) {
            selectedShown = selectedFits();
        }
    };
    const keepSelectedShown = () => {
        if (list.clientWidth > 0 && selectedShown && !selectedFits()) {
            scrollIntoList(selectedTab());
        }

        noteSelected();
    };
    const onScroll = () => {
        noteSelected();
        updateScrollers();
    };
    root.addEventListener('click', onScrollerClick);
    root.addEventListener('mousedown', onScrollerPress);
    list.addEventListener('scroll', onScroll, { passive: true });
    // The row fades at each side that has more tabs past it, where no scrollbar shows that it scrolls.
    const edges = markScrollEdges(list);

    // A focused tab the parent removes, by any route, hands focus on as a closed tab does: to the tab selected in its
    // place if it was the selected one, or else to the next enabled tab or the one before. Removing a tab after focus
    // has left it moves nothing.
    let focused = null;
    // A removal whose focus waits for the parent's new index to be applied.
    let waiting = null;
    // The tab that was selected when the last changes ended. A tab that goes away as the app selects another has
    // already lost aria-selected by the time it is removed.
    const selectedTab = () => list.querySelector(':scope > [role="tab"][aria-selected="true"]');
    let shown = selectedTab();
    const onFocusIn = event => focused = event.target.parentElement === list ? event.target : null;
    // Chromium sends focusout while it removes the focused tab, and a window losing focus sends it too while the tab
    // keeps focus, so wait a microtask to see whether focus really went elsewhere.
    const onFocusOut = event => queueMicrotask(() => {
        if (event.target === focused && event.target.isConnected && list.ownerDocument.activeElement !== event.target) {
            focused = null;
        }
    });
    const refocus = records => {
        const removedBy = new Map(records.flatMap(record => [...record.removedNodes].map(node => [node, record])));
        const removal = focused && !focused.isConnected && removedBy.get(focused);
        if (removal) {
            // Focus follows the selection if the tab that went away was selected, and always in a ribbon.
            const follows = followsSelection || focused === shown;
            waiting = { removal, removedBy, follows };
            focused = null;
        }

        if (!waiting || (waiting.follows && list.hasAttribute('data-settling'))) {
            return;
        }

        const { removal: gone, removedBy: removals, follows } = waiting;
        waiting = null;
        const active = list.ownerDocument.activeElement;
        if (active && active !== list.ownerDocument.body) {
            return;
        }

        const selected = follows
            ? list.querySelector(':scope > [role="tab"][aria-selected="true"]:not(:disabled)') : null;
        // A neighbor removed in the same render is passed over by continuing from the siblings its removal recorded.
        const enabled = node => node.isConnected && node.matches?.(enabledTab);
        const nearest = (node, side) => {
            while (node && !enabled(node)) {
                node = node.isConnected ? node[side] : removals.get(node)?.[side];
            }

            return node;
        };
        (selected ?? nearest(gone.nextSibling, 'nextSibling') ?? nearest(gone.previousSibling, 'previousSibling'))
            ?.focus();
    };

    const updatePanelStop = () => {
        const id = list.querySelector(':scope > [aria-selected="true"]')?.getAttribute('aria-controls');
        const panel = id && list.ownerDocument.getElementById(id);
        if (panel) {
            settlePanelStop(list, panel);
        }
    };

    // A panel that kept its stop because it had focus is decided again once focus has left it.
    const onPanelFocusOut = event => {
        if (event.target.parentElement === root) {
            updatePanelStop();
        }
    };

    // Tabs arriving already selected change no attribute, and may not change the row's size.
    const selection = new MutationObserver(records => {
        refocus(records);
        shown = selectedTab();
        revealSelected(!justMoved());
        noteSelected();
        watchTabs();
        updateScrollers();
    });
    selection.observe(list, { childList: true, subtree: true, attributes: true,
        attributeFilter: ['aria-selected', 'data-settling'] });
    // This covers what no selection change does: the first render and a hidden row being shown, which is also when a
    // panel's content can first be seen to start with a control.
    // The buttons come first, since showing or hiding them changes how much of the row is left to show the tab.
    const sizes = watchSizes(() => {
        updateScrollers();
        revealSelected();
        keepSelectedShown();
        updatePanelStop();
    });
    // A tab whose label grows changes how far the row overflows without resizing the list.
    const watched = new Set();
    const watchTabs = () => {
        for (const tab of list.querySelectorAll(':scope > [role="tab"]')) {
            if (!watched.has(tab)) {
                watched.add(tab);
                sizes.observe(tab);
            }
        }

        for (const tab of watched) {
            if (!tab.isConnected) {
                watched.delete(tab);
                sizes.unobserve(tab);
            }
        }
    };
    sizes.observe(list);
    watchTabs();

    const headerIds = () => [...list.querySelectorAll(':scope > [role="tab"]')].map(tab => tab.id);
    // The tabs in the order the app renders them. Tabs nested in a panel leave anchors here too, but have no header.
    const anchorIds = headers => [...list.parentElement.querySelectorAll('[data-part="tab-anchor"]')]
        .map(anchor => anchor.dataset.tab).filter(id => headers.includes(id));
    let reported = null;
    const reportOrder = () => {
        const headers = headerIds();
        const anchors = anchorIds(headers);
        // A tab added in its place is reported too, so the server stops waiting for its order.
        const ids = anchors.join(' ');
        if (anchors.length === headers.length && ids !== reported) {
            reported = ids;
            callDotNet(order, 'OnReorder', anchors);
        }
    };

    const holdsAnchor = node => node.nodeType === Node.ELEMENT_NODE
        && (node.matches('[data-part="tab-anchor"]') || node.querySelector('[data-part="tab-anchor"]'));
    // Only a changed header or a moved anchor can change the order, so it isn't reported for other updates.
    const observer = new MutationObserver(records => {
        if (records.some(record => record.target === list
            || [...record.addedNodes, ...record.removedNodes].some(holdsAnchor))) {
            reportOrder();
        }

        // Scroll buttons turned on after attachTabs ran arrive hidden, on a row that may already overflow.
        if (records.some(record => record.target === root)) {
            updateScrollers();
        }

        updatePanelStop();
    });
    // A panel shown again, a control turned off or hidden, a new choice of which panels are stops, and text that
    // fills in before a panel's first control add no node.
    observer.observe(list.parentElement, {
        childList: true, subtree: true, characterData: true, attributes: true,
        attributeFilter: ['disabled', 'hidden', 'data-focusable-panels'],
    });
    // A press on a close mark is a click, not a drag, and a drop that would leave the tab in place moves nothing.
    let dragged = null;
    let over = null;
    const clearDrop = () => {
        over?.tab.removeAttribute('data-drop');
        over = null;
    };
    const endDrag = () => {
        dragged?.removeAttribute('data-dragging');
        root.removeAttribute('data-dragging');
        dragged = null;
        clearDrop();
    };
    const pointerDrag = createPointerDrag(list, {
        itemSelector: enabledTab,
        ignoreSelector: '[data-part="close"]',
        ownsPress: target => reorderable() && target.closest('[role="tab"]')?.parentElement === list,
        scrollsSideways: () => !inColumn(),
        scrollsDown: () => inColumn(),
        onStart: tab => {
            dragged = tab;
            tab.dataset.dragging = '';
            root.dataset.dragging = '';
        },
        onMove: event => {
            const target = dropTarget(list, event);
            const tabs = [...list.children];
            const from = tabs.indexOf(dragged);
            const slot = target ? tabs.indexOf(target.tab) + (target.before ? 0 : 1) : from;
            if (slot === from || slot === from + 1) {
                clearDrop();
                return;
            }

            if (over?.tab === target.tab && over.before === target.before) {
                return;
            }

            clearDrop();
            target.tab.dataset.drop = target.before ? 'before' : 'after';
            over = target;
        },
        onDrop: () => {
            const [tab, target] = [dragged, over];
            endDrag();
            if (tab && target) {
                move(tab, 'OnDrop', tab.id, target.tab.id, target.before, nameOf(tab));
            }
        },
        onCancel: endDrag,
    });
    // A finger resting longer than a pickup opens the tabs' menu, which takes the press from the drag.
    const onMenuOpening = event => {
        if (event.newState === 'open' && event.target.parentElement === root && event.target.role === 'menu') {
            pointerDrag.cancel();
        }
    };

    // A tab may have rendered between the first render and this call.
    reportOrder();
    // Decided before data-ready is set, so whoever waits for that mark finds the stop settled.
    updatePanelStop();
    list.addEventListener('keydown', onKeyDown);
    list.addEventListener('focusin', onFocusIn);
    list.addEventListener('focusout', onFocusOut);
    root.addEventListener('focusout', onPanelFocusOut);
    // A popover's toggle events don't bubble, so they are heard on their way down.
    root.addEventListener('beforetoggle', onMenuOpening, { capture: true });
    list.dataset.ready = '';
    const handle = DotNet.createJSObjectReference(keepHandle(list, {
        // Called for an item of a tab's menu, with the key that makes the same move. It doesn't wait for the app, which
        // may take longer to answer than .NET waits for a script.
        move(id, key, input) {
            const tab = [...list.children].find(each => each.id === id);
            if (tab) {
                move(tab, 'OnMove', id, key, nameOf(tab), input);
            }
        },
        // Called when the app refuses a change, which leaves focus on the tab the user chose.
        focusSelected() {
            if (list.contains(list.ownerDocument.activeElement)) {
                selectedTab()?.focus();
            }
        },
        dispose() {
            pointerDrag.dispose();
            endDrag();
            observer.disconnect();
            selection.disconnect();
            sizes.disconnect();
            list.removeEventListener('keydown', onKeyDown);
            list.removeEventListener('focusin', onFocusIn);
            list.removeEventListener('focusout', onFocusOut);
            root.removeEventListener('focusout', onPanelFocusOut);
            root.removeEventListener('beforetoggle', onMenuOpening, { capture: true });
            list.removeEventListener('scroll', onScroll);
            edges.dispose();
            root.removeEventListener('click', onScrollerClick);
            root.removeEventListener('mousedown', onScrollerPress);
        },
    }));
    return { handle };
}

// Scrolls a row of tabs, and only the row, until the tab shows, clear of the row's scroll padding, where a row with
// more tabs past its edge fades. A tab wider than the room that leaves shows the start of its label at the row's edge.
export function scrollTabIntoRow(list, tab) {
    const own = tab.getBoundingClientRect();
    const row = list.getBoundingClientRect();
    const style = getComputedStyle(list);
    const [before, after] = [parseFloat(style.scrollPaddingLeft) || 0, parseFloat(style.scrollPaddingRight) || 0];
    const wider = own.width > row.width - before - after;
    const start = own.left - row.left - (wider ? 0 : before);
    const end = own.right - row.right + (wider ? 0 : after);
    const left = wider ? (style.direction === 'rtl' ? end : start) : start < 0 ? start : Math.max(end, 0);
    list.scrollBy({ left, behavior: 'instant' });
}

// Scrolls a column of tabs, and only the column, until the tab shows. A tab taller than the column shows its top.
function scrollTabIntoColumn(list, tab) {
    const own = tab.getBoundingClientRect();
    const column = list.getBoundingClientRect();
    const [above, below] = [own.top - column.top, own.bottom - column.bottom];
    list.scrollBy({ top: above < 0 || own.height > column.height ? above : Math.max(below, 0), behavior: 'instant' });
}

// The tab that an arrow key, Home or End moves to from the focused one, if the key moves at all.
export function nextTab(list, event) {
    const tabs = [...list.querySelectorAll(':scope > [role="tab"]:not(:disabled)')];
    const index = tabs.indexOf(event.target);
    if (index < 0 || event.altKey || event.ctrlKey || event.metaKey) {
        return null;
    }

    const rtl = getComputedStyle(list).direction === 'rtl';
    const forward = list.getAttribute('aria-orientation') === 'vertical' ? 'ArrowDown'
        : rtl ? 'ArrowLeft' : 'ArrowRight';
    const back = { ArrowDown: 'ArrowUp', ArrowRight: 'ArrowLeft', ArrowLeft: 'ArrowRight' }[forward];
    return {
        [forward]: tabs[(index + 1) % tabs.length],
        [back]: tabs[(index - 1 + tabs.length) % tabs.length],
        Home: tabs[0],
        End: tabs.at(-1),
    }[event.key];
}

// The move Alt+Shift with this key asks for: ArrowUp back and ArrowDown on, whichever way the list runs, Home or End.
function moveKey(list, event) {
    if (!event.altKey || !event.shiftKey || event.ctrlKey || event.metaKey) {
        return null;
    }

    if (event.key === 'Home' || event.key === 'End') {
        return event.key;
    }

    const [back, forward] = list.getAttribute('aria-orientation') === 'vertical' ? ['ArrowUp', 'ArrowDown']
        : getComputedStyle(list).direction === 'rtl' ? ['ArrowRight', 'ArrowLeft'] : ['ArrowLeft', 'ArrowRight'];
    return { [back]: 'ArrowUp', [forward]: 'ArrowDown' }[event.key] ?? null;
}

// The tab nearest the pointer along the list, and whether the pointer is over its first half in reading order.
function dropTarget(list, event) {
    const column = list.getAttribute('aria-orientation') === 'vertical';
    const along = column ? event.clientY : event.clientX;
    const backward = !column && getComputedStyle(list).direction === 'rtl';
    let nearest = null;
    let distance = Infinity;
    for (const tab of list.querySelectorAll(':scope > [role="tab"]')) {
        const box = tab.getBoundingClientRect();
        const [start, end] = column ? [box.top, box.bottom] : [box.left, box.right];
        const away = Math.max(start - along, 0, along - end);
        if (away < distance) {
            [nearest, distance] = [{ tab, middle: (start + end) / 2 }, away];
        }
    }

    return nearest && { tab: nearest.tab, before: (along < nearest.middle) !== backward };
}

// A tab's name as screen readers read it: its text, without the icon and close mark hidden from them.
function nameOf(tab) {
    const walker = tab.ownerDocument.createTreeWalker(tab, NodeFilter.SHOW_ELEMENT | NodeFilter.SHOW_TEXT, node =>
        node.nodeType === Node.ELEMENT_NODE && /** @type {Element} */ (node).getAttribute('aria-hidden') === 'true'
            ? NodeFilter.FILTER_REJECT : NodeFilter.FILTER_ACCEPT);
    let name = '';
    for (let node = walker.nextNode(); node; node = walker.nextNode()) {
        if (node.nodeType === Node.TEXT_NODE) {
            name += /** @type {Text} */ (node).data;
        }
    }

    return name.trim();
}

const pictures = 'img:not([alt=""]), svg, canvas, video';
// Controls that share one tab stop: the arrow keys reach the ones Tab skips. Anything else that only script can focus,
// such as a list that scrolls, holds content people read.
const skippedByTab = ':is(a, button, input, select, textarea, [role=tab], [role=option], [role=treeitem], [role=row], '
    + '[role=gridcell], [role=columnheader], [role=rowheader], [role=radio], [role^=menuitem], [role=button], '
    + '[role=link], [role=checkbox], [role=switch])[tabindex="-1"]';

// Whether Tab reaches a control in the panel before anything else people read or look at there. Text that names
// something, in a label, a legend or an element an aria-labelledby points at, doesn't count. Neither does a control Tab
// skips because it shares one tab stop with others, such as the tabs before a nested list's selected one.
export function startsWithControl(panel) {
    // WebKit answers checkVisibility from its last layout, which new content from an enhanced navigation hasn't had.
    panel.getBoundingClientRect();
    const names = element => element.id !== ''
        && panel.querySelector(`[aria-labelledby~="${CSS.escape(element.id)}"]`) !== null;
    // An element with display: contents has no box of its own, but what it holds still shows.
    const shows = element => element.checkVisibility() || getComputedStyle(element).display === 'contents';
    // A control Tab reaches is never passed over, though it may name what it opens, as a menu's button does.
    const skipped = element => !isTabbable(element) && (!shows(element)
        || element.matches(`legend, [aria-hidden="true"], ${skippedByTab}`) || names(element));
    const walker = document.createTreeWalker(panel, NodeFilter.SHOW_ELEMENT | NodeFilter.SHOW_TEXT, node =>
        node.nodeType === Node.ELEMENT_NODE && skipped(node) ? NodeFilter.FILTER_REJECT : NodeFilter.FILTER_ACCEPT);
    for (let node = walker.nextNode(); node; node = walker.nextNode()) {
        if (node.nodeType === Node.TEXT_NODE) {
            if (/** @type {Text} */ (node).data.trim() !== '' && !node.parentElement.closest('label')) {
                return false;
            }
        } else if (isTabbable(node)) {
            return true;
        } else if (/** @type {Element} */ (node).matches(pictures)) {
            return false;
        }
    }

    return false;
}

// The server makes every shown panel a tab stop unless FocusablePanels is Never. With Auto, this takes the stop away
// from a panel that starts with a control, and gives it back when the panel no longer does. A panel that has focus
// keeps its stop, or focus would be lost.
function settlePanelStop(list, panel) {
    const stops = list.dataset.focusablePanels;
    const stop = stops === 'always' || stops !== 'never' && !startsWithControl(panel);
    if (stop && !panel.hasAttribute('tabindex')) {
        panel.tabIndex = 0;
    } else if (!stop && panel.hasAttribute('tabindex') && panel !== panel.ownerDocument.activeElement) {
        panel.removeAttribute('tabindex');
    }
}

// Until the page is interactive, clicks and keys select tabs here, and find-in-page selects the tab whose panel holds a
// match. Blazor renders an interactive tab with data-ready and selects it from then on.
const staticTab = event => event.target.closest?.('.tb-tabs__list > [role="tab"]:not([data-ready], :disabled)');
document.addEventListener('click', event => {
    const tab = staticTab(event);
    if (tab) {
        select(tab);
    }
});
document.addEventListener('keydown', event => {
    const tab = staticTab(event);
    const next = tab && nextTab(tab.parentElement, event);
    if (next) {
        event.preventDefault();
        next.focus();
        if (tab.parentElement.dataset.activation === 'automatic') {
            select(next);
        }
    }
});
document.addEventListener('beforematch', event => {
    const panel = /** @type {Element} */ (event.target);
    if (panel.matches('.tb-tabs__panel')) {
        select(panel.ownerDocument.getElementById(panel.getAttribute('aria-labelledby')));
    }
}, true);
// The browser may show a match before this script runs, so the tab whose panel it showed is selected now.
for (const tab of document.querySelectorAll('.tb-tabs__list > [role="tab"]:not([data-ready])[aria-selected="false"]')) {
    if (document.getElementById(tab.getAttribute('aria-controls'))?.hidden === false) {
        select(tab);
    }
}

// A static page's panels don't change by themselves, so this decides the shown panels' stops as the script starts and
// after an enhanced navigation brings new ones. Once a list is interactive, it decides its own.
export function settleStaticPanelStops() {
    const shown = '.tb-tabs__list > [role="tab"]:not([data-ready])[aria-selected="true"]';
    for (const tab of document.querySelectorAll(shown)) {
        const panel = document.getElementById(tab.getAttribute('aria-controls'));
        if (panel) {
            settlePanelStop(tab.parentElement, panel);
        }
    }
}
settleStaticPanelStops();

// A tab with no panel switches a view rendered elsewhere, which only Blazor can do.
function select(tab) {
    if (!tab.hasAttribute('aria-controls') || isOff(tab)) {
        return;
    }

    for (const other of tab.parentElement.querySelectorAll(':scope > [role="tab"]')) {
        const selected = other === tab;
        other.setAttribute('aria-selected', selected);
        other.tabIndex = selected ? 0 : -1;
        const panel = tab.ownerDocument.getElementById(other.getAttribute('aria-controls'));
        if (panel && selected) {
            // Shown first, since a hidden panel's controls don't count.
            panel.removeAttribute('hidden');
            settlePanelStop(tab.parentElement, panel);
        } else if (panel) {
            // Like the server's markup, a disabled tab's panel is plain hidden, so find skips it.
            panel.setAttribute('hidden', isOff(other) ? '' : 'until-found');
            panel.removeAttribute('tabindex');
        }
    }
}
