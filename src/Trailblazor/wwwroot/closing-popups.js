import { onEachPage } from '../Trailblazor.Primitives/pages.js';

// A closed popup stays on screen while it fades out, so it's hidden from screen readers, and from tests' role queries,
// as it closes, and shown to them again as it reopens. One hidden already, as a disabled button's reason is, stays
// hidden.
const popups = '.tb-menu__list, .tb-popover__panel, .tb-select__popup, .tb-select__listbox[popover], '
    + '.tb-date-range__panel, .tb-tooltip';
const closing = new WeakSet();
const hidden = new WeakSet();

// Whether the popup is hidden from screen readers only because it has closed.
export const hiddenWhileClosed = popup => hidden.has(popup);

const hide = popup => {
    if (closing.delete(popup)) {
        hidden.add(popup);
        popup.setAttribute('aria-hidden', 'true');
    }
};

/** @param {ToggleEvent} event */
const onBeforeToggle = event => {
    const popup = /** @type {HTMLElement} */ (event.target);
    if (!popup.matches(popups)) {
        return;
    }

    if (event.newState === 'open') {
        closing.delete(popup);
        // A tooltip the app turned Describes off for while it was closed keeps the aria-hidden it renders.
        if (hidden.delete(popup) && popup.dataset.describes !== 'false') {
            popup.removeAttribute('aria-hidden');
        }
    } else if (!popup.hasAttribute('aria-hidden')) {
        closing.add(popup);
        // The browser won't hide an element that holds focus, so one that does waits for focus to leave, as it does
        // when a menu hands focus back to its trigger.
        if (popup.contains(popup.ownerDocument.activeElement)) {
            popup.addEventListener('focusout', () => hide(popup), { once: true });
        } else {
            hide(popup);
        }
    }
};

// beforetoggle doesn't bubble, so it's heard on its way down.
onEachPage(page => page.addEventListener('beforetoggle', onBeforeToggle, true));
