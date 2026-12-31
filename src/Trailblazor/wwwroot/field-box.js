// The whole box of a text field acts as its text box, as a native input's own padding does, and a tree select's box
// focuses its trigger without opening it. A select's own script opens it on a press anywhere in its box. The JS
// initializer imports this at startup, so static pages are covered too.
const interactive = 'a[href], button, input, select, textarea, label, summary, [tabindex], [popover]';

document.addEventListener('mousedown', event => {
    const target = /** @type {Element} */ (event.target);
    const box = target.closest?.('[data-part="control"]');
    // Only what is pressed inside the box counts: something around the field can take the focus too, as a tab's
    // panel does.
    const pressed = target.closest?.(interactive);
    if (!box || event.button !== 0 || (pressed && box.contains(pressed))) {
        return;
    }

    // A field's End can hold fields with boxes of their own.
    /** @type {NodeListOf<HTMLElement>} */
    const inputs = box.querySelectorAll('input.tb-field__input, textarea.tb-field__input, button.tb-field__input');
    const input = [...inputs].find(each => each.closest('[data-part="control"]') === box);
    if (input && !input.matches(':disabled')) {
        // The press's default action runs after this handler and would take focus back off the input.
        event.preventDefault();
        input.focus();
    }
});
