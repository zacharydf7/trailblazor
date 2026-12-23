// A press can blur a field whose message then clears, or end a grid row's edit. Either one moves what was pressed out
// from under the pointer, so no click follows. To prevent that, a field showing a message and a row being edited keep
// their height from the start of a press until it ends.
import { onPress } from './press.js';

const held = new Map();

onPress(pressed => {
    const page = /** @type {Node} */ (pressed).ownerDocument ?? document;
    // A table row takes no min-block-size, but treats its block-size as one. A file upload can show two messages and a
    // row can hold several editors, so the map lists each field and row once.
    const properties = new Map(/** @type {[HTMLElement, string][]} */ ([
        ...[...page.querySelectorAll('.tb-field__error')].map(message => [message.parentElement, 'minBlockSize']),
        ...[...page.querySelectorAll('.tb-data-grid__editor')].map(editor => [editor.closest('tr'), 'blockSize']),
    ]));
    const heights = [...properties].filter(([element]) => element && !held.has(element))
        .map(([element, property]) => ({ element, property, height: getComputedStyle(element).blockSize }));
    // Every height is read before any is set, so the page lays out once.
    for (const { element, property, height } of heights) {
        held.set(element, { property, before: element.style[property] });
        element.style[property] = height;
    }
}, () => {
    for (const [element, { property, before }] of held) {
        element.style[property] = before;
    }

    held.clear();
});
