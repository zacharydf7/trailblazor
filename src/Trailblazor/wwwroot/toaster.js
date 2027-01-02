import { callDotNet } from './dotnet-call.js';
import { putIn, screenHolder } from './full-screen.js';
import { currentPage, onPagesChange } from './pages.js';
import { keepHandle } from './handles.js';
import { pressForSwipe, watchDragOut } from './swipe.js';

// Toasts never take focus themselves, so F8 brings focus to the newest one and Escape sends it back.
export function attachToaster(toaster, events) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!toaster) {
        return null;
    }

    let returnFocus = null;
    let focused = null;

    // The newest toast has the highest order, whichever position's list it is in. One fading out after it closed can't
    // take focus.
    const newestButton = () => [...toaster.querySelectorAll('[data-part="toast"]:not([data-leaving])')]
        .sort((first, second) => second.dataset.order - first.dataset.order)[0]?.querySelector('button');

    const onKeyDown = event => {
        if (event.key === 'F8' && !event.altKey && !event.ctrlKey && !event.metaKey && !event.shiftKey) {
            const button = newestButton();
            const from = toaster.ownerDocument.activeElement;
            button?.focus();
            // A modal dialog makes the toaster inert, and then focus stays where it was.
            if (button && toaster.ownerDocument.activeElement === button) {
                event.preventDefault();
                if (!toaster.contains(from)) {
                    returnFocus = from;
                }
            }
        } else if (event.key === 'Escape' && toaster.contains(toaster.ownerDocument.activeElement)) {
            // Reached by Tab or a click instead of F8, a toast inside a dialog hands focus to the dialog.
            const back = returnFocus?.isConnected ? returnFocus : toaster.closest('dialog');
            if (back) {
                event.preventDefault();
                back.focus();
            }
        }
    };
    // Only keyboard focus is handed on when its toast closes; a click on the close button leaves focus alone.
    const onFocusIn = event => {
        focused = event.target.matches(':focus-visible') ? event.target : null;
        focusOn = true;
        updatePause();
    };
    const onFocusOut = event => {
        if (event.relatedTarget && !toaster.contains(event.relatedTarget)) {
            focused = null;
        }

        if (!toaster.contains(event.relatedTarget)) {
            focusOn = false;
            updatePause();
        }
    };

    // The pointer or focus anywhere on the stack, or the page being hidden, pauses every toast, so none moves from
    // under the pointer, none runs out while a keyboard user reads the others (WCAG 2.2.1) and none runs out unseen. A
    // lifted finger fires pointerleave, while a tap's emulated mouse events send no mouseleave until the next tap
    // elsewhere.
    let pointerOn = false;
    let focusOn = false;
    let paused = false;
    const updatePause = () => {
        if ((pointerOn || focusOn || toaster.ownerDocument.hidden) !== paused) {
            paused = !paused;
            callDotNet(events, 'OnPause', paused);
        }
    };
    const onPointerEnter = () => {
        pointerOn = true;
        updatePause();
    };
    const onPointerLeave = () => {
        pointerOn = false;
        updatePause();
    };

    // Whether a finger on this part of a toast's content works the content: a field, or a drag surface such as a
    // slider's track, which says so with a touch-action of its own.
    const takesDrags = (target, toast) => {
        for (let element = target; element !== toast; element = element.parentElement) {
            if (element.matches('input, textarea') || getComputedStyle(element).touchAction !== 'auto') {
                return true;
            }
        }

        return false;
    };

    // A finger sliding a toast sideways takes it along, and letting go past a third of its width, or with a flick,
    // presses its close button. A pen doesn't swipe, since its lift would click the button it went down on.
    const onPointerDown = event => {
        const toast = event.target.closest('[data-part="toast"]');
        if (event.pointerType !== 'touch' || !event.isPrimary || !toast || takesDrags(event.target, toast)) {
            return;
        }

        let out = '';
        watchDragOut(event, toast, 'sides', x => {
            out = x < 0 ? `min(-100%, ${x}px)` : `max(100%, ${x}px)`;
            toast.dataset.swiping = '';
            toast.style.setProperty('--_tb-toast-swipe', `${x}px`);
        }, away => {
            delete toast.dataset.swiping;
            if (away) {
                toast.style.setProperty('--_tb-toast-out', out);
                pressForSwipe(toast.querySelector(':scope > [data-part="close"]'));
            } else {
                toast.style.removeProperty('--_tb-toast-swipe');
            }
        });
    };

    document.addEventListener('keydown', onKeyDown);
    toaster.addEventListener('pointerdown', onPointerDown);
    toaster.addEventListener('focusin', onFocusIn);
    toaster.addEventListener('focusout', onFocusOut);
    toaster.addEventListener('pointerenter', onPointerEnter);
    toaster.addEventListener('pointerleave', onPointerLeave);
    document.addEventListener('visibilitychange', updatePause);
    updatePause();

    const show = () => {
        // It's off the page between the removal of an element that filled the screen and the event that says so.
        if (toaster.isConnected && toaster.querySelector('[data-part="toast"]') && !toaster.matches(':popover-open')) {
            toaster.showPopover();
        }
    };
    // The app's toaster follows the user into a dock panel's window and back, while a modal dialog's stays in its
    // dialog. Both go inside an element that fills the screen.
    const home = document.createComment('');
    const inDialog = toaster.closest('dialog') !== null;
    const follow = () => {
        const page = inDialog ? toaster.ownerDocument : currentPage();
        // What a toast holds can fill the screen itself.
        if (toaster.contains(page.fullscreenElement)) {
            return;
        }

        const rest = inDialog || page === document ? null : page.body;
        const holder = screenHolder(page, rest ?? (home.isConnected ? home : toaster)) ?? rest;
        if (holder ? toaster.parentNode === holder : !home.isConnected) {
            return;
        }

        // A move may fire no focusout or pointerleave, so forget the focus and pointer noted here.
        const active = toaster.ownerDocument.activeElement;
        const held = toaster.contains(active) ? active : null;
        const sameWindow = page === toaster.ownerDocument;
        held?.blur();
        pointerOn = false;
        focusOn = false;
        returnFocus = sameWindow ? returnFocus : null;
        focused = null;
        putIn(holder, toaster, home);
        // A popover closes as it leaves its place, and whether its page is hidden can differ too.
        show();
        if (sameWindow) {
            held?.focus();
        }

        updatePause();
    };
    const unfollow = onPagesChange(follow);
    document.addEventListener('fullscreenchange', follow);
    // Marks that F8 and the pause on hover or focus work, which tests wait for.
    toaster.dataset.ready = '';

    return keepHandle(toaster, {
        // Runs after a render with toasts, and after the last one goes: shows or hides the toaster and keeps focus when
        // the toast holding it closes.
        sync() {
            // A closing toast stays inert while it fades, so focus inside it is as lost as in a removed one.
            const active = toaster.ownerDocument.activeElement;
            if (focused && (!focused.isConnected || focused.closest('[data-leaving]'))
                && (!active || active === toaster.ownerDocument.body || active.closest('[data-leaving]'))) {
                const next = newestButton() ?? (returnFocus?.isConnected ? returnFocus : null);
                focused = null;
                next?.focus();
            }

            const open = toaster.matches(':popover-open');
            if (!toaster.querySelector('[data-part="toast"]')) {
                if (open) {
                    toaster.hidePopover();
                }

                return;
            }

            // Showing it again moves it above a non-modal dialog opened since; a toaster holding focus stays put.
            const page = toaster.ownerDocument;
            if (open && page.querySelector('dialog[open]') && !toaster.contains(page.activeElement)) {
                toaster.hidePopover();
            }

            show();
        },
        dispose() {
            document.removeEventListener('keydown', onKeyDown);
            toaster.removeEventListener('pointerdown', onPointerDown);
            toaster.removeEventListener('focusin', onFocusIn);
            toaster.removeEventListener('focusout', onFocusOut);
            toaster.removeEventListener('pointerenter', onPointerEnter);
            toaster.removeEventListener('pointerleave', onPointerLeave);
            document.removeEventListener('visibilitychange', updatePause);
            document.removeEventListener('fullscreenchange', follow);
            unfollow();
            home.remove();
            if (toaster.matches(':popover-open')) {
                toaster.hidePopover();
            }
        },
    });
}
