// A field that's checked as the user leaves it, marked data-tb-leave, hears tb-leave once focus is elsewhere on the page.
// Going into the field's own popup isn't leaving it, and neither is going to another window or pressing a part of the
// field that takes no focus, such as any button in Safari. A field inside another is left with the outer one.
import { onPress, pressed } from './press.js';

const marked = '[data-tb-leave]';
// The field the user is at, the field inside it that last had focus, and those left by a press under way.
let field = null;
let inner = null;
const left = new Map();

const outermost = root => {
    const outer = root?.parentElement?.closest(marked);
    return outer ? outermost(outer) : root;
};

const tell = () => {
    const fields = [...left.values()];
    left.clear();
    // The fields around an inner one hear it too, as the event bubbles.
    fields.forEach(each => each.dispatchEvent(new CustomEvent('tb-leave', { bubbles: true })));
};

const leave = () => {
    left.set(field, inner.isConnected ? inner : field);
    field = null;
};

const hasFocus = () => field.contains(field.ownerDocument.activeElement);

document.addEventListener('focusin', event => {
    const target = /** @type {Element} */ (event.target);
    // A press that lands on no control, in the field or outside it, can focus something around the field. The press's
    // end tells whether it left the field.
    if (field && pressed() && target !== field && target.contains(field)) {
        return;
    }

    const root = target.closest?.(marked) ?? null;
    const outer = outermost(root);
    if (field && field !== outer) {
        leave();
        // A message that showed during a press would move what was pressed out from under the pointer.
        if (!pressed()) {
            tell();
        }
    }

    [field, inner] = [outer, root];
    // Focus that came back during the press, as to a field whose label was pressed, never left.
    left.delete(field);
}, true);

// By the next microtask, focus that a script moves on has arrived.
document.addEventListener('focusout', () => queueMicrotask(() => {
    // A press's end tells whether it left the field.
    if (field && !pressed() && !hasFocus()) {
        leave();
        tell();
    }
}), true);

onPress(() => { }, target => {
    if (field && !field.contains(target) && !hasFocus()) {
        leave();
    }

    // A button or link acts for itself: one that cancels or resets the form leaves nothing to check, and a submit
    // checks every field. One that's off does nothing, and one in another field, such as a select's, is that field's.
    const action = target.closest?.('button:not(:disabled, [aria-disabled="true"]), a[href]');
    if (action && !action.closest(marked)) {
        left.clear();
    }

    tell();
});
