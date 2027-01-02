import { isComposing } from './composing.js';
import { callDotNet } from './dotnet-call.js';
import { firstFocusable, firstTabbable, followFocus } from './focus-scope.js';
import { keepHandle } from './handles.js';
import { focusIsAround } from './pointer-origin.js';

const textEntry = 'input:not([type="hidden"]), textarea, select, [contenteditable]:not([contenteditable="false"])';

// While editing, Enter saves and Escape cancels. Both are kept from the page, so a form around the editor doesn't
// submit and a dialog around it doesn't close.
export function attachInPlaceEditor(root, events) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!root) {
        return null;
    }

    const onKeyDown = event => {
        if (!event.target.closest('[data-part="editor"]') || event.defaultPrevented || isComposing(event)) {
            return;
        }

        if (event.key === 'Escape') {
            event.preventDefault();
            event.stopPropagation();
            callDotNet(events, 'OnCancel');
        } else if (event.key === 'Enter' && !event.shiftKey && !event.altKey && !event.ctrlKey && !event.metaKey
            && !event.target.matches('textarea, button, [contenteditable="true"]')) {
            event.preventDefault();
            // A field commits its text on change, which Enter would have raised, so raise it for the draft to hold it.
            if (event.target.matches('input, select')) {
                event.target.dispatchEvent(new Event('change', { bubbles: true }));
            }

            callDotNet(events, 'OnSave');
        }
    };
    root.addEventListener('keydown', onKeyDown);
    const focus = followFocus(root);
    const movedOn = () => !root.contains(root.ownerDocument.activeElement) && !focusIsAround(root);
    root.dataset.ready = '';

    return keepHandle(root, {
        // The first control takes focus, so typing starts at once. Where a tree or grid keeps every control out of the
        // tab order, the field's text entry takes it, not a button the field keeps out of Tab, such as a step button.
        focusEditor() {
            const editor = root.querySelector('[data-part="editor"]');
            const first = editor
                && (firstTabbable(editor) ?? firstFocusable(editor, textEntry) ?? firstFocusable(editor));
            first?.focus();
            first?.select?.();
        },
        // Whether the user has moved focus on to another control, such as during a slow save.
        movedOn,
        // The value takes focus after a save or a cancel. In Safari, pressing either button has already taken focus out
        // of the editor.
        focusDisplay() {
            if (!movedOn()) {
                root.querySelector('[data-part="display"]')?.focus();
            }
        },
        // When the app closes the editor, focus inside it is lost, so the value takes it. Focus elsewhere stays there.
        focusDisplayIfLost() {
            const display = root.querySelector('[data-part="display"]');
            if (display && focus.lost()) {
                focus.move(display);
            }
        },
        dispose() {
            focus.dispose();
            root.removeEventListener('keydown', onKeyDown);
        },
    });
}
