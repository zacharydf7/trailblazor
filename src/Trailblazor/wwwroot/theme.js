import { callDotNet } from '../Trailblazor.Primitives/dotnet-call.js';

// The theme lives on <html>, which Blazor doesn't render; theme-head.js puts a remembered one back on the next visit.
const root = document.documentElement;
const dark = matchMedia('(prefers-color-scheme: dark)');

export function read() {
    return [root.dataset.tbTheme ?? null, root.dataset.tbPalette ?? null, root.dataset.tbDensity ?? null,
        dark.matches ? 'dark' : 'light'];
}

// Tells the theme service whether the device is set to dark now and whenever it switches, until disposed.
export function watch(listener) {
    const changed = () => callDotNet(listener, 'OnChange', dark.matches);
    dark.addEventListener('change', changed);
    changed();
    return { dispose: () => dark.removeEventListener('change', changed) };
}

export function apply(name, value, remember) {
    root.dataset[name] = value;
    (globalThis.trailblazorTheme ??= {})[name] = value;

    if (!remember) {
        return;
    }

    try {
        localStorage.setItem(`trailblazor.${name}`, value);
    } catch {
        // Storage can be off, as in a private window; the choice then lasts until the page reloads.
    }
}
