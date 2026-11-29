// A browser would open a file dropped on a disabled or read-only field and leave the page, so the drop is refused.
const refuseDrop = event => {
    // A drag can target the text of the zone's prompt, which isn't an element.
    const element = event.target.closest ? event.target : event.target.parentElement;
    if (element?.closest('[data-part="zone"]')?.querySelector(':scope > input:disabled')) {
        event.preventDefault();
        event.dataTransfer.dropEffect = 'none';
    }
};

document.addEventListener('dragover', refuseDrop);
document.addEventListener('drop', refuseDrop);

// A browser opens a file picker only shortly after a user's click or key press.
// The value is emptied first, so choosing the same file again still reports a change.
export function openPicker(input) {
    if (!input) {
        return;
    }

    input.value = '';
    input.click();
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
