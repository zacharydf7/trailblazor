import { createAnchoredPosition } from './anchored-position.js';
import { callDotNet } from './dotnet-call.js';
import { keepHandle } from './handles.js';
import { focusIsAround } from './pointer-origin.js';

// An AI prompt's keys: Enter in the box generates, Shift+Enter starts a new line, and Escape stops a response while it
// streams. A suggestion puts focus back in the box, ready to change it. An inline prompt is a popover over its field,
// which .NET opens and closes with setOpen; events hears when the user closes it: Escape while nothing streams, a press
// outside it, or the focus leaving it.
export function createAiPrompt(root, events) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!root) {
        return null;
    }

    const page = root.ownerDocument;
    const inline = root.hasAttribute('popover');
    const box = root.querySelector(':scope > [data-part=composer] [data-part=input]');
    const generate = () => root.querySelector(':scope > [data-part=composer] [data-part=generate]');
    const trigger = () => root.parentElement?.querySelector(`[aria-controls="${root.id}"]`);
    const isOpen = () => root.matches(':popover-open');
    const close = () => callDotNet(events, 'OnClose');
    let position = null;

    function onKeyDown(event) {
        if (event.key === 'Escape') {
            if (root.hasAttribute('data-generating')) {
                event.preventDefault();
                generate().click();
            } else if (inline) {
                // Only the prompt closes: nothing around its field, such as a dialog, hears the key.
                event.preventDefault();
                event.stopPropagation();
                close();
            }

            return;
        }

        // keyCode 229 is a key that an input method editor is still composing into a character.
        if (event.key === 'Enter' && event.target === box && !event.shiftKey && !event.isComposing
            && event.keyCode !== 229) {
            event.preventDefault();
            // An inline prompt has no form, and its field may be in one of the app's.
            if (!inline) {
                box.form.requestSubmit();
            } else if (!root.hasAttribute('data-generating')) {
                generate().click();
            }
        }
    }

    function onClick(event) {
        if (event.target.closest('[data-part=suggestion]')) {
            box.focus();
        }
    }

    const onPress = event => {
        if (isOpen() && !root.contains(event.target) && !trigger()?.contains(event.target)) {
            close();
        }
    };
    // Focus moving anywhere but the prompt and its button closes it, as tabbing out either way does, so it doesn't
    // cover what the focus moves to (WCAG 2.4.11) or work on text changed meanwhile. In Safari a press on its button
    // can focus something around both, and the button's click then closes it.
    const onFocusIn = event => {
        if (isOpen() && !root.contains(event.target) && event.target !== trigger() && !focusIsAround(root)) {
            close();
        }
    };
    // Escape on the button closes the prompt too, and the focus stays on the button. Preventing the default keeps a
    // dialog around it from closing on the same Escape, while the button's tooltip still hears it and hides.
    const onTriggerKeyDown = event => {
        if (event.key === 'Escape' && isOpen() && event.target === trigger()) {
            event.preventDefault();
            close();
        }
    };

    root.addEventListener('keydown', onKeyDown);
    root.addEventListener('click', onClick);
    if (inline) {
        page.addEventListener('pointerdown', onPress, true);
        page.addEventListener('focusin', onFocusIn);
        page.addEventListener('keydown', onTriggerKeyDown, true);
    }

    return keepHandle(root, {
        // editor is a rich text editor's script, whose held selection the panel opens against; without it, the panel
        // opens against the field's box.
        setOpen(open, editor) {
            if (open === isOpen()) {
                return;
            }

            if (open) {
                root.showPopover();
                const anchor = editor?.area ?? root.closest('[data-part="control"]');
                position = createAnchoredPosition(root, anchor,
                    { side: 'Bottom', align: 'Start', offset: 4, box: editor ? () => editor.heldBox() : null });
                box.focus();
                return;
            }

            position?.dispose();
            position = null;
            // Focus in the panel goes back to the button that opened it; the browser would leave it nowhere. So does
            // focus no control has: the focused button was removed, or a press landed beside every control.
            if (root.contains(page.activeElement) || focusIsAround(root)) {
                trigger()?.focus();
            }

            root.hidePopover();
        },
        dispose() {
            position?.dispose();
            root.removeEventListener('keydown', onKeyDown);
            root.removeEventListener('click', onClick);
            page.removeEventListener('pointerdown', onPress, true);
            page.removeEventListener('focusin', onFocusIn);
            page.removeEventListener('keydown', onTriggerKeyDown, true);
        },
    });
}
