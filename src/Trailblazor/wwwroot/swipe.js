// How far a finger or pen moves before a swipe counts, in pixels.
const distance = 48;

// A drag of at least the swipe distance that ends at least this fast toward its edge, in pixels per millisecond over
// about the last flickTime milliseconds, is a flick, which lets a panel go short of a third of the way.
const flickSpeed = 0.5;
const flickTime = 100;

// Hands each move of the pointer that went down to onMove, and the lift or cancel that ends it to onLift.
function follow(down, element, onMove, onLift) {
    const listening = new AbortController();
    const ours = handle => event => {
        if (event.pointerId === down.pointerId) {
            handle(event);
        }
    };
    const lift = ours(lifted => {
        listening.abort();
        onLift(lifted);
    });
    if (onMove) {
        element.addEventListener('pointermove', ours(onMove), { signal: listening.signal });
    }

    element.addEventListener('pointerup', lift, { signal: listening.signal });
    element.addEventListener('pointercancel', lift, { signal: listening.signal });
}

// Follows a finger or pen that went down on an element. If it swipes sideways, onSwipe hears once it lifts whether it
// went toward the start of the line (forward, to the next item), mirrored in right-to-left text. A short or mostly
// up-and-down move is no swipe, and a pinch or scroll the browser takes over ends the gesture with a cancel.
export function watchSwipe(down, element, onSwipe) {
    follow(down, element, null, lifted => {
        const dx = lifted.clientX - down.clientX;
        if (lifted.type === 'pointerup' && Math.abs(dx) >= distance
            && Math.abs(dx) > 2 * Math.abs(lifted.clientY - down.clientY)) {
            onSwipe((dx < 0) !== (getComputedStyle(element).direction === 'rtl'));
        }
    });
}

// Presses a button for a swipe. A click from button.click() has no count, which says the keyboard made it.
export const pressForSwipe = button =>
    button.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, detail: 1 }));

// Follows a finger or pen that went down on a panel as it drags the panel out by one edge of the window: 'left',
// 'right', 'top' or 'bottom', or 'sides' for whichever of left and right it goes toward. onMove hears at each move how
// far to shift the panel, as x and y in pixels, never away from that edge; with 'sides', x goes either way. onEnd hears
// once it lifts whether to let the panel go: dragged past a third of its size, or flicked after moving at least the
// swipe distance. A cancel never lets it go.
export function watchDragOut(down, panel, edge, onMove, onEnd) {
    const across = edge !== 'top' && edge !== 'bottom';
    const backward = edge === 'left' || edge === 'top';
    const box = panel.getBoundingClientRect();
    const size = across ? box.width : box.height;
    const shift = event => {
        const moved = across ? event.clientX - down.clientX : event.clientY - down.clientY;
        return edge === 'sides' || (moved < 0) === backward ? moved : 0;
    };
    // The pointer's places since about flickTime ago, the oldest first, so a finger held still before it lifts has no
    // speed left.
    const recent = [{ time: down.timeStamp, reach: 0 }];
    const track = event => {
        const now = { time: event.timeStamp, reach: Math.abs(shift(event)) };
        recent.push(now);
        while (recent.length > 1 && now.time - recent[1].time >= flickTime) {
            recent.shift();
        }

        return now;
    };
    follow(down, panel, moved => {
        track(moved);
        onMove(across ? shift(moved) : 0, across ? 0 : shift(moved));
    }, lifted => {
        const last = track(lifted);
        const speed = (last.reach - recent[0].reach) / Math.max(1, last.time - recent[0].time);
        onEnd(lifted.type === 'pointerup'
            && (last.reach >= size / 3 || (last.reach >= distance && speed >= flickSpeed)));
    });
}
