import { focusForLastInput, focusIsAround, focusOrigin, userActions } from './pointer-origin.js';
import { keepHandle } from './handles.js';
import { viewOf } from './pages.js';

const players = 'audio[controls], video[controls]';
const summary = 'details > summary:first-of-type';
const focusableSelector = 'a[href], area[href], button, input:not([type="hidden"]), select, textarea, iframe, '
    + `${players}, ${summary}, [contenteditable]:not([contenteditable="false"]), [tabindex]`;

// Tab reaches these, but without a tabindex attribute an editable region's tabIndex reads -1, and in WebKit so do a
// player's and a summary's. Only the outermost editable element is a stop: the browser can't focus one inside it.
function isStopWithoutTabIndex(element) {
    return !element.hasAttribute('tabindex') && (element.matches(players) || element.matches(summary)
        || element.isContentEditable && !element.parentElement?.isContentEditable);
}

// How long focus given back is watched, in case the app removes or frees the element it went to.
const focusWatchLimit = 10000;

// Only the scope that started trapping last traps; the ones below it resume when it stops trapping or is disposed.
const trappedScopes = [];

export function createFocusScope(container, options) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!container) {
        return null;
    }

    // Safari leaves focus on the page when a button opens the scope, so the button pressed is where focus goes back.
    let previouslyFocused = focusOrigin(container.ownerDocument);
    // What had the focus as the newest hold on this scope started, and whether that was inside the scope.
    let heldFrom = previouslyFocused;
    let heldInside = container.contains(heldFrom);
    let lastFocusedInside = null;
    // A temporary stop beside a player whose own controls took the Tab; reaching it wraps to the scope's other end.
    let guard = null;
    let guardWrapsForward = true;
    const scope = { dispose, focusMarkedIfUnmoved, setTrapped, noteFocus, holdEnded, container };
    // Asked for each time: the container can move to another window, which has a focused element of its own.
    // Focus inside a web component is on the control in its shadow root.
    const focusedNow = () => {
        let focused = container.ownerDocument.activeElement;
        while (focused?.shadowRoot?.activeElement) {
            focused = focused.shadowRoot.activeElement;
        }
        return focused;
    };

    setTrapped(options.trapped);
    document.addEventListener('keydown', onKeyDown);
    document.addEventListener('focusin', onFocusIn);

    if (options.autoFocus && !holds(container, focusedNow())) {
        (autofocusTarget(container) ?? getTabbables(container)[0] ?? container).focus();
    }

    if (options.marksReady) {
        container.dataset.ready = '';
    }

    const settled = focusedNow();
    return keepHandle(container, scope);

    // Starts or stops trapping while the scope runs, and marks the container while it traps. A scope that starts
    // trapping is the newest trap from then on.
    function setTrapped(trapped) {
        container.toggleAttribute('data-trapped', trapped);
        const index = trappedScopes.indexOf(scope);
        if (trapped && index === -1) {
            trappedScopes.push(scope);
        } else if (!trapped && index !== -1) {
            trappedScopes.splice(index, 1);
        }
    }

    // Notes what has focus as a hold starts on a scope that is already there, to give focus back to when the hold
    // ends. A control outside the scope is also where focus goes when the scope does.
    function noteFocus() {
        const page = container.ownerDocument;
        heldFrom = focusOrigin(page);
        heldInside = container.contains(heldFrom);
        if (!heldInside && heldFrom !== page.body) {
            previouslyFocused = heldFrom;
        }
    }

    // A hold has ended and the scope stays. Focus goes back to the control outside the scope that had it as the hold
    // started. When none did, because the hold started from inside the scope or its control went as it started,
    // focus that is still inside stays where it is, and focus that was lost goes to the control inside that started
    // the hold, or else to the scope's first control.
    function holdEnded() {
        const page = container.ownerDocument;
        if (!heldInside && heldFrom !== page.body && heldFrom?.isConnected) {
            giveFocusBack(heldFrom);
        } else if (focusedNow() !== container && focusIsAround(container)) {
            giveFocusBack(heldInside && heldFrom.isConnected ? heldFrom : getTabbables(container)[0] ?? container);
        }
    }

    // Don't take focus back if the user has already moved it somewhere else on purpose.
    function giveFocusBack(target) {
        const focusIsInsideOrLost = holds(container, focusedNow()) || focusIsAround(container);
        if (options.restoreFocus && focusIsInsideOrLost && target?.isConnected) {
            target.focus();
        }
    }

    // A field marked to take focus asked before the scope started; it takes focus unless the user has moved it.
    function focusMarkedIfUnmoved() {
        if (focusedNow() === settled) {
            autofocusTarget(container)?.focus();
        }
    }

    // The newest trap that can be used is the one at work. A trap stands down while its container is inside
    // something inert, or behind a modal dialog that doesn't hold it: it has nothing Tab could go to, and would
    // only keep the key from what is in front of it.
    function isActiveTrap() {
        return trappedScopes.findLast(each => !each.container.closest('[inert]')
            && ![...each.container.ownerDocument.querySelectorAll('dialog:modal')]
                .some(modal => !modal.contains(each.container))) === scope;
    }

    function onKeyDown(event) {
        if (event.key !== 'Tab' || !isActiveTrap()) {
            return;
        }

        removeGuard();
        const tabbables = getTabbables(container);
        if (tabbables.length === 0) {
            event.preventDefault();
            return;
        }

        const first = tabbables[0];
        const last = tabbables.at(-1);
        const focused = focusedNow();
        const focusIsOutside = !holds(container, focused);
        // Focus stays on a player while Tab moves through its own controls, so the browser takes the key.
        if (!focusIsOutside && focused.matches(players) && focused === (event.shiftKey ? first : last)) {
            placeGuard(focused, !event.shiftKey);
        } else if (event.shiftKey && (focusIsOutside || sameStop(focused, first))) {
            event.preventDefault();
            last.focus();
        } else if (!event.shiftKey && (focusIsOutside || sameStop(focused, last))) {
            event.preventDefault();
            first.focus();
        }
    }

    // Moves between a player's own controls send no focus events, so the guard stays until focus goes anywhere else.
    function placeGuard(player, forward) {
        guard = document.createElement('span');
        guard.tabIndex = 0;
        guard.style.position = 'fixed';
        guardWrapsForward = forward;
        if (forward) {
            player.after(guard);
        } else {
            player.before(guard);
        }
    }

    function removeGuard() {
        guard?.remove();
        guard = null;
    }

    function onFocusIn(event) {
        const reachedGuard = guard !== null && event.target === guard;
        removeGuard();
        if (reachedGuard) {
            const tabbables = getTabbables(container);
            (guardWrapsForward ? tabbables[0] : tabbables.at(-1))?.focus();
        } else if (container.contains(event.target)) {
            lastFocusedInside = event.composedPath()[0];
        } else if (isActiveTrap()) {
            // The last focused element may have been removed by a re-render since it had focus.
            const target = holds(container, lastFocusedInside) ? lastFocusedInside : getTabbables(container)[0];
            (target ?? container).focus();
        }
    }

    function dispose() {
        document.removeEventListener('keydown', onKeyDown);
        document.removeEventListener('focusin', onFocusIn);
        removeGuard();
        setTrapped(false);
        giveFocusBack(previouslyFocused);
    }
}

