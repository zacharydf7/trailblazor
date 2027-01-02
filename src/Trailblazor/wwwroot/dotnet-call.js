import { replacingCircuit } from './handles.js';

// Calls a .NET method from a script. Once the circuit is gone, as when the server has dropped it, Blazor rejects every
// call, and as the page resumes on a new circuit, that one rejects an old script's. Either is dropped quietly instead
// of becoming an error in the page; any other failure still shows.
export function callDotNet(target, method, ...args) {
    return target.invokeMethodAsync(method, ...args).catch(error => {
        if (!circuitGone(error) && !replacingCircuit) {
            throw error;
        }
    });
}

// Reports a popup's opens and closes to .NET. Each toggle is checked against what the server last knew, since a popup
// that code opens and that closes before its toggle event runs gets a single toggle, from closed to closed.
export function createToggleReports(target) {
    let known = false;
    let waiting = 0;
    return {
        report(open) {
            if (open === known) {
                return;
            }

            known = open;
            if (target) {
                waiting++;
                callDotNet(target, 'OnToggle', open).finally(() => waiting--);
            }
        },
        // The server opened or closed the popup. A report still on its way may reach the server after that and undo it,
        // so what the server knows isn't certain, and the next toggle is reported whatever it is.
        setByServer(open) {
            known = waiting ? null : open;
        },
    };
}

// Keeps each part's text, in JSON, under Blazor Server's default 32 KB message limit, with room for the rest of the
// message.
const mostBytes = 24000;
// The most bytes a UTF-16 unit can take in UTF-8 JSON. A quote mark or backslash takes 2, a control character 6, and so
// does a surrogate half, which JSON escapes when it stands alone.
const jsonBytes = code => code < 0x20 || (code >= 0xd800 && code <= 0xdfff) ? 6 : code === 0x22 || code === 0x5c ? 2
    : code < 0x80 ? 1 : code < 0x800 ? 2 : 3;

// A text in parts that each fit in a message, as { text, starts, continues }, with starts true on the first and
// continues on all but the last. A part never ends between the two halves of a surrogate pair, which JSON can't carry
// apart.
export function* textParts(text) {
    for (let start = 0, continues = true; continues;) {
        let end = start;
        for (let bytes = 0; end < text.length && bytes + jsonBytes(text.charCodeAt(end)) <= mostBytes; end++) {
            bytes += jsonBytes(text.charCodeAt(end));
        }

        continues = end < text.length;
        end -= continues && /[\ud800-\udbff]/.test(text[end - 1]) ? 1 : 0;
        yield { text: text.slice(start, end), starts: start === 0, continues };
        start = end;
    }
}

// A text of any length for .NET to read with InvokeTextAsync. Blazor can't stream an empty Blob, or null, so this one
// starts with a byte order mark.
export const textBlob = text => new Blob(['\uFEFF', text]);

const circuitGone = error =>
    /The circuit associated with this dispatcher is no longer available/.test(error?.message ?? '');
