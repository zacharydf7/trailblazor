import { callDotNet } from './dotnet-call.js';
import { pressForSwipe, watchSwipe } from './swipe.js';
import { keepHandle } from './handles.js';
// Tells the server when focus enters or leaves a carousel whose slides turn by themselves, and when keyboard focus lands
// anywhere in it, which stops the turning until the user starts it again (WAI-ARIA carousel pattern). Focus from a
// pointer press only pauses it. It also tells the server when a move between slides ends, and turns the slides when a
// finger swipes them.
export function createCarousel(section, events) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!section) {
        return null;
    }

    // relatedTarget is where focus came from or went; null is outside the page, such as another window.
    const outside = element => !element || !section.contains(element);
    const onFocusIn = event => {
        const fromKeyboard = event.target.matches(':focus-visible');
        if (fromKeyboard || outside(event.relatedTarget)) {
            callDotNet(events, 'OnFocusEnter', fromKeyboard);
        }
    };
    const onFocusOut = event => {
        if (outside(event.relatedTarget)) {
            callDotNet(events, 'OnFocusLeave');
        }
    };

    // A move ends when the slides' own animations settle, finished or canceled, or at once when there are none, such
    // as for reduced motion. The server ignores the end of a move a later turn replaced.
    const slides = section.querySelector(':scope > [data-part=slides]');
    const watchMove = () => {
        const move = slides.dataset.move;
        if (move === undefined) {
            return;
        }

        const animations = [...slides.children].flatMap(slide => slide.getAnimations());
        // A row of slides keeps its animation's name when it turns the same way again, so each move starts every
        // slide's animation over at the same moment, a slide that was hidden included.
        const now = slides.ownerDocument.timeline.currentTime;
        animations.forEach(animation => animation.startTime = now);
        Promise.allSettled(animations.map(animation => animation.finished))
            .then(() => callDotNet(events, 'OnMoveEnd', Number(move)));
    };
    const moves = new MutationObserver(watchMove);
    moves.observe(slides, { attributes: true, attributeFilter: ['data-move'] });

    // A swipe presses the carousel's own previous or next button, so the server hears nothing until the finger lifts.
    const press = part => {
        const button = section.querySelector(`:scope > [data-part=controls] > [data-part=${part}]`);
        if (button.getAttribute('aria-disabled') !== 'true') {
            pressForSwipe(button);
        }
    };
    const onPointerDown = event => {
        if (event.pointerType !== 'mouse' && event.isPrimary && event.button === 0
            && section.hasAttribute('data-swipe')) {
            watchSwipe(event, slides, forward => press(forward ? 'next' : 'previous'));
        }
    };
    slides.addEventListener('pointerdown', onPointerDown);

    section.addEventListener('focusin', onFocusIn);
    section.addEventListener('focusout', onFocusOut);
    // Focus can already be inside, such as from a Tab pressed before the page was interactive.
    const focused = section.ownerDocument.activeElement;
    if (section.contains(focused)) {
        onFocusIn({ target: focused, relatedTarget: null });
    }

    return keepHandle(section, {
        // Someone who asks the system for reduced motion gets slides that start still.
        prefersReducedMotion: () => matchMedia('(prefers-reduced-motion: reduce)').matches,
        dispose() {
            moves.disconnect();
            slides.removeEventListener('pointerdown', onPointerDown);
            section.removeEventListener('focusin', onFocusIn);
            section.removeEventListener('focusout', onFocusOut);
        },
    });
}
