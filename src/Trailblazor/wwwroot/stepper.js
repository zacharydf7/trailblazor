// The steps' positions in the page, as indexes into `items`, for a stepper that only knows the order they registered in.
// Blazor passes null for an element that was removed before this call arrived, and those go last.
export function orderOf(items) {
    return items.map((_, index) => index).sort((a, b) => {
        if (!items[a] || !items[b]) {
            return items[a] ? -1 : items[b] ? 1 : 0;
        }

        return items[a].compareDocumentPosition(items[b]) & Node.DOCUMENT_POSITION_FOLLOWING ? -1 : 1;
    });
}
