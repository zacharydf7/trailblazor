// Where a drag over a row of a tree view or a tree grid drops, given how far down the row the pointer is, from 0 to 1,
// the row after it and the places the tree allows, as its data-move-positions lists them; a tree view's row can have a
// list of its own. The edges go before and after the row and the rest into it; without Inside the halves go before and
// after it, and a single place takes the whole row. Returns the row the drop marks and its place, or null when there's
// no drop.
export function treeDrop(row, next, at, treePlaces) {
    const places = placesOf(row, treePlaces);
    if (places.length === 0) {
        return null;
    }

    const edge = places.includes('inside') ? 0.25 : 0.5;
    const position = places.includes('before') && at < edge ? 'Before'
        : places.includes('after') && at >= 1 - edge ? 'After'
            : places.includes('inside') ? 'Inside' : places.includes('before') ? 'Before' : 'After';
    // Below an open row is above its first child, so the drop goes there, or into the row when Before isn't allowed.
    // An After drop there would land below all of its children, away from the line, so without Inside there is none.
    if (position !== 'After' || row.getAttribute('aria-expanded') !== 'true' || !next || level(next) <= level(row)) {
        return { row, position };
    }

    return placesOf(next, treePlaces).includes('before') ? { row: next, position: 'Before' }
        : places.includes('inside') ? { row, position: 'Inside' } : null;
}

// Below the last row of an open row's branch, how far in from the row's edge the pointer is picks the level an After
// drop goes to: after the row itself, or after an open row whose branch it ends, so a drop can land past an open row's
// rows. Returns the drop as given, or one After that open row, with the row its line shows on and the line's level.
export function outerDrop(drop, rows, x, treePlaces) {
    const row = drop?.row;
    const at = rows.indexOf(row);
    const lowest = at + 1 < rows.length ? level(rows[at + 1]) : 1;
    if (drop?.position !== 'After' || level(row) <= lowest) {
        return drop;
    }

    const style = getComputedStyle(row);
    const box = row.getBoundingClientRect();
    const indent = parseFloat(style.paddingInlineStart) / (level(row) - 1);
    const across = style.direction === 'rtl' ? box.right - x : x - box.left;
    const wanted = Math.max(lowest, Math.min(level(row), Math.floor(across / indent) + 1));
    const open = rows.slice(0, at).findLast(other => level(other) === wanted);
    return wanted === level(row) || !open || !placesOf(open, treePlaces).includes('after') ? drop
        : { row: open, position: 'After', line: row, level: wanted - 1 };
}

const level = element => Number(element.getAttribute('aria-level'));

const placesOf = (element, treePlaces) =>
    (element.dataset.movePositions ?? treePlaces ?? '').split(' ').filter(Boolean);