// The control marked autofocus in the container, or null. A field component carries the attribute on its wrapper,
// so a wrapper gives its first control instead.
export function autofocusTarget(container) {
    const named = container?.querySelector('[autofocus], [data-tb-autofocus]');
    return named && markedTarget(named);
}

// A marked group sends focus where Tab would. A marked control takes it itself, even after a data grid has taken it
// out of the tab order (`data-tb-tab`), which the grid may do before the mark is seen.
export function markedTarget(named) {
    return isTabbable(named) || 'tbTab' in named.dataset ? named : firstTabbable(named);
}

// Whether a control outside a popover has taken focus since it closed. Its toggle event comes a task after it closes,
// so focus goes back to the trigger only when this is false. Focus on the body, anywhere inside the popover, or on what
// had focus as it opened (where the browser puts focus back by itself) doesn't count.
export function focusWentElsewhere(popover, openedFrom) {
    const page = popover.ownerDocument;
    const active = page.activeElement;
    return active !== null && active !== page.body && !popover.contains(active) && active !== openedFrom;
}

// What had focus when .NET asked a component to take it, kept while the component's own script loads.
const asks = new WeakMap();
const askNow = root => ({ from: root.ownerDocument.activeElement, actions: userActions() });
export function rememberFocus(root) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (root) {
        asks.set(root, askNow(root));
    }
}

