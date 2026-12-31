import { watchSizes } from './pages.js';
import { keepHandle } from './handles.js';

// Keeps a field that takes focus clear of a bar that a message makes taller than its one row of buttons: the element
// that scrolls behind the bar gets the bar's height as its scroll padding, with the room the styles leave above it.
export function attachDialogActions(bar) {
    // Blazor passes null for an element that was removed before this call arrived.
    const scroller = bar?.closest('.tb-dialog__body, .tb-dialog-content--fill');
    if (!scroller) {
        return null;
    }

    const observer = watchSizes(() => {
        scroller.style.scrollPaddingBlockEnd = `calc(${bar.offsetHeight}px + var(--tb-space-2))`;
    });
    observer.observe(bar);

    return keepHandle(bar, {
        dispose() {
            observer.disconnect();
            scroller.style.scrollPaddingBlockEnd = '';
        },
    });
}
