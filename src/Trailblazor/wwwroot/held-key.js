// A key still held as focus moves would go on to press whatever gets the focus: a held Enter that opened a confirmation
// would answer it. The first key pressed afresh ends this.
const onKeyDown = event => {
    if (event.repeat) {
        event.preventDefault();
        event.stopPropagation();
    } else {
        event.currentTarget.removeEventListener('keydown', onKeyDown, true);
    }
};

// Makes the key held now, if any, do nothing in this window until it's let go.
export const ignoreHeldKey = page => page.addEventListener('keydown', onKeyDown, true);
