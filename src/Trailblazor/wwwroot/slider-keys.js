// A right-to-left range input's value rises leftward, but WebKit doesn't swap its Left and Right keys, and browsers
// don't agree on a vertical one's arrows. So the arrows are handled here the same in every browser: in right-to-left
// text Left raises the value and Right lowers it, and on a vertical slider Up and Right raise it in either direction.
export const ranges = '.tb-slider input[type="range"], input.tb-color-picker__slider';

const arrows = new Set(['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight']);

// Whether the key raises the value, or null to leave it to the browser.
const raises = (input, key) => {
    if (input.closest('.tb-slider--vertical')) {
        return key === 'ArrowUp' || key === 'ArrowRight';
    }

    return (key === 'ArrowLeft' || key === 'ArrowRight') && getComputedStyle(input).direction === 'rtl'
        ? key === 'ArrowLeft' : null;
};

document.addEventListener('keydown', event => {
    const input = /** @type {HTMLInputElement} */ (event.target);
    if (event.defaultPrevented || !arrows.has(event.key) || event.altKey || event.ctrlKey || event.metaKey
        || !input.matches?.(ranges)) {
        return;
    }

    const raise = raises(input, event.key);
    if (raise === null) {
        return;
    }

    event.preventDefault();
    const before = input.value;
    if (raise) {
        input.stepUp();
    } else {
        input.stepDown();
    }

    if (input.value !== before) {
        input.dispatchEvent(new Event('input', { bubbles: true }));
        input.dispatchEvent(new Event('change', { bubbles: true }));
    }
});
