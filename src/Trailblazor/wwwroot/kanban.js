import { markScrollEdges } from './scroll-edges.js';
import { keepHandle } from './handles.js';

// Marks the sides of the board that have more columns past them, which the board fades. Space on a card's body selects
// or opens the card, so it doesn't scroll the page too.
export function attachKanban(board) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!board) {
        return null;
    }

    const edges = markScrollEdges(board);
    const onKeyDown = event => {
        if (event.key === ' ' && event.target.matches?.('.tb-kanban__body')) {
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