// The ask rememberFocus kept, which is good for one call, or else one made now.
export function takeAsk(root) {
    const ask = asks.get(root) ?? askNow(root);
    asks.delete(root);
    return ask;
}

// Focuses the target inside root, unless the user has gone on to another control since the ask. Without a press, a key
// or a click, it was the page that moved focus, such as to its heading after a navigation or back to what opened a
// dialog. What the user does in an iframe isn't seen here, so focus on one counts as theirs. A move that a screen
// reader makes without any event can't be told from the page's own.
export function focusUnlessMoved(root, target, ask = asks.get(root)) {
    if (!target) {
        return;
    }

    const active = root.ownerDocument.activeElement;
    const acted = userActions() !== ask.actions || active?.localName === 'iframe';
    if (!acted || active === ask.from || focusIsAround(root)) {
        target.focus();
    }
}

// What keeps the focus while a popup that has just opened waits for its content. A click on the button in Safari leaves
// focus on the page or on an element around the button, such as an app shell's main area or a tab's panel. The button
// takes it then, for Escape and Tab to start from.
export function holdFocus(trigger) {
    const page = trigger.ownerDocument;
    if (page.activeElement?.contains(trigger)) {
        // A popup that code opens beside another element can have its trigger out of view.
        trigger.focus({ preventScroll: true });
    }

    return page.activeElement;
}

// Tells when focus leaves root. Tab past the page's last control sends focus to the browser with no related target, as
// leaving the window does. Shift+Tab can send it to an element around root, as a press on a button inside does in
// Safari. Both count only in the Tab's own task, where focus moves, and not when a control kept the Tab for itself.
export function watchTab(root) {
    let tab = null;
    const onKeyDown = event => {
        tab = event.key === 'Tab' ? event : null;
        viewOf(root).setTimeout(() => tab = null);
    };
    root.addEventListener('keydown', onKeyDown);
    return {
        // Whether this focusout takes focus out of the part.
        leaves(event, part = root) {
            const to = event.relatedTarget;
            const around = to !== part && to?.contains(part);
            return to && !around ? !part.contains(to) : tab !== null && !tab.defaultPrevented;
        },
        dispose: () => root.removeEventListener('keydown', onKeyDown),
    };
}

// The first control Tab would reach in the container, or null.
export function firstTabbable(container) {
    return getTabbables(container)[0] ?? null;
}

// The first control in the container, of those the selector matches, that can take focus whether or not Tab reaches
// it, or null.
export function firstFocusable(container, selector = focusableSelector) {
    return [...container.querySelectorAll(selector)].find(canFocus) ?? null;
}

// Follows the focus in root: lost() is the element whose removal dropped the focus to the page, or null, and move()
// focuses another without scrolling to it.
export function followFocus(root) {
    let held = null;
    const onFocusIn = event => {
        held = event.target;
    };
    // An element also hears this as it's removed, or as its window loses focus, neither of which is the user leaving it.
    const onFocusOut = event => queueMicrotask(() => {
        if (held === event.target && held.isConnected && held.ownerDocument.activeElement !== held) {
            held = null;
        }
    });
    root.addEventListener('focusin', onFocusIn);
    root.addEventListener('focusout', onFocusOut);
    return {
        lost() {
            const page = root.ownerDocument;
            const fell = !!held && !held.isConnected && (!page.activeElement || page.activeElement === page.body);
            return fell ? held : null;
        },
        move(element) {
            // A window that isn't active sends no focusin.
            held = element;
            element.focus({ preventScroll: true });
        },
        dispose() {
            root.removeEventListener('focusin', onFocusIn);
            root.removeEventListener('focusout', onFocusOut);
        },
    };
}

