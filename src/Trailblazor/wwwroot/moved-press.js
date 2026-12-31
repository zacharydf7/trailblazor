// A press can blur a field whose message then shows or clears, or end a grid row's edit. Either one can move what was
// pressed out from under the pointer. A tap's click then goes to whatever is there now, and a mouse's to an element
// around both. If the pointer is still where the pressed control was, the click goes to that control instead.
import { onPress } from './press.js';

// The clicks sent on, which count as the user's though a script made them.
export const movedClicks = new WeakSet();

let pressed = null;
let box = null;

const isIn = ({ left, right, top, bottom }, { clientX, clientY }) =>
    clientX >= left && clientX < right && clientY >= top && clientY < bottom;

onPress(target => {
    pressed = target.closest?.('button, a, label, summary') ?? target;
    box = pressed.getBoundingClientRect();
}, (_target, event) => {
    if (event?.type === 'click' && pressed.isConnected && !pressed.contains(event.target)
        && isIn(box, event) && !isIn(pressed.getBoundingClientRect(), event)) {
        event.preventDefault();
        event.stopImmediatePropagation();
        const click = new MouseEvent('click', event);
        movedClicks.add(click);
        pressed.dispatchEvent(click);
    }
});
