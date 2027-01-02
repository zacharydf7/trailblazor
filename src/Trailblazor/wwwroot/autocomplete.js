import { createAnchoredPosition } from './anchored-position.js';
import { discard, flush } from './debounced-input.js';
import { isComposing } from './composing.js';
import { callDotNet } from './dotnet-call.js';
import { ignoreHeldKey } from './held-key.js';
import { pointerMoved } from './resting-pointer.js';
import { firstTabbable } from './focus-scope.js';
import { viewOf } from './pages.js';
import { movableOptions } from './option-reasons.js';
import { keepHandle } from './handles.js';

// The list opens as the user types and the server fills it; the keys move an active option in the browser, and
// choosing clicks it, which reaches the server. Focus stays in the input, unless Tab takes it to a control in the
// app's header or footer.
export function createAutocomplete(input, listbox, events) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!input || !listbox) {
        return null;
    }

    const control = input.closest('[data-part="control"]') ?? input.parentElement;
    const view = viewOf(input);
    // The list is the popup, or the popup holds the app's header and footer above and below it.
    const popup = listbox.closest('[popover]');
    let position = null;
    let active = null;
    let pressedOutside = false;
    // Moving into the header or footer isn't leaving the field, so the change it would bring waits until focus leaves
    // the field, which then settles the typed text.
    let entering = false;
    let unsettled = false;

    const isOpen = () => popup.matches(':popover-open');
    const extras = '[data-part="header"], [data-part="footer"]';
    // The first control in the header or footer, which Tab moves to from the input.
    const extraStop = () => [...popup.querySelectorAll(extras)].map(firstTabbable).find(Boolean);
    const inExtraTextBox = target =>
        target.closest(extras)?.contains(target.closest('input, textarea, select, [contenteditable]')) ?? false;
    const choosable = '[role="option"]:not([aria-disabled="true"])';

    const setActive = option => {
        active?.removeAttribute('data-active');
        active = option ?? null;
        if (active) {
            active.setAttribute('data-active', '');
            input.setAttribute('aria-activedescendant', active.id);
            active.scrollIntoView({ block: 'nearest' });
        } else {
            input.removeAttribute('aria-activedescendant');
        }
    };
    // Each open and close is counted in data-open-sent as it's reported, so a test can wait until the server has
    // answered all of them.
    const report = opened => {
        listbox.dataset.openSent = String(Number(listbox.dataset.openSent ?? 0) + 1);
        callDotNet(events, 'OnToggle', opened);
    };
    // Typing searches by itself, so only an open from the keys asks the server to browse.
    const open = browse => {
        if (input.disabled || input.readOnly || isOpen()) {
            return;
        }

        popup.showPopover();
        document.addEventListener('pointerdown', onDocumentPointerDown, true);
        document.addEventListener('pointercancel', onDocumentPointerCancel, true);
        document.addEventListener('contextmenu', onDocumentPointerCancel, true);
        document.addEventListener('click', onDocumentClick, true);
        document.addEventListener('keydown', onDocumentKeyDown, true);
        position = createAnchoredPosition(popup, control, { side: 'Bottom', align: 'Start', offset: 4 });
        input.setAttribute('aria-expanded', 'true');
        report(true);
        if (browse) {
            callDotNet(events, 'OnBrowse');
        }
    };
    // Text still waiting out the delay is sent first, so the server handles Enter or Escape against the latest text,
    // and no input sent later reopens the list.
    const close = () => {
        flush(input);
        if (!isOpen()) {
            return;
        }

        if (popup.contains(input.ownerDocument.activeElement)) {
            input.focus();
        }

        popup.hidePopover();
        stopListening();
        position?.dispose();
        position = null;
        setActive(null);
        input.setAttribute('aria-expanded', 'false');
        report(false);
    };
    const move = step => {
        const list = movableOptions(listbox);
        if (list.length === 0) {
            return;
        }

        const index = list.indexOf(active);
        // With none active, the keys start from an option marked data-start, such as a time picker's chosen time.
        const start = list.find(option => option.hasAttribute('data-start'));
        setActive(index < 0 ? start ?? (step > 0 ? list[0] : list.at(-1))
            : list[(index + step + list.length) % list.length]);
    };

    const onInput = () => {
        setActive(null);
        // A browser that fills in a whole form sends input to fields without focus, whose lists stay closed.
        if (input.ownerDocument.activeElement === input) {
            open(false);
        }
    };
    const onKeyDown = event => {
        // The list can still hold results from before the field turned read-only, and the keys must not reach them.
        if (input.readOnly || isComposing(event)) {
            return;
        }

        switch (event.key) {
            case 'ArrowDown':
                if (!isOpen()) {
                    open(true);
                    if (event.altKey) {
                        break;
                    }
                }

                move(1);
                break;
            case 'ArrowUp':
                if (!isOpen()) {
                    open(true);
                }

                move(-1);
                break;
            case 'Enter':
                // With no option active, Enter closes the list, and the browser's change event settles what was typed.
                // Text whose change was held back during a visit to the header or footer gets no change from the
                // browser, so it's settled a task later.
                if (!active) {
                    close();
                    setTimeout(settle);
                    return;
                }

                // Enter's repeats would submit the form once the list closes.
                ignoreHeldKey(input.ownerDocument);
                active.click();
                break;
            case 'Tab': {
                // A control in the header or footer is the next stop, and the list stays open while focus is there.
                const stop = isOpen() && !event.shiftKey ? extraStop() : null;
                if (!stop) {
                    return;
                }

                entering = true;
                stop.focus();
                entering = false;
                break;
            }
            default:
                return;
        }

        event.preventDefault();
    };
    // Focus may never have reached the field when code opens the list, so closing can't rely on the field's events.
    // Judge a click by where its press began: a drag out of the field fires the click on an ancestor of the field. Only a
    // primary press on something enabled ends in a click.
    const onDocumentPointerDown = event => {
        pressedOutside = event.button === 0 && !control.contains(event.target) && !event.target.closest(':disabled');
    };
    // A press that turns into a scroll, a drag and drop or a context menu (which Ctrl+click opens on a Mac) never clicks,
    // so the list closes here if focus has left the field.
    const onDocumentPointerCancel = () => {
        if (pressedOutside) {
            pressedOutside = false;
            if (!control.contains(control.ownerDocument.activeElement)) {
                close();
            }
        }
    };
    // Waits for the click's own handlers, so a button that toggles the list doesn't see it closed and reopen it.
    const onDocumentClick = () => {
        if (pressedOutside) {
            setTimeout(close);
        }
    };
    // Added only while the list is open, so Escape on a closed list reaches what surrounds it, such as a dialog.
    const onDocumentKeyDown = event => {
        if (event.key === 'Escape' && !isComposing(event)) {
            event.preventDefault();
            close();
        }
    };
    const stopListening = () => {
        document.removeEventListener('pointerdown', onDocumentPointerDown, true);
        document.removeEventListener('pointercancel', onDocumentPointerCancel, true);
        document.removeEventListener('contextmenu', onDocumentPointerCancel, true);
        document.removeEventListener('click', onDocumentClick, true);
        pressedOutside = false;
        document.removeEventListener('keydown', onDocumentKeyDown, true);
    };
    // A click on the clear button is remembered: Safari doesn't focus a pressed button, so focus drops to the page and
    // the clear's refocus would look as if it came from outside.
    let clearing = false;
    const onControlClick = event => {
        clearing = event.target.closest('[data-part="clear"]') !== null;
    };
    // With OpenOnFocus, focus coming into the input from outside the field opens and browses the list as the arrow keys
    // do; focus back from within the field, such as from the list or the clear button, doesn't.
    const onFocusIn = event => {
        const fromClear = clearing;
        clearing = false;
        if (input.hasAttribute('data-open-on-focus') && !fromClear && !control.contains(event.relatedTarget)) {
            open(true);
        }
    };
    const onFocusOut = event => {
        if (!popup.contains(event.relatedTarget)) {
            leave(event.relatedTarget);
        }
    };
    const onPopupFocusOut = event => {
        if (event.relatedTarget !== input && !popup.contains(event.relatedTarget)) {
            leave(event.relatedTarget);
        }
    };
    const settle = () => {
        if (unsettled) {
            unsettled = false;
            input.dispatchEvent(new Event('change', { bubbles: true }));
        }
    };
    // A primary press elsewhere is left to onDocumentClick, so a button that toggles the list doesn't reopen it.
    const leave = to => {
        if (!control.contains(to)) {
            settle();
        }

        if (!pressedOutside) {
            close();
        }
    };
    // Blazor hears change on the document as it passes down, so stopping it at the window keeps it from the server.
    const onChange = event => {
        if (event.target !== input) {
            return;
        }

        unsettled = entering;
        if (entering) {
            event.stopPropagation();
        }
    };
    // Pressing an option, the header or the footer would take focus from the input, which closes the list before the
    // click arrives. A text box in the header or footer takes focus, and the change that brings is held back as on Tab.
    const onPopupPointerDown = event => {
        if (!inExtraTextBox(event.target)) {
            event.preventDefault();
            return;
        }

        entering = true;
        setTimeout(() => {
            entering = false;
        });
    };
    // A choice replaces the typed text, so text still waiting is dropped rather than searched and reported first. The
    // option for the typed text takes the text it names, which the input then shows again.
    const onListboxClick = event => {
        const option = event.target.closest(choosable);
        if (option) {
            if (option.dataset.part === 'use') {
                input.value = option.dataset.text;
            }

            discard(input);
            close();
        }
    };
    const onListboxPointerMove = event => {
        const option = event.target.closest(choosable);
        if (option && option !== active && pointerMoved(event)) {
            setActive(option);
        }
    };
    // An active option the server took away, as a new search ran, is no longer active.
    const observer = new MutationObserver(() => {
        if (active && !listbox.contains(active)) {
            setActive(null);
        }
    });

    observer.observe(listbox, { childList: true, subtree: true });
    input.addEventListener('input', onInput);
    input.addEventListener('keydown', onKeyDown);
    input.addEventListener('focusin', onFocusIn);
    input.addEventListener('focusout', onFocusOut);
    view.addEventListener('change', onChange, { capture: true });
    control.addEventListener('click', onControlClick);
    popup.addEventListener('pointerdown', onPopupPointerDown);
    popup.addEventListener('focusout', onPopupFocusOut);
    listbox.addEventListener('click', onListboxClick);
    listbox.addEventListener('pointermove', onListboxPointerMove);
    // Marks that the keys work, which tests wait for.
    input.dataset.ready = '';

    return keepHandle(input, {
        // Returns whether the list ended up open, since a disabled or read-only field won't open.
        setOpen(value) {
            if (value) {
                open(false);
            } else {
                close();
            }

            return isOpen();
        },
        dispose() {
            close();
            stopListening();
            observer.disconnect();
            input.removeEventListener('input', onInput);
            input.removeEventListener('keydown', onKeyDown);
            input.removeEventListener('focusin', onFocusIn);
            input.removeEventListener('focusout', onFocusOut);
            view.removeEventListener('change', onChange, { capture: true });
            control.removeEventListener('click', onControlClick);
            popup.removeEventListener('pointerdown', onPopupPointerDown);
            popup.removeEventListener('focusout', onPopupFocusOut);
            listbox.removeEventListener('click', onListboxClick);
            listbox.removeEventListener('pointermove', onListboxPointerMove);
        },
    });
}
