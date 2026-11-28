import { isComposing } from '../Trailblazor.Primitives/composing.js';
import { flush } from './debounced-input.js';

// Down Arrow in a tree select's filter box moves into the tree, so it's the only one of the box's keys that reaches the
// server. It first sends any text still waiting out the input delay, so the tree moves to a match of all of it. The JS
// initializer imports this at startup.
document.addEventListener('keydown', event => {
    if (event.key === 'ArrowDown' && !isComposing(event)
        && /** @type {Element} */ (event.target).matches?.('.tb-tree-select__filter')) {
        // The key is used here, so it is prevented, as every key a control uses is.
        event.preventDefault();
        flush(event.target);
        event.target.dispatchEvent(new CustomEvent('tb-tree-filter-down', { bubbles: true }));
    }
});

// Down Arrow, with or without Alt, opens a closed tree select, as it opens any combobox; Enter and Space open it as the
// button it is. A read-only one has no popup, and so no aria-expanded.
document.addEventListener('keydown', event => {
    const target = /** @type {HTMLButtonElement} */ (event.target);
    if (event.key === 'ArrowDown' && !event.ctrlKey && !event.metaKey && !event.shiftKey && !isComposing(event)
        && target.matches?.('.tb-tree-select__trigger[aria-expanded="false"]') && !target.disabled) {
        event.preventDefault();
        target.click();
    }
});
