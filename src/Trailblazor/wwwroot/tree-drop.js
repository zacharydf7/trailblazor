// Where a drag over a row of a tree view or a tree grid drops, given how far down the row the pointer is, from 0 to 1,
// the row after it and the places the tree allows, as its data-move-positions lists them; a tree view's row can have a
// list of its own. The edges go before and after the row and the rest into it; without Inside the halves go before and
// after it, and a single place takes the whole row. Returns the row the drop marks and its place, or null when there's
// no drop.
export function treeDrop(row, next, at, treePlaces) {
    const placesOf = element => (element.dataset.movePositions ?? treePlaces ?? '').split(' ').filter(Boolean);
    const places = placesOf(row);
    if (places.length === 0) {
        return null;
    }

    const edge = places.includes('inside') ? 0.25 : 0.5;
    const position = places.includes('before') && at < edge ? 'Before'
        : places.includes('after') && at >= 1 - edge ? 'After'
            : places.includes('inside') ? 'Inside' : places.includes('before') ? 'Before' : 'After';
    // Below an open row is above its first child, so the drop goes there, or into the row when Before isn't allowed.
    // An After drop there would land below all of its children, away from the line, so without Inside there is none.
    const level = element => Number(element.getAttribute('aria-level'));
    if (position !== 'After' || row.getAttribute('aria-expanded') !== 'true' || !next || level(next) <= level(row)) {
        return { row, position };
    }

    return placesOf(next).includes('before') ? { row: next, position: 'Before' }
        : places.includes('inside') ? { row, position: 'Inside' } : null;
}
