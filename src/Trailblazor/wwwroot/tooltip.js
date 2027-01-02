import { createAnchoredPosition } from './anchored-position.js';
import { isComposing } from './composing.js';
import { onEachPage } from './pages.js';
import { hiddenWhileClosed } from './closing-popups.js';

// Hover, focus and Escape stay in the browser, and one set of listeners serves every tooltip, so a tooltip costs the
// server nothing, even to set up. The JS initializer imports this at startup; each bubble carries its own settings.
const focusableSelector = 'a[href], button, input, select, textarea, [tabindex]';
// A TbTooltip wraps its trigger, and cut-off text that shows its full text in a tooltip is its own trigger.
// What takes focus itself, rather than through a field or an active option.
const focusTakers = 'a[href], button, summary, [role=button], [role=link], [role=menuitem], [role=menuitemcheckbox], '
    + '[role=menuitemradio], [role=tab], [role=treeitem], [role=row], [role=gridcell]';
// A trigger that a press does nothing else to: no role of its own, and neither a control nor inside one, nor in a cell
// or a row that takes the press.
const controls = `${focusTakers}, input, select, textarea, label, [contenteditable], [role=option], [role=checkbox], `
    + '[role=radio], [role=switch], :is([role=grid], [role=treegrid], [data-row-clicks]) > tbody > tr[data-part=row] > td';
const isPlain = trigger => !trigger.matches('[role]') && !trigger.closest(controls);
// Text that a grid's column or a scheduler's event cuts off, which gets its bubble from addBubble.
const cutText = ':is(.tb-data-grid__text, .tb-scheduler__event-text)';
const eventTime = '.tb-scheduler__event-time';
// Controls that are off and hold the reason in a bubble of their own.
const reasons = '.tb-button--reason, .tb-nav-menu__link--reason, .tb-tabs__tab--reason';
const anchorSelector = `.tb-tooltip-anchor, .tb-text--full-text, ${reasons}, ${cutText}`;
const bubbleSelector = `:is(${anchorSelector}) > [data-part="tooltip"]`;

// The trigger each bubble describes, so its description can be taken back when the bubble goes.
const described = new WeakMap();
const timers = new WeakMap();
// One tooltip shows at a time, as in an operating system, so showing one hides any other, even one shown for focus.
let shown = null;
// The anchor the pointer last rested on, whose tooltip may still be waiting out its delay.
let waiting = null;
// Once the pointer shows a tooltip, the next one it reaches shows at once, as along a toolbar, until this long after
// the last one hides. A tooltip shown for keyboard focus doesn't count, so a pointer passing by leaves it alone.
const skipWindow = 500;
let hidAt = -Infinity;

const bubbleOf = anchor => anchor?.querySelector(':scope > [data-part="tooltip"]') ?? null;
// A tooltip the app holds open or shut with Open has "true" or "false" here, and hover and focus leave it alone.
const heldOf = anchor => bubbleOf(anchor)?.dataset.open;
// The cut-off text at an element. An event's time stands for its title, whose tooltip shows both.
const cutTextAt = target =>
    target?.closest?.(eventTime)?.parentElement.querySelector(cutText) ?? target?.closest?.(cutText);
const anchorOf = target => {
    const anchor = cutTextAt(target) ?? target?.closest?.(anchorSelector);
    return bubbleOf(anchor) ? anchor : null;
};
const isOn = (anchor, target) => anchor.contains(target) || anchorOf(target) === anchor;

// Cut-off text alone inside something that takes focus, such as a link or a grid's cell, is no tab stop of its own;
// focus on the holder shows its tooltip instead, when it holds exactly one such text. Without one, so does a lone
// anchor marked data-holder-focus, such as a tab's error mark. text.js uses this list to tell whether a text sits in
// one.
export const textHolders = `${focusTakers}, :is([role=grid], [role=treegrid]) :is(td, th)`;
const heldTextOf = target => {
    const lone = selector => {
        const anchors = [...(target?.querySelectorAll?.(selector) ?? [])]
            .filter(anchor => bubbleOf(anchor) && anchor.parentElement.closest(textHolders) === target);
        return anchors.length === 1 ? anchors[0] : null;
    };
    return lone(`.tb-text--full-text, ${cutText}`) ?? lone('[data-holder-focus]');
};

