import { callDotNet } from './dotnet-call.js';
import { followFocus, getTabbables } from './focus-scope.js';
import { keepScrollStops } from './scroll-stops.js';
import { keepHandle } from './handles.js';

// A chat's feed keys (WAI-ARIA feed pattern), Enter to send, the view that stays on the newest message while the user
// is there and on the message they were on otherwise, and older messages loaded as the user nears the top.
export function createChat(root, events) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!root) {
        return null;
    }

    const feed = root.querySelector(':scope > [data-part=messages]');
    const newest = root.querySelector(':scope > [data-part=newest]');
    const messages = () => [...feed.querySelectorAll(':scope > [data-part=message]')];

    // One message is the feed's tab stop: the one focus was last on, or else the newest, whichever that is now.
    let focused = null;
    const holdTabStop = () => {
        const all = messages();
        const stop = all.includes(focused) ? focused : all.at(-1) ?? null;
        for (const message of all) {
            const wanted = message === stop ? 0 : -1;
            if (message.tabIndex !== wanted) {
                message.tabIndex = wanted;
            }
        }
    };

    // The user is at the newest message while all of it is in view; a pixel to spare covers zoom's fractions.
    let away = false;
    const atBottom = () => {
        const last = messages().at(-1);
        return !last || last.getBoundingClientRect().bottom <= feed.getBoundingClientRect().bottom + 1;
    };
    const showNewest = () => {
        // The button hides once the user is there, so its focus moves on instead of falling to the page.
        if (!away && newest.matches(':focus')) {
            messages().at(-1)?.focus({ preventScroll: true });
        }

        root.toggleAttribute('data-away', away);
    };
    const toBottom = () => {
        feed.scrollTop = feed.scrollHeight;
    };
    // Away from the newest, the view keeps the message at its top where it was as messages are added above.
    let anchor = null;
    const keepAnchor = () => {
        const top = feed.getBoundingClientRect().top;
        const message = messages().find(each => each.getBoundingClientRect().bottom > top);
        anchor = message ? { message, offset: message.getBoundingClientRect().top - top } : null;
    };
    const toAnchor = () => {
        if (anchor?.message.isConnected) {
            const offset = anchor.message.getBoundingClientRect().top - feed.getBoundingClientRect().top;
            feed.scrollTop += offset - anchor.offset;
        }
    };
    const onScroll = () => {
        away = !atBottom();
        showNewest();
        if (away) {
            keepAnchor();
        }

        if (nearTop()) {
            loadOlder();
        }
    };

    // While the chat says it has older messages, they load within half the feed's height of its top, one load at a
    // time, and again after a load that added some while the user is still there; one that added none, as when it
    // failed, waits for the user.
    let loading = false;
    let disposed = false;
    const nearTop = () => feed.scrollTop < feed.clientHeight / 2;
    const loadOlder = () => {
        if (loading || disposed || !feed.hasAttribute('data-older')) {
            return;
        }

        loading = true;
        const before = messages()[0];
        callDotNet(events, 'OnLoadOlder').finally(() => {
            loading = false;
            if (messages()[0] !== before && nearTop()) {
                loadOlder();
            }
        });
    };

    // A new message or a streamed reply growing keeps the newest message in view while the user is there, and a message
    // of the user's own brings them there. A feed too short to scroll fires no scroll event, so older messages also
    // load when it gains data-older or shows another first message near its top.
    let first = null;
    let last = null;
    const renders = new MutationObserver(records => {
        holdTabStop();
        const all = messages();
        // A message that replaces the last one, as when the server gives it another key, isn't a new one.
        if (last?.isConnected && all.slice(all.indexOf(last) + 1).some(message => 'own' in message.dataset)) {
            away = false;
            showNewest();
        }

        last = all.at(-1) ?? null;
        if (away) {
            toAnchor();
        } else {
            toBottom();
        }

        const shown = all[0];
        if ((shown !== first || records.some(record => record.attributeName === 'data-older')) && nearTop()) {
            loadOlder();
        }

        first = shown;
    });

    const onKeyDown = event => {
        if (event.defaultPrevented) {
            return;
        }

        // Enter sends and Shift+Enter starts a new line; the Enter that ends an input method's composition does
        // neither.
        if (event.target === root.querySelector(':scope > [data-part=composer] > [data-part=input]')) {
            if (event.key === 'Enter' && !event.shiftKey && !event.isComposing && event.keyCode !== 229) {
                event.preventDefault();
                event.target.form?.requestSubmit();
            }

            return;
        }

        const message = event.target.closest?.('[data-part=message]');
        if (!message || !feed.contains(message)) {
            return;
        }

        if (event.ctrlKey && (event.key === 'End' || event.key === 'Home')) {
            event.preventDefault();
            leave(event.key === 'End');
        } else if (!event.ctrlKey && !event.altKey && !event.metaKey
            && (event.key === 'PageDown' || event.key === 'PageUp')) {
            event.preventDefault();
            const all = messages();
            const at = all.indexOf(message) + (event.key === 'PageDown' ? 1 : -1);
            // Page Up on the first message loads older ones; focus stays, so the next Page Up moves into them.
            if (at < 0) {
                loadOlder();
            }

            all[at]?.focus();
        }
    };
    // Ctrl+End goes to the first control after the feed, such as the message box, and Ctrl+Home to the last one before.
    // A key can come before the scroll event of the move it follows, so the newest-messages button is settled first.
    const leave = forward => {
        onScroll();
        const outside = getTabbables(feed.ownerDocument.body).filter(element => !feed.contains(element));
        const following = element => feed.compareDocumentPosition(element) & Node.DOCUMENT_POSITION_FOLLOWING;
        const target = forward ? outside.find(following) : outside.filter(element => !following(element)).at(-1);
        target?.focus();
    };
    const onFocusIn = event => {
        const message = event.target.closest?.('[data-part=message]');
        if (message && feed.contains(message)) {
            focused = message;
            holdTabStop();
        }
    };
    // A button in the empty content or among the suggestions often goes once it's pressed, so its focus moves to the
    // newest message instead of falling to the page. It can go before the first message comes.
    const focus = followFocus(root);
    let starter = null;
    const onRootFocusIn = event => {
        starter = event.target.closest('[data-part=empty], [data-part=suggestion]') && event.target;
    };
    const parts = new MutationObserver(() => {
        const message = messages().at(-1);
        if (message && starter && focus.lost() === starter) {
            focus.move(message);
        }
    });
    const onNewest = () => {
        away = false;
        toBottom();
        showNewest();
    };

    root.addEventListener('keydown', onKeyDown);
    root.addEventListener('focusin', onRootFocusIn);
    feed.addEventListener('focusin', onFocusIn);
    feed.addEventListener('scroll', onScroll, { passive: true });
    newest.addEventListener('click', onNewest);
    renders.observe(feed, { childList: true, subtree: true, characterData: true, attributeFilter: ['data-older'] });
    parts.observe(root, { childList: true, subtree: true });
    const dropScrollStops = keepScrollStops(feed);
    holdTabStop();
    toBottom();
    showNewest();
    first = messages()[0];
    last = messages().at(-1) ?? null;
    if (nearTop()) {
        loadOlder();
    }

    return keepHandle(root, {
        // Focus goes to the message, which also makes it the feed's tab stop.
        focusMessage(key) {
            messages().find(message => message.dataset.key === key)?.focus();
        },
        dispose() {
            disposed = true;
            renders.disconnect();
            parts.disconnect();
            focus.dispose();
            dropScrollStops();
            root.removeEventListener('keydown', onKeyDown);
            root.removeEventListener('focusin', onRootFocusIn);
            feed.removeEventListener('focusin', onFocusIn);
            feed.removeEventListener('scroll', onScroll);
            newest.removeEventListener('click', onNewest);
        },
    });
}