// Moves focus to the first control after an element, or to the last one before it.
export function focusBeyond(element, forward) {
    const outside = getTabbables(element.ownerDocument.body).filter(each => !holds(element, each));
    const following = each => element.compareDocumentPosition(inPage(each)) & Node.DOCUMENT_POSITION_FOLLOWING;
    const target = forward ? outside.find(following) : outside.filter(each => !following(each)).at(-1);
    target?.focus();
}

// The element, or the web component of the page whose shadow root holds it.
function inPage(element) {
    const host = element.getRootNode().host;
    return host ? inPage(host) : element;
}

function holds(container, element) {
    return !!element && container.contains(inPage(element));
}

// The elements inside a parent, in the order Tab goes through them: a web component's shadow root stands in for its
// children, which show where its slots are. A negative tabindex on the component takes it all out of the order.
function* elementsIn(parent) {
    const slotted = parent.localName === 'slot' ? parent.assignedElements() : [];
    for (const child of slotted.length ? slotted : (parent.shadowRoot ?? parent).children) {
        yield child;
        if (!child.shadowRoot || !(child.getAttribute('tabindex') < 0)) {
            yield* elementsIn(child);
        }
    }
}

// The controls Tab reaches in the container, in order. A radio group is one stop: its checked radio, or its first when
// none is checked.
export function getTabbables(container) {
    const hasShadow = [container, ...container.querySelectorAll('*')].some(element => element.shadowRoot);
    const elements = hasShadow ? [...elementsIn(container)] : [...container.querySelectorAll(focusableSelector)];
    // A component that hands its focus to a control inside it isn't a stop of its own.
    const tabbables = elements.filter(element => isTabbable(element) && !element.shadowRoot?.delegatesFocus);
    return tabbables.filter(element => {
        if (element.type !== 'radio') {
            return true;
        }

        const group = tabbables.filter(other => sameStop(other, element));
        return element === (group.find(other => other.checked) ?? group[0]);
    });
}

// Radios with the same name in the same form take one stop between them.
function sameStop(one, other) {
    return one === other || one.type === 'radio' && other.type === 'radio' && one.name !== ''
        && one.name === other.name && one.form === other.form && one.getRootNode() === other.getRootNode();
}

// An element and its ancestors, each with its place among its parent's children, so focus can go to what takes the
// element's place once it's gone.
export function pathOf(element) {
    const path = [];
    for (let each = element; each; each = each.parentElement) {
        path.push({ element: each, place: each.parentElement ? [...each.parentElement.children].indexOf(each) : 0 });
    }

    return path;
}

// In the nearest part of a gone element's path still in the page, the first stop in the child now in its place, or
// in the one before it, or else in that part, or the part itself when it can take focus from code, as a scheduler's
// empty agenda can. Never the page as a whole, which the app's own focus handling owns.
export function nearestStop(path) {
    for (let level = 1; level < path.length; level++) {
        const container = path[level].element;
        if (!container.isConnected) {
            continue;
        }

        const page = container.ownerDocument;
        if (container === page.body || container === page.documentElement) {
            return null;
        }

        const place = path[level - 1].place;
        for (const child of [container.children[place], container.children[place - 1]]) {
            const stop = child && (isTabbable(child) ? child : firstTabbable(child));
            if (stop) {
                return stop;
            }
        }

        return (isTabbable(container) ? container : firstTabbable(container))
            ?? (container.hasAttribute('tabindex') ? container : null);
    }

    return null;
}

// Ends the watch of each element that keepFocusNear watches.
const focusWatches = new WeakMap();