// The button that opens a tree row takes focus for its cell.
const holderOf = target => target.matches?.('.tb-data-grid__tree-toggle') ? target.closest('td') : target;

// A cell's bubble repeats its text, and an event's the event's name, which holds its title and time.
const wholeTextOf = text => text.closest('[data-part="event"]')?.getAttribute('aria-label')
    ?? text.firstChild.textContent;

// Blazor writes a cell's or an event's new text into the text node it has, and the bubble beside it follows. An event's
// new end can change only its name.
const cutTexts = new MutationObserver(records => {
    for (const { target, attributeName } of records) {
        const text = attributeName
            ? /** @type {Element} */ (target).querySelector(`:scope > ${cutText}`) : cutTextAt(target.parentElement);
        const bubble = bubbleOf(text);
        if (bubble) {
            bubble.textContent = wholeTextOf(text);
        }
    }
});

// An event's title and time keep to one line each. A short event takes the space around their letters first, and cuts
// into the letters once its lines are shorter than the text's size.
export const isCutOff = text => text.scrollWidth > text.clientWidth
    || (text.matches('.tb-data-grid__text') ? text.scrollHeight > text.clientHeight
        : text.clientHeight < parseFloat(getComputedStyle(text).fontSize));

// A grid may cut off thousands of texts, so one gets a bubble only while the pointer or focus is on it. The grid's
// table or the scheduler around it has the app's delays.
const addBubble = text => {
    const old = bubbleOf(text);
    if (old) {
        delete old.dataset.leaving;
    } else if (text && [text, ...text.parentElement.querySelectorAll(`:scope > ${eventTime}`)].some(isCutOff)) {
        const bubble = text.ownerDocument.createElement('span');
        const { showDelay, hideDelay } = text.closest('[data-show-delay]').dataset;
        Object.assign(bubble.dataset,
            { part: 'tooltip', placement: 'Top', align: 'Center', offset: 6, showDelay, hideDelay });
        // It only repeats what screen readers read in the cell or as the event's name.
        for (const [name, value] of [['popover', 'manual'], ['role', 'tooltip'], ['aria-hidden', 'true']]) {
            bubble.setAttribute(name, value);
        }

        bubble.className = 'tb-tooltip';
        bubble.textContent = wholeTextOf(text);
        cutTexts.observe(text.parentElement,
            { characterData: true, subtree: true, attributeFilter: ['aria-label'] });
        text.append(bubble);
    }
};

// Takes away a bubble that addBubble made, once it has faded out, unless the pointer or focus is back on its text.
const removeBubble = async bubble => {
    if (bubble?.parentElement?.matches(cutText)) {
        bubble.dataset.leaving = '';
        await Promise.allSettled(bubble.getAnimations().map(animation => animation.finished));
        if ('leaving' in bubble.dataset) {
            bubble.remove();
        }
    }
};

// When something else, such as Escape or another tooltip, hides a tooltip the app holds open, it tells the app so Open
// can follow.
const hideShown = () => {
    if (shown) {
        const { anchor, tooltip, position } = shown;
        shown = null;
        if (heldOf(anchor) === 'true') {
            anchor.dispatchEvent(new CustomEvent('tb-tooltip-dismiss', { bubbles: true }));
        }

        position.dispose();
        if (tooltip.matches(':popover-open')) {
            tooltip.hidePopover();
        }

        removeBubble(tooltip);
    }
};

// Drops the anchor's waiting show or hide. A waiting hide marks the bubble data-hiding, which a test's settle waits out.
const cancel = anchor => {
    clearTimeout(timers.get(anchor));
    delete bubbleOf(anchor)?.dataset.hiding;
};

const show = (anchor, byPointer = false) => {
    cancel(anchor);
    const tooltip = bubbleOf(anchor);
    if (tooltip && !tooltip.matches(':popover-open')) {
        hideShown();
        tooltip.showPopover();
        const { placement, align, offset } = tooltip.dataset;
        const position = createAnchoredPosition(tooltip, anchor, { side: placement, align, offset: +offset });
        shown = { anchor, tooltip, position, byPointer };
    }
};

