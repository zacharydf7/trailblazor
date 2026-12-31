import { focusField, focusFirstError } from './form.js';

// On a static page there's no circuit to set the submit button's Loading, so a post marks it busy here, and a second
// submit is dropped while the first is on its way. An enhanced post's answer updates the page in place to what the
// server rendered, which takes off the marks' attributes. On a page with an interactive part, Blazor updates only the
// nodes the server rendered: the content added here stays, and the label's own text is updated while it's off the page.

// The marked forms and buttons, each button with the nodes its loading label replaced.
const marked = new Map();
let clearing = null;

function clearMarks() {
    for (const element of marked.keys()) {
        delete element.dataset.tbSubmitting;
        if (element.matches('button')) {
            element.removeAttribute('aria-busy');
            element.removeAttribute('aria-disabled');
            element.classList.remove('tb-button--loading-label');
        }
    }

    forgetMarks();
}

// An enhanced post's answer has set the attributes, so clearing those too would strip a busy or disabled state the
// answer rendered. Once Blazor has taken the spinner off itself, the label is the answer's too.
export function forgetMarks() {
    clearTimeout(clearing);
    for (const [element, words] of marked) {
        const spinner = element.querySelector(':scope > [data-part="spinner"][data-tb-added]');
        spinner?.remove();
        if (spinner && words) {
            element.querySelector(':scope > [data-part="label"]')?.replaceChildren(...words);
        }
    }

    marked.clear();
}

function mark(form, button) {
    form.dataset.tbSubmitting = '';
    marked.set(form, null);
    if (button?.matches('.tb-button') && button.getAttribute('aria-busy') !== 'true'
        && button.getAttribute('aria-disabled') !== 'true') {
        button.dataset.tbSubmitting = '';
        button.setAttribute('aria-busy', 'true');
        button.setAttribute('aria-disabled', 'true');
        const spinner = document.createElement('span');
        spinner.dataset.part = 'spinner';
        spinner.dataset.tbAdded = '';
        spinner.className = 'tb-button__spinner';
        button.prepend(spinner);
        const label = /** @type {HTMLElement} */ (button.querySelector(':scope > [data-loading-label]'));
        marked.set(button, label && [...label.childNodes]);
        if (label) {
            button.classList.add('tb-button--loading-label');
            label.textContent = label.dataset.loadingLabel;
        }
    }

    // A post that leaves the page in place, such as one the user stops or one answered with a download, clears its
    // marks after 10 seconds.
    clearTimeout(clearing);
    clearing = setTimeout(clearMarks, 10000);
}

// Listening in the capture phase, ahead of Blazor, lets a second submit be dropped before Blazor sends an enhanced
// one; Blazor ignores a submit that's already canceled.
document.addEventListener('submit', event => {
    // A button that's off but kept focusable, as with a DisabledReason, has no disabled attribute to stop its post.
    if (event.submitter?.matches('.tb-button[aria-disabled="true"]')) {
        event.preventDefault();
        return;
    }

    const form = /** @type {HTMLFormElement} */ (event.target);
    if (event.defaultPrevented || !form.matches?.('form.tb-form[data-tb-static]')) {
        return;
    }

    if ('tbSubmitting' in form.dataset) {
        event.preventDefault();
        return;
    }

    // A post into another window leaves this page as it is. The form's own attribute is read, since a field named
    // target would stand in for form.target.
    const target = /** @type {HTMLButtonElement} */ (event.submitter)?.formTarget || form.getAttribute('target');
    if (target && target !== '_self') {
        return;
    }

    // Marked once the event is over, so a listener after this one can still cancel a native post. Blazor cancels the
    // native post of a form it enhances and sends the form itself, so that post is marked too, but only when the submit
    // got past the form's own listeners uncanceled; otherwise Blazor sends nothing. A cancel from an ancestor's listener
    // comes after that check, so its post is marked until the 10-second clear.
    const enhanced = ['', 'true'].includes(form.getAttribute('data-enhance')?.toLowerCase());
    let blazorSends = false;
    form.addEventListener('submit', reached => { blazorSends = !reached.defaultPrevented; }, { once: true });
    setTimeout(() => {
        if (!event.defaultPrevented || enhanced && blazorSends) {
            mark(form, event.submitter);
        }
    });
}, { capture: true });

// Following a validation summary's link focuses the field, as on an interactive page. Blazor would only scroll to it,
// which it still does for a field that can't take focus.
document.addEventListener('click', event => {
    const link = /** @type {Element} */ (event.target).closest?.('.tb-validation-summary__link');
    if (link?.closest('form.tb-form[data-tb-static]')) {
        const field = document.getElementById(link.getAttribute('href').split('#')[1]);
        focusField(field);
        if (field?.matches(':focus-within')) {
            event.preventDefault();
        }
    }
}, true);

// A page the browser brings back from its cache keeps the marks of the post that left it.
window.addEventListener('pageshow', event => {
    if (event.persisted) {
        clearMarks();
    }
});

// A post that fails validation renders the form with data-tb-focus-error, so its first error takes focus as the page
// loads, and again after each enhanced navigation, which calls this. The form's id is read as its attribute, since a
// field named id would stand in for form.id.
export function focusMarkedForms() {
    for (const form of document.querySelectorAll('form[data-tb-focus-error]')) {
        form.removeAttribute('data-tb-focus-error');
        focusFirstError(form.getAttribute('id'));
    }
}

focusMarkedForms();