// Focus given to an element the app may remove next, or to something in it, such as a button in a row that a menu item
// or a confirmation deletes: if the element goes while it still has focus, focus moves to what took its place instead
// of falling to the page. Watching ends once focus leaves it, after a navigation, which places focus itself, or after
// the wait, if there is one. `place` is what the element belongs to on the page, such as a panel's trigger.
export function keepFocusNear(element, wait = focusWatchLimit, place = element) {
    if (!element?.isConnected) {
        return;
    }

    stopKeepingFocusNear(element);
    const page = element.ownerDocument;
    const path = pathOf(element);
    const address = location.href;
    // A virtualized list drops rows as they scroll out of view, and focus mustn't pull the list back to them.
    let inView = true;
    const noteView = entries => inView = entries.at(-1)?.isIntersecting ?? inView;
    const view = new IntersectionObserver(noteView);
    // After a press in the element, the app is what removes it, wherever the page has scrolled.
    const onClick = () => inView = true;
    const observer = new MutationObserver(() => {
        if (!element.isConnected) {
            noteView(view.takeRecords());
            stop();
            const target = inView && page.activeElement === page.body && location.href === address
                ? nearestStop(path)
                : null;
            if (target) {
                focusForLastInput(target);
            }
        }
    });
    // A browser that fires it as a focused element is removed leaves the element out of the page by then, and one
    // that fires it as the window loses focus leaves the element focused.
    const onFocusOut = event => element.contains(event.relatedTarget)
        || queueMicrotask(() => element.isConnected && !element.contains(page.activeElement) && stop());
    const timer = wait && setTimeout(() => stop(), wait);
    const stop = () => {
        observer.disconnect();
        view.disconnect();
        clearTimeout(timer);
        element.removeEventListener('focusout', onFocusOut);
        element.removeEventListener('click', onClick);
    };
    element.addEventListener('focusout', onFocusOut);
    element.addEventListener('click', onClick);
    observer.observe(page.body, { childList: true, subtree: true });
    view.observe(place);
    focusWatches.set(element, stop);
}

// For a script that places focus itself once the element is gone.
export const stopKeepingFocusNear = element => focusWatches.get(element)?.();

// Gives focus back to an element, or, if it has gone since the popup opened, to what took its place, unless a
// navigation has happened since, which places focus itself; then keeps it near if the app removes the element next.
export function giveFocusBack(element, path, address, focus = focusForLastInput) {
    if (element?.isConnected && element.closest('[inert]')) {
        focusOnceUsable(element, path, address, focus);
        return;
    }

    if (element?.isConnected) {
        focus(element);
        keepFocusNear(element);
        return;
    }

    const target = location.href === address ? nearestStop(path) : null;
    if (target) {
        focusForLastInput(target);
    }
}

// An opener the app keeps inert until the popup's result arrives can't take focus yet, so it gets focus once freed,
// unless focus moves on, the app goes to another page or the wait ends.
function focusOnceUsable(element, path, address, focus, wait = focusWatchLimit) {
    const page = element.ownerDocument;
    const unclaimed = () => page.activeElement === page.body || page.activeElement?.closest('[inert]');
    const observer = new MutationObserver(() => {
        if (!unclaimed() || location.href !== address) {
            stop();
        } else if (!element.isConnected || !element.closest('[inert]')) {
            stop();
            giveFocusBack(element, path, address, focus);
        }
    });
    const timer = setTimeout(() => stop(), wait);
    const stop = () => {
        observer.disconnect();
        clearTimeout(timer);
    };
    observer.observe(page.documentElement, { attributes: true, attributeFilter: ['inert'], childList: true,
        subtree: true });
}

export function isTabbable(element) {
    return element.matches(focusableSelector) && (element.tabIndex >= 0 || isStopWithoutTabIndex(element))
        && canFocus(element);
}

function canFocus(element) {
    return !element.matches(':disabled') && !element.closest('[inert]') && !inPage(element).closest('[inert]')
        && element.checkVisibility({ visibilityProperty: true, checkVisibilityCSS: true });
}
