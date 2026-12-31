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

// On .NET 11, Blazor's script checks a static form in the browser and puts each field's message in an element the
// server leaves empty. This gives the field, that element and the form's summary the look and the markup the server
// gives them for the same mistake. What the server rendered steps aside but stays in the page, since the answer to an
// enhanced post updates those nodes in place. It runs after a 'check', a 'reset' or an 'answer', and returns the
// messages the script shows, in the page's order.
function showChecks(form, after) {
    const found = [];
    // An app's own ValidationMessage has data-valmsg-for too, and Blazor's script does all it needs.
    for (const check of form.querySelectorAll('.tb-field__error[data-valmsg-for]')) {
        const input = form.querySelector(`[name="${CSS.escape(check.dataset.valmsgFor)}"]`);
        const field = check.closest('.tb-field');
        const error = field.querySelector('.tb-field__error:not([data-valmsg-for])');
        const status = field.querySelector('.tb-field__status');
        // Blazor's script puts one of these class names on each input it checks, and on all of them when an answer
        // brings other rules, which says nothing about what the server found.
        if (error && (after === 'reset' || after === 'check' && input.matches('.valid, .invalid'))) {
            stepAside(error);
        }

        if (status && (after === 'reset' || !check.hidden)) {
            stepAside(status);
        }

        const aside = [error, status].filter(part => part?.hidden).map(part => part.id);
        const describing = (input.getAttribute('aria-describedby') ?? '').split(' ')
            .filter(id => !aside.includes(id)).join(' ');
        if (describing) {
            input.setAttribute('aria-describedby', describing);
        } else {
            input.removeAttribute('aria-describedby');
        }

        // An app's stylesheet, such as the one in Blazor's templates, may color what has these.
        input.classList.remove('valid', 'invalid', 'modified');
        check.classList.remove('validation-message');
        if (check.hidden) {
            delete check.dataset.part;
        } else {
            // Plain text is a message Blazor's script has just written.
            if (!check.firstElementChild) {
                const message = document.createElement('div');
                message.dataset.part = 'message';
                const icon = /** @type {HTMLTemplateElement} */ (field.querySelector('template[data-tb-error-icon]'));
                message.append(icon?.content.cloneNode(true) ?? '', check.textContent);
                check.replaceChildren(message);
            }

            check.dataset.part = 'error';
            found.push({ text: check.textContent.trim(), id: input.id });
        }

        const invalid = 'invalid' in check.dataset || !check.hidden || Boolean(error && !error.hidden);
        field.classList.toggle('tb-field--invalid', invalid);
        if (invalid) {
            input.setAttribute('aria-invalid', 'true');
        } else {
            input.removeAttribute('aria-invalid');
        }
    }

    for (const checks of /** @type {NodeListOf<HTMLElement>} */ (form.querySelectorAll('[data-tb-checks]'))) {
        const rendered = checks.previousElementSibling;
        stepAside(rendered);
        showItems(checks, inFieldOrder(form, [...found, ...left(rendered)]).map(summaryItem));
        checks.dataset.part = 'list';
        checks.hidden = false;
        checks.parentElement.hidden = checks.children.length === 0;
    }

    return found;
}

function stepAside(element) {
    element.hidden = true;
    for (const part of [element, ...element.querySelectorAll('[data-part]')]) {
        part.removeAttribute('data-part');
    }
}

// What the last post found in the fields Blazor's script hasn't checked since, or in the form as a whole.
function left(list) {
    return [...list.children].map(item => ({
        text: item.textContent.trim(),
        id: item.querySelector('a')?.getAttribute('href').split('#')[1],
    })).filter(({ id }) => !id || !document.getElementById(id)?.closest('.tb-field')
        ?.querySelector('.tb-field__error[hidden]:not([data-valmsg-for])'));
}

// A message that belongs to no field goes last, as in the server's list.
function inFieldOrder(form, messages) {
    const ids = [...form.querySelectorAll('[id]')].map(element => element.id);
    const place = ({ id }) => id ? ids.indexOf(id) : ids.length;
    return messages.sort((one, other) => place(one) - place(other));
}

// An item that stays is left alone, since a press may have started on its link.
function showItems(list, items) {
    const wanted = items.map(item => item.outerHTML);
    [...list.children].filter(item => !wanted.includes(item.outerHTML)).forEach(item => item.remove());
    items.forEach((item, index) => {
        const next = list.children[index];
        if (next?.outerHTML !== wanted[index]) {
            list.insertBefore(item, next ?? null);
        }
    });
}

function summaryItem({ text, id }) {
    const item = document.createElement('li');
    item.className = 'tb-validation-summary__item';
    item.dataset.part = 'item';
    if (!id) {
        item.textContent = text;
        return item;
    }

    const link = document.createElement('a');
    link.className = 'tb-validation-summary__link';
    link.dataset.part = 'link';
    link.href = `${location.href.split('#')[0]}#${id}`;
    link.textContent = text;
    item.append(link);
    return item;
}

// Blazor's script raises validationcomplete once it has checked a submit. It listens to an edit on the input itself, so
// it has checked that too by the time the event gets here, and it clears its messages a moment after a reset.
for (const type of ['change', 'input', 'validationcomplete', 'reset']) {
    document.addEventListener(type, event => {
        const form = /** @type {Element} */ (event.target).closest?.('form.tb-form[data-tb-static]');
        if (form && type === 'reset') {
            setTimeout(() => showChecks(form, 'reset'));
        } else if (form) {
            const [first] = showChecks(form, 'check');
            // Blazor's script focuses the first by its rules, which come in the order the fields rendered.
            if (type === 'validationcomplete' && first) {
                focusField(document.getElementById(first.id));
            }
        }
    });
}

// A page the browser brings back from its cache keeps the marks of the post that left it.
window.addEventListener('pageshow', event => {
    if (event.persisted) {
        clearMarks();
    }
});

// Moves the messages the page came with to the list that changes with the checks, before anyone can press one. Enhanced
// navigation calls this again.
export function showEachFormsChecks(after = 'answer') {
    for (const form of document.querySelectorAll('form.tb-form[data-tb-static]')) {
        showChecks(form, after);
    }
}

// A post that fails validation renders the form with data-tb-focus-error, so its first error takes focus as the page
// loads, and again after each enhanced navigation, which calls this. The form's id is read as its attribute, since a
// field named id would stand in for form.id.
export function focusMarkedForms() {
    for (const form of document.querySelectorAll('form[data-tb-focus-error]')) {
        form.removeAttribute('data-tb-focus-error');
        focusFirstError(form.getAttribute('id'));
    }
}

// Blazor's script may have checked a form before this script loaded.
showEachFormsChecks('check');
focusMarkedForms();
