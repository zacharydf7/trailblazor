import { findById } from './pages.js';
import { focusCheckbox, focusRadio } from './field.js';

// A field only marked Invalid has no message to fix, so focus goes to the first one an error message describes: the
// whole error, or one of its messages, as each box of a date range names its own.
const errorOrMessage = '[data-part="error"], [data-part="error"] > [data-part="message"]';
const errorsOf = field => (field.getAttribute('aria-describedby') ?? '').split(/\s+/)
    .map(id => field.ownerDocument.getElementById(id)).filter(part => part?.matches(errorOrMessage));
const describedByError = field => errorsOf(field).length > 0;
const errorText = field => errorsOf(field).map(error => error.innerText).join(' ').replace(/\s+/g, ' ').trim();

// A radio or checkbox group's fieldset can't take focus, so the input its FocusAsync picks does.
export function focusField(field) {
    if (!field?.matches('fieldset')) {
        field?.focus();
    } else if (field.querySelector('input[type=radio]')) {
        focusRadio(field, false);
    } else {
        focusCheckbox(field, false);
    }
}

// Returns the field's message when focus was already in it, since a screen reader then has nothing new to read.
export function focusFirstError(id) {
    const field = /** @type {HTMLElement[]} */ ([...(findById(id)?.querySelectorAll('[aria-invalid="true"]') ?? [])])
        .find(describedByError);
    const message = field?.matches(':focus-within') ? errorText(field) : null;
    focusField(field);
    return message;
}
