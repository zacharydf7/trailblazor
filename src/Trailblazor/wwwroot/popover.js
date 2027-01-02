import { createAnchoredPosition } from './anchored-position.js';
import {
    firstTabbable, focusWentElsewhere, giveFocusBack, holdFocus, keepFocusNear, markedTarget, pathOf,
    stopKeepingFocusNear, watchTab,
} from './focus-scope.js';
import { createToggleReports } from './dotnet-call.js';
import { ignoreHeldKey } from './held-key.js';
import { viewOf } from './pages.js';
import { keepHandle } from './handles.js';

const showDelay = 300;
// The pointer crosses the gap between the trigger and the panel; this keeps the panel open on the way (WCAG 1.4.13).
const hideDelay = 300;

// Opening, closing and focus stay in the browser; only a bound Open or a TelemetryName reaches the server. A panel that
// doesn't take focus as it opens, such as a nav menu group's links, leaves it on the trigger. An anchor, { element,
// point }, places the panel beside that element or viewport point instead, and lets the popover go without a trigger.
export function createPopover(root, panel, options, hover, dotNetReference, takesFocus = true, anchor = null) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!root || !panel) {
        return null;
    }

    const trigger = root.querySelector(`[aria-controls="${panel.id}"]`);
    // Only a popover without a trigger holds nothing but its panel.
    if (!trigger && (!anchor || panel.previousElementSibling)) {
        throw new Error('A custom TbPopover trigger needs context.Attributes on its button.');
    }

    // Tests wait for this mark: on the trigger, or on the panel of a popover without one.
    const marked = trigger ?? panel;
    // A point has no element to measure, so the panel is placed against a box of no size there.
    const place = () => {
        const point = anchor?.point;
        if (point) {
            const box = { left: point.x, right: point.x, top: point.y, bottom: point.y, width: 0, height: 0 };
            return createAnchoredPosition(panel, root, { ...options, box: () => box });
        }

        // A field's popup, such as a date picker's calendar, opens beside the field's box wherever its button is.
        const box = 'tbFieldAnchor' in root.dataset ? root.closest('[data-part="control"]') : null;
        return createAnchoredPosition(panel, anchor?.element ?? box ?? trigger ?? root, options);
    };

    let position = null;
    let triggerPath = [];
    let openedAt = '';
    // A panel opened by hovering closes when the pointer leaves, until the user starts working in it.
    let openedByHover = false;
    let timer = 0;
    // A waiting hide marks the panel data-hiding, which a test's settle waits out.
    const cancel = () => {
        clearTimeout(timer);
        delete panel.dataset.hiding;
    };
    // The replay at attach and a toggle still queued from before it can both report one opening.
    let shown = false;
    const toggles = createToggleReports(dotNetReference);

    // A part marked data-tb-popover-focus, such as a date picker's calendar grid, takes focus instead of the first
    // tabbable control. It isn't autofocus, which a dialog or focus scope around a closed popover would look for. With
    // nothing to tab to, a panel with an arrow gives focus to the box that scrolls its content, so keys scroll it.
    const focusMark = () => panel.querySelector('[data-tb-popover-focus]');
    const scroller = () => panel.querySelector(':scope > [data-part="body"]');
    const takeFocus = () => {
        const target = (focusMark() && markedTarget(focusMark())) ?? firstTabbable(panel) ?? scroller() ?? panel;
        // Chromium and WebKit would scroll the panel for a sticky box that is already in view, as a tree select's is.
        target.focus({ preventScroll: getComputedStyle(target).position === 'sticky' });
    };
    // A field's calendar or tree is drawn as its button is first used, and takes keys once its own script has attached,
    // so focus stays on the button until both have happened.
    const canTakeFocus = () => !trigger?.hasAttribute('data-draw-on-use')
        && (!focusMark() || 'ready' in focusMark().dataset);
    let openedFrom = null;
    const arrivals = new MutationObserver(() => {
        if (!canTakeFocus()) {
            return;
        }

        arrivals.disconnect();
        if (focusWentElsewhere(panel, openedFrom)) {
            panel.hidePopover();
        } else if (!panel.contains(panel.ownerDocument.activeElement)) {
            takeFocus();
        }
    });
    const onBeforeToggle = event => {
        // Not on toggle, which runs a task later: a hover timer firing in between would reopen what Escape closed.
        cancel();
        if (event.newState === 'closed') {
            stopKeepingFocusNear(panel);
            // Focus inside the panel goes back to the trigger before the panel hides: the browser would return it to
            // what had it at opening, which after a hover isn't the trigger, and WebKit on Linux rings that even after
            // a click. Focus that has left the panel stays put. Without a trigger, the browser's own return, to what
            // had focus at opening, is the right one.
            if (panel.contains(panel.ownerDocument.activeElement)) {
                ignoreHeldKey(panel.ownerDocument);
                if (trigger) {
                    giveFocusBack(trigger, triggerPath, openedAt, element => element.focus());
                }
            }

            return;
        }

        triggerPath = trigger ? pathOf(trigger) : [];
        openedAt = location.href;
        // Focus is held here as well as on toggle, so a Tab that comes before the toggle event starts from the
        // trigger.
        if (trigger && takesFocus && !openedByHover) {
            holdFocus(trigger);
        }

        // toggle fires a task later, possibly after a paint, so the panel is placed in the next frame.
        viewOf(panel).requestAnimationFrame(() => {
            if (panel.matches(':popover-open') && !position) {
                position = place();
            }
        });
    };
    const onToggle = event => {
        const open = event.newState === 'open';
        toggles.report(open);

        // A panel that closed and opened again before the browser reported either gets one toggle, from open to open,
        // and takes focus as any opening does.
        const reopened = open && event.oldState === 'open' && shown;
        if (open === shown && !reopened) {
            return;
        }

        shown = open;
        trigger?.setAttribute('aria-expanded', String(open));
        if (open) {
            if (!openedByHover && takesFocus) {
                ignoreHeldKey(panel.ownerDocument);
                if (canTakeFocus()) {
                    takeFocus();
                } else {
                    openedFrom = holdFocus(trigger);
                    arrivals.observe(root, { subtree: true, attributeFilter: ['data-draw-on-use', 'data-ready'] });
                }
            }
        } else {
            arrivals.disconnect();
            position?.dispose();
            position = null;
            openedByHover = false;
        }
    };
    // A click on the trigger of a panel the pointer opened keeps it open on purpose, instead of toggling it shut.
    const onTriggerClick = event => {
        if (openedByHover && panel.matches(':popover-open')) {
            event.preventDefault();
            openedByHover = false;
            takeFocus();
        }
    };
    const onPanelFocusIn = event => {
        openedByHover = false;
        // A button in the panel can remove the popover itself, such as a confirmed delete that removes its row.
        if (!panel.contains(event.relatedTarget)) {
            keepFocusNear(panel, 0, trigger ?? panel);
        }
    };
    // Tabbing out of the panel closes it, so it doesn't cover what focus moves to (WCAG 2.4.11).
    const tab = watchTab(root);
    const onFocusOut = event => {
        if (tab.leaves(event) && panel.matches(':popover-open')) {
            panel.hidePopover();
        }
    };
    const show = () => {
        cancel();
        // Opening an auto popover closes the others, except ones it sits in, so a hover mustn't close what the user
        // opened elsewhere.
        const elsewhere = [...panel.ownerDocument.querySelectorAll('[popover="auto"]:popover-open')]
            .some(open => !open.contains(panel));
        // A trigger that's off can still get pointer events (a disabled one in some browsers, a focusable one always), but
        // opens nothing.
        if (!panel.matches(':popover-open') && !elsewhere && !trigger.matches(':disabled, [aria-disabled="true"]')) {
            openedByHover = true;
            panel.showPopover();
        }
    };
    const hide = () => {
        cancel();
        if (openedByHover && panel.matches(':popover-open')) {
            panel.hidePopover();
        }
    };
    // A finger can't hover: held on the trigger, it would open the panel, and lifting it would close the panel again.
    // Its tap is a click, which opens the panel to stay.
    const showSoon = event => {
        if (event?.pointerType !== 'touch') {
            cancel();
            timer = setTimeout(show, showDelay);
        }
    };
    const hideSoon = () => {
        cancel();
        timer = setTimeout(hide, hideDelay);
        panel.dataset.hiding = '';
    };
    const stayOpen = cancel;

    trigger?.setAttribute('aria-expanded', String(panel.matches(':popover-open')));
    panel.addEventListener('beforetoggle', onBeforeToggle);
    panel.addEventListener('toggle', onToggle);
    panel.addEventListener('focusin', onPanelFocusIn);
    root.addEventListener('focusout', onFocusOut);
    // The panel sits inside the root, so moving the pointer onto it keeps the popover open.
    if (hover) {
        trigger.addEventListener('click', onTriggerClick);
        trigger.addEventListener('pointerenter', showSoon);
        root.addEventListener('pointerleave', hideSoon);
        panel.addEventListener('pointerenter', stayOpen);
    }

    // A pointer already on the trigger when this script attaches, such as the one whose arrival set it up, counts as
    // a hover too. A phone's browser can say the same of a finger held there.
    if (hover && trigger.matches(':hover') && viewOf(trigger).matchMedia('(hover: hover)').matches) {
        showSoon();
    }

    // A panel clicked open before this script attached missed its toggles, so they are replayed.
    if (panel.matches(':popover-open')) {
        onBeforeToggle({ newState: 'open' });
        onToggle({ newState: 'open' });
    }

    // Tests wait for this before using the keyboard, which needs the handlers above.
    marked.dataset.ready = '';
    return keepHandle(root, {
        setOpen(open) {
            toggles.setByServer(open);
            openedByHover = false;
            if (open && !panel.matches(':popover-open')) {
                panel.showPopover();
            } else if (!open && panel.matches(':popover-open')) {
                panel.hidePopover();
            }
        },
        // An open panel moves to the new anchor at once.
        setAnchor(newAnchor) {
            anchor = newAnchor;
            if (position) {
                position.dispose();
                position = place();
            }
        },
        dispose() {
            // Cleared so tests can wait for a script attached in its place to mark it ready again.
            delete marked.dataset.ready;
            cancel();
            arrivals.disconnect();
            position?.dispose();
            panel.removeEventListener('beforetoggle', onBeforeToggle);
            panel.removeEventListener('toggle', onToggle);
            panel.removeEventListener('focusin', onPanelFocusIn);
            tab.dispose();
            root.removeEventListener('focusout', onFocusOut);
            trigger?.removeEventListener('click', onTriggerClick);
            trigger?.removeEventListener('pointerenter', showSoon);
            root.removeEventListener('pointerleave', hideSoon);
            panel.removeEventListener('pointerenter', stayOpen);
        },
    });
}