const hide = anchor => {
    cancel(anchor);
    if (shown?.anchor === anchor) {
        hideShown();
    } else {
        removeBubble(bubbleOf(anchor));
    }
};

// Shows or hides a tooltip as the app's Open says. Released to null, it stays only while the pointer or keyboard focus
// is still on it, as hover and focus would have it.
const follow = anchor => {
    const held = heldOf(anchor);
    if (held === 'true') {
        show(anchor);
        // Held now, so a press elsewhere no longer hides it, even if the pointer showed it first.
        if (shown?.anchor === anchor) {
            shown.byPointer = false;
        }
    } else if (held === 'false') {
        hide(anchor);
    } else if (shown?.anchor === anchor && !anchor.matches(':hover, :focus-visible')
        && !anchor.querySelector(':focus-visible')) {
        hide(anchor);
    }
};

const later = (anchor, action, delay) => {
    cancel(anchor);
    timers.set(anchor, setTimeout(() => action(anchor), +delay));
};

const showSoon = anchor => {
    waiting = anchor;
    if (shown?.byPointer || performance.now() - hidAt < skipWindow) {
        show(anchor, true);
        return;
    }

    later(anchor, waited => show(waited, true), bubbleOf(anchor).dataset.showDelay);
};

// The tooltip is inside the anchor, so moving onto it keeps it open, unless it's forced over the anchor and lets
// presses through. The CSS bridges the gap onto the tooltip, and the hide delay covers a path that strays off the
// bridge (WCAG 1.4.13 hoverable).
// A touch has no hover: its user gets a tooltip by focusing a text field, by pressing a trigger that does nothing else
// or by a long press, so a touch neither starts a tooltip's show delay nor hides one when it leaves the trigger.
document.addEventListener('pointerover', event => {
    // A tooltip shown during a drag, such as one that selects cells, would cover what the pointer goes to. A pen that
    // can't hover has its button down as it first arrives, so this leaves it alone.
    if (event.pointerType === 'mouse' && event.buttons !== 0) {
        return;
    }

    addBubble(cutTextAt(event.target));
    const anchor = anchorOf(event.target);
    if (anchor && heldOf(anchor) === undefined && event.pointerType !== 'touch'
        && !isOn(anchor, event.relatedTarget)) {
        showSoon(anchor);
    }
});
document.addEventListener('pointerout', event => {
    const anchor = anchorOf(event.target);
    if (anchor && heldOf(anchor) === undefined && event.pointerType !== 'touch'
        && !isOn(anchor, event.relatedTarget)) {
        later(anchor, leaving => {
            if (shown?.anchor === leaving && shown.byPointer) {
                hidAt = performance.now();
            }

            hide(leaving);
        }, bubbleOf(anchor).dataset.hideDelay);
        bubbleOf(anchor).dataset.hiding = '';
    }
});

// Focus a click or tap leaves, or that a dialog closed by one hands back, isn't :focus-visible: its user wants the
// control, not its description. A text field is, since its user is about to type.
document.addEventListener('focusin', event => {
    const target = /** @type {Element} */ (event.target);
    const isVisible = target.matches(':focus-visible');
    if (isVisible) {
        addBubble(target.closest(cutText) ?? holderOf(target).querySelector(`:scope > ${cutText}`));
    }

    const anchor = anchorOf(target) ?? heldTextOf(holderOf(target));
    if (anchor && heldOf(anchor) === undefined && isVisible) {
        // Focus a closing popup hands back arrives mid-hide, when showPopover() throws, so the show waits a task.
        later(anchor, show, 0);
    }
});
document.addEventListener('focusout', event => {
    const anchor = anchorOf(event.target) ?? heldTextOf(holderOf(event.target));
    if (heldOf(anchor) === undefined) {
        hide(anchor);
    }
});
// A touch held still on a trigger shows its tooltip, as on Android, since on a touch screen that is the only way to
// read the name of an icon-only button. The press then neither clicks the trigger nor opens the browser's own menu.
const longPressDelay = 500;
const longPressSlop = 10;
// A long press may end with no click at all, so only a click this soon after the finger lifts is the press's.
const clickWindow = 1000;
// A text field keeps the platform's long press for selecting and pasting, and shows its tooltip on focus anyway.
const textEntry = 'input:not([type=button], [type=checkbox], [type=radio], [type=submit], [type=reset]), textarea, '
    + '[contenteditable]';
