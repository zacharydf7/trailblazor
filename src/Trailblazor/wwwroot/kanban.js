import { markScrollEdges } from './scroll-edges.js';
import { keepHandle } from './handles.js';

// Marks the sides of the board that have more columns past them, which the board fades. Space and Enter on a card's
// body select or open the card, so they don't scroll the page or run a hotkey too.
export function attachKanban(board) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!board) {
        return null;
    }

    const edges = markScrollEdges(board);
    const onKeyDown = event => {
        const enter = event.key === 'Enter' && !event.ctrlKey && !event.metaKey && !event.altKey && !event.shiftKey;
        if ((enter || event.key === ' ') && event.target.matches?.('.tb-kanban__body')) {
            event.preventDefault();
        }
    };
    board.addEventListener('keydown', onKeyDown);
    return keepHandle(board, {
        dispose() {
            edges?.dispose();
            board.removeEventListener('keydown', onKeyDown);
        },
    });
}
