import { createAnchoredPosition } from '../Trailblazor.Primitives/anchored-position.js';
import { firstTabbable, markedTarget } from '../Trailblazor.Primitives/focus-scope.js';
import { callDotNet } from '../Trailblazor.Primitives/dotnet-call.js';
import { viewOf } from '../Trailblazor.Primitives/pages.js';

const showDelay = 300;
// The pointer crosses the gap between the trigger and the panel; this keeps the panel open on the way (WCAG 1.4.13).
const hideDelay = 300;

// Opening, closing and focus stay in the browser; only a bound Open or a TelemetryName reaches the server. A panel that
// doesn't take focus as it opens, such as a nav menu group's links, leaves it on the trigger.
export function createPopover(root, panel, options, hover, dotNetReference, takesFocus = true) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!root || !panel) {
        return null;
    }

    const trigger = root.querySelector(`[aria-controls="${panel.id}"]`);
    if (!trigger) {
        throw new Error('A custom TbPopover trigger needs context.Attributes on its button.');
    }

    let position = null;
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
    // Whether the server last knew the panel as open, from its own setOpen or from a toggle reported to it.
    let reported = false;

    // A part marked data-tb-popover-focus, such as a date picker's calendar grid, takes focus instead of the first
    // tabbable control. It isn't autofocus, which a dialog or focus scope around a closed popover would look for.
    const focusMark = () => panel.querySelector('[data-tb-popover-focus]');
    const takeFocus = () => ((focusMark() && markedTarget(focusMark())) ?? firstTabbable(panel) ?? panel).focus();
    const onBeforeToggle = event => {
        // Not on toggle, which runs a task later: a hover timer firing in between would reopen what Escape closed.
        cancel();
        if (event.newState === 'closed') {
            // Focus inside the panel goes back to the trigger before the panel hides: the browser would return it to
            // what had it at opening, which after a hover isn't the trigger, and WebKit on Linux rings that even after
            // a click. Focus that has left the panel stays put.
            if (panel.contains(panel.ownerDocument.activeElement)) {
                trigger.focus();
            }

            return;
        }

        // toggle fires a task later, possibly after a paint, so the panel is placed in the next frame.
        viewOf(panel).requestAnimationFrame(() => {
            if (panel.matches(':popover-open') && !position) {
                position = createAnchoredPosition(panel, trigger, options);
            }
        });
    };
    const onToggle = event => {
        const open = event.newState === 'open';
        // The server hears the panel whenever it differs from what the server last knew: if code opens the panel and
        // it closes before the toggle event runs, the browser fires one toggle that stays closed.
        if (open !== reported) {
            reported = open;
            if (dotNetReference) {
                callDotNet(dotNetReference, 'OnToggle', open);
            }
        }

        // A panel that closed and opened again before the browser reported either gets one toggle, from open to open,
        // and takes focus as any opening does.
        const reopened = open && event.oldState === 'open' && shown;
        if (open === shown && !reopened) {
            return;
        }

        shown = open;
        trigger.setAttribute('aria-expanded', String(open));
        if (open) {
            if (!openedByHover && takesFocus) {
                takeFocus();
            }
        } else {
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
    const onPanelFocusIn = () => {
        openedByHover = false;
    };
    // Tabbing out of the panel closes it, so it doesn't cover what focus moves to (WCAG 2.4.11). Tab past the page's
    // last control sends focus to the browser with no related target, as leaving the window does, so a missing target
    // counts only in the Tab's own task, where focus moves: a control can keep the Tab for itself and lose focus later.
    let tabbing = false;
    const onKeyDown = event => {
        tabbing = event.key === 'Tab';
        setTimeout(() => tabbing = false);
    };
    const onFocusOut = event => {
        const left = event.relatedTarget ? !root.contains(event.relatedTarget) : tabbing;
        if (left && panel.matches(':popover-open')) {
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
    const showSoon = () => {
        cancel();
        timer = setTimeout(show, showDelay);
    };
    const hideSoon = () => {
        cancel();
        timer = setTimeout(hide, hideDelay);
        panel.dataset.hiding = '';
    };
    const stayOpen = cancel;

    trigger.setAttribute('aria-expanded', String(panel.matches(':popover-open')));
    panel.addEventListener('beforetoggle', onBeforeToggle);
    panel.addEventListener('toggle', onToggle);
    panel.addEventListener('focusin', onPanelFocusIn);
    root.addEventListener('keydown', onKeyDown);
    root.addEventListener('focusout', onFocusOut);
    // The panel sits inside the root, so moving the pointer onto it keeps the popover open.
    if (hover) {
        trigger.addEventListener('click', onTriggerClick);
        trigger.addEventListener('pointerenter', showSoon);
        root.addEventListener('pointerleave', hideSoon);
        panel.addEventListener('pointerenter', stayOpen);
    }

    // A pointer already on the trigger when this script attaches, such as the one whose arrival set it up, counts as
    // a hover too.
    if (hover && trigger.matches(':hover')) {
        showSoon();
    }

    // A panel clicked open before this script attached missed its toggles, so they are replayed.
    if (panel.matches(':popover-open')) {
        onBeforeToggle({ newState: 'open' });
        onToggle({ newState: 'open' });
    }

    // Tests wait for this before using the keyboard, which needs the handlers above.
    trigger.dataset.ready = '';
    return {
        setOpen(open) {
            reported = open;
            openedByHover = false;
            if (open && !panel.matches(':popover-open')) {
                panel.showPopover();
            } else if (!open && panel.matches(':popover-open')) {
                panel.hidePopover();
            }
        },
        dispose() {
            // Cleared so tests can wait for a script attached in its place to mark it ready again.
            delete trigger.dataset.ready;
            cancel();
            position?.dispose();
            panel.removeEventListener('beforetoggle', onBeforeToggle);
            panel.removeEventListener('toggle', onToggle);
            panel.removeEventListener('focusin', onPanelFocusIn);
            root.removeEventListener('keydown', onKeyDown);
            root.removeEventListener('focusout', onFocusOut);
            trigger.removeEventListener('click', onTriggerClick);
            trigger.removeEventListener('pointerenter', showSoon);
            root.removeEventListener('pointerleave', hideSoon);
            panel.removeEventListener('pointerenter', stayOpen);
        },
    };
}
