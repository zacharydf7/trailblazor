// Follows a finger or pen that went down on an element. If it swipes sideways, onSwipe hears once it lifts whether it
// went toward the start of the line (forward, to the next item), mirrored in right-to-left text. A short or mostly
// up-and-down move is no swipe, and a pinch or scroll the browser takes over ends the gesture with a cancel.
const distance = 48;

export function watchSwipe(down, element, onSwipe) {
    const listening = new AbortController();
    const lift = lifted => {
        if (lifted.pointerId !== down.pointerId) {
            return;
        }

        listening.abort();
        const dx = lifted.clientX - down.clientX;
        if (lifted.type === 'pointerup' && Math.abs(dx) >= distance
            && Math.abs(dx) > 2 * Math.abs(lifted.clientY - down.clientY)) {
            onSwipe((dx < 0) !== (getComputedStyle(element).direction === 'rtl'));
        }
    };
    element.addEventListener('pointerup', lift, { signal: listening.signal });
    element.addEventListener('pointercancel', lift, { signal: listening.signal });
}