/** @type {{ anchor: Element, x: number, y: number, timer: number, shown: boolean, until: number } | null} */
let pressing = null;

const showPressed = () => {
    if (pressing && !pressing.shown) {
        clearTimeout(pressing.timer);
        pressing.shown = true;
        addBubble(pressing.anchor.closest(cutText));
        show(pressing.anchor, true);
    }
};

const startLongPress = (/** @type {Element} */ anchor, /** @type {PointerEvent} */ event) => {
    pressing = { anchor, x: event.clientX, y: event.clientY, timer: 0, shown: false, until: Infinity };
    pressing.timer = setTimeout(showPressed, longPressDelay);
};

// A press that lifts or moves before the delay is a tap or a scroll, so it goes on as one.
const dropLongPress = () => {
    if (pressing && !pressing.shown) {
        clearTimeout(pressing.timer);
        pressing = null;
    }
};

const liftLongPress = () => {
    if (pressing?.shown) {
        pressing.until = performance.now() + clickWindow;
    }

    dropLongPress();
};

document.addEventListener('pointermove', event => {
    if (pressing && Math.hypot(event.clientX - pressing.x, event.clientY - pressing.y) > longPressSlop) {
        dropLongPress();
    }
});
document.addEventListener('pointerup', liftLongPress);
document.addEventListener('pointercancel', liftLongPress);
// Captured on the trigger's own window, so the click a long press ends with never reaches the trigger or the app.
// A trigger in another window gets the click there before the page hears its copy.
const holdBackClick = (/** @type {MouseEvent} */ event) => {
    if (pressing?.shown && performance.now() <= pressing.until
        && pressing.anchor.contains(/** @type {Node} */ (event.target))) {
        event.preventDefault();
        event.stopImmediatePropagation();
        pressing = null;
    }
};
onEachPage(page => page.defaultView.addEventListener('click', holdBackClick, true));
// Some browsers fire contextmenu for a resting finger sooner than the delay, which then counts as the long press.
document.addEventListener('contextmenu', event => {
    if (pressing && pressing.until === Infinity && pressing.anchor.contains(/** @type {Node} */ (event.target))) {
        event.preventDefault();
        showPressed();
    }
});

// A press on a trigger that's off, or on one that isn't a control, such as a relative timestamp, does nothing else,
// so it shows the tooltip, on touch too; the next press anywhere else hides it. A tooltip shown for keyboard focus stays, as focus
// does.
document.addEventListener('pointerdown', event => {
    const anchor = anchorOf(event.target);
    if (pressing) {
        clearTimeout(pressing.timer);
        pressing = null;
    }

    if (shown?.byPointer && !shown.anchor.contains(event.target)) {
        hideShown();
    }

    if (heldOf(anchor) !== undefined) {
        return;
    }

    const trigger = anchor && described.get(bubbleOf(anchor))?.trigger;
    const pressShows = trigger && (trigger.getAttribute('aria-disabled') === 'true' || isPlain(trigger));
    if (pressShows && trigger.contains(event.target)) {
        show(anchor, true);
        return;
    }

    hide(anchor);
    // A context menu's long press, and a sortable item's or reorderable tab's pickup, win over a tooltip inside them.
    if (event.pointerType === 'touch' && trigger?.contains(event.target) && !trigger.matches(textEntry)
        && !trigger.closest('.tb-context-menu:not([data-disabled]), .tb-sortable__item, '
            + '[role=tablist][data-reorderable] > [role=tab]')) {
        startLongPress(anchor, event);
    }
});

// Escape always dismisses a tooltip (WCAG 1.4.13), even one still waiting to show. The Escape that hides a shown one
// is used up, so a dialog around it stays open.
document.addEventListener('keydown', event => {
    if (isComposing(event)) {
        return;
    }

    if (event.key === 'Escape') {
        cancel(waiting);
    }

    if (event.key === 'Escape' && shown) {
        if (shown.tooltip.matches(':popover-open')) {
            event.preventDefault();
        }

        hideShown();
    }
});

