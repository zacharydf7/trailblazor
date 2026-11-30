import { onEachPage } from '../Trailblazor.Primitives/pages.js';

// A closed popup stays on screen while it fades out, so it's hidden from screen readers, and from tests' role queries,
// as it closes, and shown to them again as it reopens. One hidden already, as a disabled button's reason is, stays
// hidden.
const popups = '.tb-menu__list, .tb-popover__panel, .tb-select__popup, .tb-select__listbox[popover], '
    + '.tb-date-range__panel, .tb-tooltip';
const hidden = new WeakSet();

// Whether the popup is hidden from screen readers only because it has closed.
export const hiddenWhileClosed = popup => hidden.has(popup);

/** @param {ToggleEvent} event */
const onBeforeToggle = event => {
    const popup = /** @type {Element} */ (event.target);
    if (!popup.matches(popups)) {
        return;
    }

    if (event.newState === 'closed' && !popup.hasAttribute('aria-hidden')) {
        hidden.add(popup);
        popup.setAttribute('aria-hidden', 'true');
    } else if (event.newState === 'open' && hidden.delete(popup)) {
        popup.removeAttribute('aria-hidden');
    }
};

// beforetoggle doesn't bubble, so it's heard on its way down.
onEachPage(page => page.addEventListener('beforetoggle', onBeforeToggle, true));
