import { createAnchoredPosition } from './anchored-position.js';
import { browserToday, createRangePreview, dayTarget, toDate, toIso } from './date-grid.js';
import { callDotNet } from './dotnet-call.js';
import { focusWentElsewhere, holdFocus } from './focus-scope.js';
import { ignoreHeldKey } from './held-key.js';
import { keepHandle } from './handles.js';

// The calendar's focus moves here among the days on show; the server is told, and shows another month when needed.
export function createDateRangePicker(panel, events) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!panel) {
        return null;
    }

    const control = panel.closest('[data-part="control"]');
    const trigger = control.querySelector(`[aria-controls="${panel.id}"]`);
    let position = null;
    // Set while focus goes back to the calendar button as the calendar closes, which isn't a Tab out of the calendar.
    let givingFocusBack = false;
    // The replay at attach and a toggle still queued from before it can both report one opening.
    let opened = false;
    // Whether the server last knew the calendar as open, from its own setOpen or from a toggle reported to it.
    let reported = false;
    // Set from a press on the calendar button until the calendar next opens or closes.
    let pressedTrigger = false;
    // The day focus last moved to; keys start here, since a render can reuse the focused button for another day.
    let intended = null;
    let standingIn = false;
    // What had focus as the calendar opened, set while its days, which are drawn as its button is first used, are still
    // on their way.
    let openedFrom = null;
    const preview = createRangePreview(panel);

    const day = iso => panel.querySelector(`[data-part="day"][data-date="${iso}"]`);
    const focusDay = button => {
        panel.querySelectorAll('[data-part="day"][tabindex="0"]').forEach(other => { other.tabIndex = -1; });
        button.tabIndex = 0;
        button.focus();
    };
    const currentDay = () => panel.querySelector('[data-part="day"][tabindex="0"]');
    const rtl = () => getComputedStyle(panel).direction === 'rtl';

    // Focus inside the calendar goes back to its button before the calendar hides: the browser would return it to
    // what had it at opening, and WebKit on Linux rings that even after a click. Focus that has left the calendar
    // stays put.
    const onBeforeToggle = event => {
        if (event.newState === 'closed' && panel.contains(panel.ownerDocument.activeElement)) {
            givingFocusBack = true;
            ignoreHeldKey(panel.ownerDocument);
            trigger.focus();
            givingFocusBack = false;
        }
    };
    const onToggle = event => {
        const open = event.newState === 'open';
        // The server hears the calendar whenever it differs from what the server last knew: if code opens it and it
        // closes before the toggle event runs, the browser fires one toggle that stays closed.
        if (open !== reported) {
            reported = open;
            callDotNet(events, 'OnToggle', open);
        }

        // A calendar that closed and opened again before the browser reported either gets one toggle, from open to
        // open. It is still placed, and takes focus as any opening does.
        const reopened = open && event.oldState === 'open' && opened;
        if (open === opened && !reopened) {
            return;
        }

        opened = open;
        pressedTrigger = false;
        trigger.setAttribute('aria-expanded', String(open));
        if (open) {
            position ??= createAnchoredPosition(panel, control, { side: 'Bottom', align: 'Start', offset: 4 });
            ignoreHeldKey(panel.ownerDocument);
            if (currentDay()) {
                currentDay().focus();
            } else {
                openedFrom = holdFocus(trigger);
            }
        } else {
            openedFrom = null;
            position?.dispose();
            position = null;
            intended = null;
            preview.drop();
        }
    };
    const onKeyDown = event => {
        const button = event.target.closest('[data-part="day"]');
        if (!button || event.altKey || event.ctrlKey || event.metaKey) {
            return;
        }

        // Held, Enter would go on to pick the same day as the range's end.
        if (event.key === 'Enter') {
            ignoreHeldKey(panel.ownerDocument);
        }

        // The button's own click would pick the day it now shows, so the server is told the day the keys moved to.
        if ((event.key === 'Enter' || event.key === ' ') && intended && intended !== button.dataset.date) {
            event.preventDefault();
            callDotNet(events, 'OnPick', intended);
            return;
        }

        // Left and right follow the reading direction, so in right-to-left text left is the next day.
        const key = rtl() && event.key.startsWith('Arrow')
            ? { ArrowLeft: 'ArrowRight', ArrowRight: 'ArrowLeft' }[event.key] ?? event.key
            : event.key;
        // The first day of the week is read now, since the app can change it after the panel attaches.
        const next = dayTarget(key, event.shiftKey, toDate(intended ?? button.dataset.date),
            Number(panel.dataset.firstDay));
        // A date can't have a year before 1 or after 9999.
        if (!next || next.getUTCFullYear() < 1 || next.getUTCFullYear() > 9999) {
            return;
        }

        event.preventDefault();
        const iso = toIso(next);
        intended = iso;
        const shown = day(iso);
        if (shown) {
            focusDay(shown);
        }

        callDotNet(events, 'OnShowDate', iso);
    };
    // Tabbing out of the calendar closes it, so it doesn't cover what focus moves to (WCAG 2.4.11). A press on the
    // calendar button doesn't close it here, since the button's click would then open it again.
    const onFocusOut = event => {
        if (event.relatedTarget && !panel.contains(event.relatedTarget) && !pressedTrigger && !givingFocusBack
            && panel.matches(':popover-open')) {
            panel.hidePopover();
        }
    };
    // So does tabbing on from the button before the calendar has taken focus. A press on the button in Safari moves
    // focus to an element around it, and its click closes the calendar.
    const onTriggerFocusOut = event => {
        if (event.relatedTarget && !panel.contains(event.relatedTarget) && !event.relatedTarget.contains(trigger)
            && panel.matches(':popover-open')) {
            panel.hidePopover();
        }
    };
    // A render can remove or reuse the focused button, or set the range's start, so focus and the preview are fixed.
    const renders = new MutationObserver(() => {
        if (openedFrom && currentDay()) {
            if (focusWentElsewhere(panel, openedFrom)) {
                panel.hidePopover();
            } else {
                currentDay().focus();
            }

            openedFrom = null;
        }

        const page = panel.ownerDocument;
        const focused = page.activeElement;
        const shown = intended && day(intended);
        const onADay = panel.contains(focused) && focused.matches('[data-part="day"]');
        const lost = intended && focused === page.body && panel.matches(':popover-open');
        if (shown && shown !== focused && (onADay || lost)) {
            focusDay(shown);
        } else if (!shown && lost) {
            // Until the day's month shows, another day holds focus so the keys still reach the calendar.
            standingIn = true;
            currentDay()?.focus();
            standingIn = false;
        }

        preview.refresh();
    });
    renders.observe(panel, { subtree: true, childList: true, attributes: true,
        attributeFilter: ['data-date', 'data-anchor'] });

    const onPreviewMove = event => preview.to(event.target.closest('[data-part="day"]'));
    const onFocusIn = event => {
        if (standingIn) {
            return;
        }

        const focused = event.target.closest('[data-part="day"]');
        intended = focused?.dataset.date ?? intended;
        preview.to(focused);
    };
    // Safari doesn't focus a clicked button, so a click notes the picked day, or that focus left the days.
    const onClick = event => {
        if (event.target.closest('button')) {
            intended = event.target.closest('[data-part="day"]')?.dataset.date ?? null;
        }
    };
    // A press on a blank part of the calendar leaves focus where it is, so the keys go on working.
    const onPointerDown = event => {
        if (!event.target.closest('button')) {
            event.preventDefault();
        }
    };
    const onTriggerPointerDown = () => {
        pressedTrigger = true;
    };

    panel.addEventListener('beforetoggle', onBeforeToggle);
    panel.addEventListener('toggle', onToggle);
    panel.addEventListener('keydown', onKeyDown);
    panel.addEventListener('focusout', onFocusOut);
    panel.addEventListener('pointerover', onPreviewMove);
    panel.addEventListener('focusin', onFocusIn);
    panel.addEventListener('click', onClick);
    panel.addEventListener('pointercancel', preview.drop);
    panel.addEventListener('pointerdown', onPointerDown);
    trigger.addEventListener('pointerdown', onTriggerPointerDown);
    trigger.addEventListener('focusout', onTriggerFocusOut);
    // A calendar clicked open before this script attached missed its toggle, so it is replayed.
    if (panel.matches(':popover-open')) {
        onToggle({ newState: 'open' });
    }

    return keepHandle(panel, {
        today: browserToday,
        // Opens or closes the calendar for the parent's Open.
        setOpen(open) {
            reported = open;
            if (open !== panel.matches(':popover-open')) {
                panel.togglePopover(open);
            }
        },
        // Focuses the calendar's day in the tab order, once the days show again in place of a year's months.
        focusCurrent() {
            ignoreHeldKey(panel.ownerDocument);
            currentDay()?.focus();
        },
        dispose() {
            position?.dispose();
            renders.disconnect();
            panel.removeEventListener('beforetoggle', onBeforeToggle);
            panel.removeEventListener('toggle', onToggle);
            panel.removeEventListener('keydown', onKeyDown);
            panel.removeEventListener('focusout', onFocusOut);
            panel.removeEventListener('pointerover', onPreviewMove);
            panel.removeEventListener('focusin', onFocusIn);
            panel.removeEventListener('click', onClick);
            panel.removeEventListener('pointercancel', preview.drop);
            panel.removeEventListener('pointerdown', onPointerDown);
            trigger.removeEventListener('pointerdown', onTriggerPointerDown);
            trigger.removeEventListener('focusout', onTriggerFocusOut);
        },
    });
}
