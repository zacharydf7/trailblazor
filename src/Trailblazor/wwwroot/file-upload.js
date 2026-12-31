import { frontModal } from './dialog.js';

// A drag can target the text of the zone's prompt, which isn't an element.
const elementOf = event => event.target.closest ? event.target : event.target.parentElement;

// A browser would open a file dropped on a disabled or read-only field and leave the page, so the drop is refused.
const refuseDrop = event => {
    if (elementOf(event)?.closest('[data-part="zone"]')?.querySelector(':scope > input:disabled')) {
        event.preventDefault();
        event.dataTransfer.dropEffect = 'none';
    }
};

document.addEventListener('dragover', refuseDrop);
document.addEventListener('drop', refuseDrop);

// A selector that isn't valid finds nothing, like one for an element that isn't around this one.
const closest = (element, selector) => {
    try {
        return element.closest(selector);
    } catch {
        return null;
    }
};

// A field that isn't showing, or that a modal dialog covers, takes no drops.
const isInReach = input => {
    const page = input.ownerDocument;
    const modal = frontModal(page) ?? [...page.querySelectorAll('dialog:modal')].at(-1);
    return input.checkVisibility() && !input.closest('[inert]') && (!modal || modal.contains(input));
};

// The innermost area around an element that hands its drops to a field, and that field's input. Of the fields that
// share an area, the first enabled one takes them.
const areaAt = element => {
    let found = null;
    for (const input of element.ownerDocument.querySelectorAll('input[data-drop-target]')) {
        const area = closest(element, input.dataset.dropTarget);
        const isBetter = !found || (area === found.area ? found.input.disabled : found.area.contains(area));
        if (area && isBetter && isInReach(input)) {
            found = { area, input };
        }
    }

    return found;
};

let marked = null;
const mark = area => {
    if (area !== marked) {
        marked?.removeAttribute('data-tb-drop-area');
        area?.setAttribute('data-tb-drop-area', '');
        marked = area;
    }
};

// A file dropped beside a zone goes to the field its area belongs to. Elsewhere on a page with a zone it's refused,
// since the browser would open it and leave the page. These listeners are on the window so they run last: anything else
// that takes the file has already prevented the default, even a Blazor handler, since Blazor listens on the document.
// An image dragged off a page counts as a file too, but also carries HTML.
const takeDrop = event => {
    const element = elementOf(event);
    const types = event.dataTransfer?.types ?? [];
    if (event.defaultPrevented || !types.includes('Files') || types.includes('text/html') || !element
        || element.closest('input[type="file"]')) {
        mark(null);
        return;
    }

    const found = areaAt(element);
    if (!found && !element.ownerDocument.querySelector('.tb-file-upload__zone')) {
        return;
    }

    // A browser lets editable content take a drop without a say in dragover, so an editor may only listen for the drop.
    if (!found && event.type === 'dragover' && element.isContentEditable) {
        mark(null);
        return;
    }

    event.preventDefault();
    const takes = found && !found.input.disabled;
    if (event.type === 'dragover') {
        event.dataTransfer.dropEffect = takes ? 'copy' : 'none';
        mark(takes ? found.area : null);
        return;
    }

    mark(null);
    if (takes) {
        found.input.files = event.dataTransfer.files;
        found.input.dispatchEvent(new Event('change', { bubbles: true }));
    }
};

window.addEventListener('dragover', takeDrop);
window.addEventListener('drop', takeDrop);
window.addEventListener('dragleave', event => {
    // The drag has left the window.
    if (!event.relatedTarget) {
        mark(null);
    }
});

// A browser opens a file picker only shortly after a user's click or key press.
// The value is emptied first, so choosing the same file again still reports a change.
export function openPicker(input) {
    if (!input) {
        return;
    }

    input.value = '';
    input.click();
}

// A removed file's button takes focus with it, unless the user has moved on by the time the file is gone.
export function focusIfLost(input) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!input) {
        return;
    }

    const page = input.ownerDocument;
    if (!page.activeElement || page.activeElement === page.body) {
        input.focus();
    }
}

// Blazor's InputFile gives the input a new file map for each choice and adds each file to it before .NET hears of the
// choice. A field that adds to its list copies the earlier files into each new map, and one that takes a folder names
// each file by its path in the folder, which .NET then reads as the file's name. File ids never repeat.
export function trackFiles(input, keepEarlier, folder) {
    if (!input) {
        return;
    }

    // The entry itself is renamed, since it's the one InputFile sends to .NET.
    const named = map => !folder ? map : new Proxy(map, {
        set(target, id, entry) {
            if (entry.blob?.webkitRelativePath) {
                entry.name = entry.blob.webkitRelativePath;
            }

            target[id] = entry;
            return true;
        },
    });
    let files = input._blazorFilesById ?? {};
    Object.defineProperty(input, '_blazorFilesById', {
        configurable: true,
        get: () => files,
        set: map => files = keepEarlier ? Object.assign(named(map), files) : named(map),
    });
    input.tbForgetEarlierFiles = () => files = {};
}

// A browser reports no change for the file an input already holds, so a cleared field lets it go.
export function clearPicker(input, forgetEarlier) {
    if (input) {
        input.value = '';
        if (forgetEarlier) {
            input.tbForgetEarlierFiles?.();
        }
    }
}
