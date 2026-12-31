// A press with the pointer ends at its click, not at pointerup, since a tap's click comes after that and its target is
// chosen by then. A press dragged off its target gets no click, so a timer ends that one.
const clickDelay = 500;
const presses = [];
let target = null;
let timer;

document.addEventListener('pointerdown', event => {
    // Only the main button's press ends in a click.
    if (event.button !== 0) {
        return;
    }

    clearTimeout(timer);
    target = event.target;
    presses.forEach(press => press.start(target));
}, true);

const end = event => {
    clearTimeout(timer);
    const ended = target;
    target = null;
    if (ended) {
        presses.forEach(press => press.end(ended, event));
    }
};

document.addEventListener('click', end, true);
document.addEventListener('pointerup', () => {
    clearTimeout(timer);
    timer = setTimeout(end, clickDelay);
}, true);
document.addEventListener('pointercancel', end, true);

// What the press under way started on, or null.
export const pressed = () => target;

// Calls start as each press starts and end as it ends, with what the press started on. The end also gets the event that
// ended it, or nothing when the timer did.
export const onPress = (start, end) => presses.push({ start, end });
