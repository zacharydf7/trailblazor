import { textBlob } from './dotnet-call.js';

// The clipboard's text, empty where the browser won't share it: the user refused, the page isn't secure, or the browser
// has no clipboard to read.
export async function readClipboard() {
    try {
        return textBlob(await navigator.clipboard.readText());
    } catch {
        return textBlob('');
    }
}
