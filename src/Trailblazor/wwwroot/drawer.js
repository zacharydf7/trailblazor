import { watchDragOut } from './swipe.js';

// The edge of the window each side of a drawer leaves by, in left-to-right and in right-to-left text.
const edges = { start: ['left', 'right'], end: ['right', 'left'], top: ['top', 'top'], bottom: ['bottom', 'bottom'] };

// A finger or pen dragging a swipeable drawer's header toward the drawer's edge takes the drawer with it, with no .NET
// traffic until it lifts. Let go far or fast enough, and the drawer is dismissed as its close button would dismiss it,
// so one without a close button doesn't swipe; otherwise it slides back. Only the header drags, so the body still
// scrolls.
export function watchDrawerSwipe(dialog, dismiss) {
    const onPointerDown = event => {
        const header = event.target.closest('[data-part="header"]');
        // A drawer the user can move drags by its header already, and a busy one can't be dismissed.
        if (event.pointerType === 'mouse' || !event.isPrimary || event.button !== 0
            || !dialog.hasAttribute('data-swipe') || header?.parentElement !== dialog
            || !header.querySelector('[data-part="close"]') || dialog.hasAttribute('data-busy')
            || dialog.classList.contains('tb-dialog--draggable')) {
            return;
        }

        const side = Object.keys(edges).find(each => dialog.classList.contains(`tb-drawer--${each}`));
        const edge = edges[side][getComputedStyle(dialog).direction === 'rtl' ? 1 : 0];
        watchDragOut(event, dialog, edge, (x, y) => {
            dialog.dataset.swiping = '';
            dialog.style.setProperty('--_tb-drawer-swipe', `${x}px ${y}px`);
        }, async away => {
            delete dialog.dataset.swiping;
            if (away) {
                await dismiss();
            }

            // A drawer that stays open, as when CanDismiss refuses, slides back; one closing slides out from here.
            if (!dialog.hasAttribute('data-leaving')) {
                dialog.style.removeProperty('--_tb-drawer-swipe');
            }
        });
    };
    dialog.addEventListener('pointerdown', onPointerDown);
    return () => dialog.removeEventListener('pointerdown', onPointerDown);
}
