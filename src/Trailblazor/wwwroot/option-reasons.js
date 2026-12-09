// The keys pass over a disabled option, unless it says why it's off, so a screen reader can read the reason. Choosing
// one does nothing.
const movable = '[role="option"]:is(:not([aria-disabled="true"]), :has(> [data-part="reason"])):not([hidden])';

export const movableOptions = list => [...list.querySelectorAll(movable)];

export const canMoveTo = option => option.matches(movable);

// The text an option is found by, which leaves out the reason it's off, and Blazor's comments.
export const textOf = option => option.dataset.text || [...option.childNodes]
    .filter(node => node.nodeName !== '#comment' && node.dataset?.part !== 'reason')
    .map(node => node.textContent).join('');
