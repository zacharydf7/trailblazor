// A range or multi slider's inputs take the pointer only on their thumbs, so a press on the track would reach none, and
// thumbs that overlap can't be told apart until the pointer moves. Those two presses are handled here: the track moves
// the nearest thumb, and a press on several thumbs moves the one on the side the pointer heads to. Any other press on a
// thumb stays native.
const control = '.tb-slider--range .tb-slider__control';

// During a press on several thumbs, the browser mustn't drag the one on top natively, since it would stop at another.
const held = ['mousedown', 'touchstart', 'touchmove', 'touchend'];
const hold = event => event.preventDefault();

const thumbWidth = where => {
    const probe = document.createElement('div');
    probe.style.position = 'absolute';
    probe.style.inlineSize = 'var(--_tb-slider-thumb)';
    where.append(probe);
    const width = probe.getBoundingClientRect().width;
    probe.remove();
    return width;
};

document.addEventListener('pointerdown', event => {
    const where = /** @type {Element} */ (event.target).closest?.(control);
    const thumbs = where
        ? /** @type {HTMLInputElement[]} */ ([...where.querySelectorAll('input.tb-slider__input')]) : [];
    const [first] = thumbs;
    if (!first || event.button !== 0 || first.matches(':disabled') || first.getAttribute('aria-readonly') === 'true') {
        return;
    }

    const [min, max, step] = [Number(first.min), Number(first.max), Number(first.step)];
    const thumbSize = thumbWidth(where);
    const box = first.getBoundingClientRect();
    // A vertical slider runs up from the bottom in either text direction.
    const vertical = where.closest('.tb-slider--vertical') !== null;
    const rtl = getComputedStyle(first).direction === 'rtl';
    const span = (max - min) / ((vertical ? box.height : box.width) - thumbSize);
    const valueAt = point => min + ((vertical ? box.bottom - point.clientY
        : rtl ? box.right - point.clientX : point.clientX - box.left) - thumbSize / 2) * span;
    const along = point => vertical ? point.clientY : point.clientX;
    const across = point => vertical ? point.clientX : point.clientY;

    const moveTo = (input, value) => {
        const before = input.value;
        // The browser keeps the value to the step and limits, and the slider stops a thumb at the next one.
        input.value = String(value);
        if (input.value !== before) {
            input.dispatchEvent(new Event('input', { bubbles: true }));
        }
    };

    const pressed = valueAt(event);
    const values = new Map(thumbs.map(thumb => [thumb, Number(thumb.value)]));
    const distance = thumb => Math.abs(pressed - values.get(thumb));
    // In value order, and in the list's order where values are equal, so the first can move down and the last up.
    const byValue = [...thumbs].sort((a, b) => values.get(a) - values.get(b));
    // A press on several thumbs moves the one on the side the pointer heads to, keeping its offset from the pointer.
    const reach = thumbSize / 2 * span;
    const under = byValue.filter(thumb => distance(thumb) <= reach);
    const onThumbs = under.length > 1;
    const pressedThumb = thumbs.find(thumb => thumb === event.target) ?? null;
    if (pressedThumb && !onThumbs) {
        return;
    }

    if (pressedThumb) {
        for (const type of held) {
            pressedThumb.addEventListener(type, hold, { passive: false });
        }
    }

    // Of the thumbs nearest a press on the track, the one on the press's side moves.
    const nearest = byValue.filter(thumb => distance(thumb) === Math.min(...thumbs.map(distance)));
    let input = onThumbs ? null : pressed < values.get(nearest[0]) ? nearest[0] : nearest.at(-1);
    let moved = false;

    // Focus from a script would show the ring that's for the keyboard, so data-pointer-focus holds it back.
    const focusThumb = () => {
        const thumb = input ?? under.at(-1);
        thumb.dataset.pointerFocus = '';
        thumb.focus({ preventScroll: true });
    };
    // A finger may be about to scroll, which cancels the press, so it takes focus and moves a thumb only once it slides
    // along the track or lifts.
    const finger = event.pointerType !== 'mouse';
    if (!finger) {
        focusThumb();
        if (input) {
            moveTo(input, pressed);
        }
    }

    const onMove = move => {
        if (move.pointerId !== event.pointerId) {
            return;
        }

        if (finger && !moved && Math.abs(along(move) - along(event)) < 10) {
            // A finger held on both thumbs can't scroll the page, so a swipe across the track lets go rather than
            // focusing.
            if (pressedThumb && Math.abs(across(move) - across(event)) >= 10) {
                where.releasePointerCapture(event.pointerId);
            }

            return;
        }

        if (!moved) {
            focusThumb();
        }

        moved = true;
        const at = valueAt(move);
        // The choice follows the pointer back past the press, and the thumb left behind returns, so a wobble can't
        // lock in the wrong thumb.
        const choice = !onThumbs ? input
            : at - pressed <= -step / 2 ? under[0] : at - pressed >= step / 2 ? under.at(-1) : input;
        if (choice !== input) {
            if (input) {
                moveTo(input, values.get(input));
            }

            input = choice;
            focusThumb();
        }

        if (input) {
            moveTo(input, onThumbs ? values.get(input) + at - pressed : at);
        }
    };
    const onUp = up => {
        if (up.pointerId === event.pointerId && !moved) {
            focusThumb();
            if (input) {
                moveTo(input, pressed);
            }
        }
    };
    const onLost = lost => {
        if (lost.pointerId !== event.pointerId) {
            return;
        }

        where.removeEventListener('pointermove', onMove);
        where.removeEventListener('pointerup', onUp);
        where.removeEventListener('lostpointercapture', onLost);
        if (pressedThumb) {
            for (const type of held) {
                pressedThumb.removeEventListener(type, hold);
            }
        }

        if (input && thumbs.some(thumb => Number(thumb.value) !== values.get(thumb))) {
            input.dispatchEvent(new Event('change', { bubbles: true }));
        }
    };

    where.setPointerCapture(event.pointerId);
    where.addEventListener('pointermove', onMove);
    where.addEventListener('pointerup', onUp);
    where.addEventListener('lostpointercapture', onLost);
});

// A thumb focused by a press shows its ring once the keyboard takes over.
for (const type of ['keydown', 'focusout']) {
    document.addEventListener(type, event => {
        const input = /** @type {HTMLElement} */ (event.target);
        if (input.matches?.(`${control} input`)) {
            delete input.dataset.pointerFocus;
        }
    });
}

// A press on anything but an input in the control would take focus from the thumb and start selecting text.
document.addEventListener('mousedown', event => {
    const target = /** @type {Element} */ (event.target);
    if (target.closest?.(control) && target.tagName !== 'INPUT') {
        event.preventDefault();
    }
});