// Adds the tooltip's id to the trigger's description unless it's already there, and takes it back while the
// tooltip only repeats the trigger's name (which a screen reader would then read twice) or is hidden from screen
// readers for good, not only while it's closed or because its trigger holds it. Then it sets a TbTooltip's data-ready, which tests wait for before
// hovering; text marks its own once it is measured.
function describe(tooltip) {
    const anchor = tooltip.parentElement;
    const trigger = anchor.querySelector(focusableSelector) ?? anchor;
    const ids = describedBy(trigger);
    const repeatsName = trigger.getAttribute('aria-label')?.trim() === tooltip.textContent.trim()
        || tooltip.dataset.describes === 'false'
        || (tooltip.getAttribute('aria-hidden') === 'true' && tooltip.dataset.describes !== 'true'
            && !hiddenWhileClosed(tooltip));
    if (!ids.includes(tooltip.id) && !repeatsName) {
        trigger.setAttribute('aria-describedby', [...ids, tooltip.id].join(' '));
    } else if (ids.includes(tooltip.id) && repeatsName) {
        setDescribedBy(trigger, ids.filter(id => id !== tooltip.id));
    }

    const isNew = !described.has(tooltip);
    described.set(tooltip, { anchor, trigger });
    if (anchor.matches('.tb-tooltip-anchor')) {
        anchor.dataset.ready = '';
    }

    // A bubble that arrives under focus or the pointer, as when its text appears or is found cut off, shows as if the
    // focus or pointer had just arrived, unless the app holds it.
    const focused = anchor.ownerDocument.activeElement;
    if (isNew && heldOf(anchor) !== undefined) {
        follow(anchor);
    } else if (isNew && focused?.matches(':focus-visible')
        && (anchor.contains(focused) || heldTextOf(holderOf(focused)) === anchor)) {
        later(anchor, show, 0);
    } else if (isNew && anchor.matches(':hover')) {
        showSoon(anchor);
    }
}

function forget(tooltip) {
    const { anchor, trigger } = described.get(tooltip);
    described.delete(tooltip);
    cancel(anchor);
    if (shown?.tooltip === tooltip) {
        hideShown();
    }

    setDescribedBy(trigger, describedBy(trigger).filter(id => id !== tooltip.id));
    if (!bubbleOf(anchor) && anchor.matches('.tb-tooltip-anchor')) {
        delete anchor.dataset.ready;
    }
}

function describedBy(element) {
    return (element.getAttribute('aria-describedby') ?? '').split(' ').filter(Boolean);
}

function setDescribedBy(element, ids) {
    if (ids.length > 0) {
        element.setAttribute('aria-describedby', ids.join(' '));
    } else {
        element.removeAttribute('aria-describedby');
    }
}

// Bubbles come and go as tooltips are turned on and off, and Blazor rewrites aria-describedby when a trigger
// re-renders, so the page is watched for both, and so is each other window that shows a part of it.
const onChanges = records => {
    const anchors = new Set();
    for (const record of records) {
        for (const node of record.removedNodes) {
            if (node.nodeType === Node.ELEMENT_NODE) {
                [node, ...node.querySelectorAll('[data-part="tooltip"]')].filter(bubble => described.has(bubble))
                    .forEach(forget);
            }
        }

        for (const node of record.addedNodes) {
            if (node.nodeType === Node.ELEMENT_NODE) {
                [node, ...node.querySelectorAll(bubbleSelector)].filter(bubble => bubble.matches(bubbleSelector))
                    .forEach(bubble => anchors.add(bubble.parentElement));
            }
        }

        // Menus and selects mark data-open too, so only a tooltip's bubble counts.
        if (record.attributeName === 'data-open') {
            if (record.target.matches(bubbleSelector)) {
                follow(record.target.parentElement);
            }
        } else {
            anchors.add(anchorOf(record.target));
        }
    }

    for (const anchor of anchors) {
        const tooltip = bubbleOf(anchor);
        if (tooltip?.isConnected) {
            describe(tooltip);
        }
    }
};
onEachPage(page => {
    const observer = new MutationObserver(onChanges);
    observer.observe(page,
        { childList: true, subtree: true, attributes: true,
            attributeFilter: ['aria-describedby', 'aria-hidden', 'data-describes', 'data-open'] });
    page.querySelectorAll(bubbleSelector).forEach(describe);
});
