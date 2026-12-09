// A field's message can clear as a press elsewhere blurs the field, moving what was pressed out from under the pointer
// so no click follows. A field showing a message as a press starts keeps its height until the press ends.
import { onPress } from './press.js';

const held = new Map();

onPress(pressed => {
    // A file upload can show two messages, so its field is listed once.
    const page = /** @type {Node} */ (pressed).ownerDocument ?? document;
    const fields = new Set([...page.querySelectorAll('.tb-field__error')].map(message => message.parentElement));
    const heights = [...fields].filter(field => !held.has(field))
        .map(field => /** @type {[HTMLElement, string]} */ ([field, getComputedStyle(field).blockSize]));
    // Every height is read before any is set, so the fields lay out once.
    for (const [field, blockSize] of heights) {
        held.set(field, field.style.minBlockSize);
        field.style.minBlockSize = blockSize;
    }
}, () => {
    for (const [field, minBlockSize] of held) {
        field.style.minBlockSize = minBlockSize;
    }

    held.clear();
});
