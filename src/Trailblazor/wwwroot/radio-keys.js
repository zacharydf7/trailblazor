// WebKit's radios stop at the ends of their group and keep Left as the previous option in right-to-left text. So the
// arrows are handled here the same in every browser: they wrap at both ends, and Left and Right follow the text. The
// radios that select a data grid's rows are left to the browser.
const radios = '[role=radiogroup] :is(.tb-radio__input, .tb-rating__input, .tb-color-picker__swatch)';

const arrows = new Set(['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight']);

// The option an arrow key goes to, skipping the ones that are off or hidden.
export const nextRadio = (radio, key) => {
    const options = [...radio.closest('[role=radiogroup]').querySelectorAll('input[type=radio]:not(:disabled)')]
        .filter(option => option.name === radio.name && option.checkVisibility());
    const back = key === 'ArrowUp'
        || key === (getComputedStyle(radio).direction === 'rtl' ? 'ArrowRight' : 'ArrowLeft');
    return options[(options.indexOf(radio) + (back ? options.length - 1 : 1)) % options.length];
};

document.addEventListener('keydown', event => {
    const radio = /** @type {HTMLInputElement} */ (event.target);
    if (event.defaultPrevented || !arrows.has(event.key) || event.altKey || event.ctrlKey || event.metaKey
        || !radio.matches?.(radios)) {
        return;
    }

    event.preventDefault();
    const next = nextRadio(radio, event.key);
    // A lone option is its own next one, and a click on a chosen star would clear a `Clearable` rating.
    if (next !== radio) {
        next.focus();
        next.click();
    }
});
