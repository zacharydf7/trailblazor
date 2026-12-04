import { findById } from './pages.js';
import { focusCheckbox, focusRadio } from './field.js';

// A field only marked Invalid has no message to fix, so focus goes to the first one an error message describes: the
// whole error, or one of its messages, as each box of a date range names its own.
const errorOrMessage = '[data-part="error"], [data-part="error"] > [data-part="message"]';
const describedByError = field => (field.getAttribute('aria-describedby') ?? '').split(/\s+/)
    .some(id => field.ownerDocument.getElementById(id)?.matches(errorOrMessage));

// A radio or checkbox group marks its fieldset invalid, which can't take focus, so the input its FocusAsync picks does.
export function focusFirstError(id) {
    const field = /** @type {HTMLElement[]} */ ([...(findById(id)?.querySelectorAll('[aria-invalid="true"]') ?? [])])
        .find(describedByError);
    if (!field?.matches('fieldset')) {
        field?.focus();
    } else if (field.querySelector('input[type=radio]')) {
        focusRadio(field, false);
    } else {
        focusCheckbox(field, false);
    }
}
