import { callDotNet } from './dotnet-call.js';
import { keepPageHandle } from './handles.js';

// The theme lives on <html>, which Blazor doesn't render; theme-head.js puts a remembered one back on the next visit.
const root = document.documentElement;
const dark = matchMedia('(prefers-color-scheme: dark)');

export function read() {
    return [root.dataset.tbTheme ?? null, root.dataset.tbPalette ?? null, root.dataset.tbDensity ?? null,
        dark.matches ? 'dark' : 'light'];
}

// Tells the theme service whether the device is set to dark now and whenever it switches, until disposed.
export function watch(listener, onServer) {
    const changed = () => callDotNet(listener, 'OnChange', dark.matches);
    dark.addEventListener('change', changed);
    changed();
    return keepPageHandle(onServer, { dispose: () => dark.removeEventListener('change', changed) });
}

// Switches to a palette, with the CSS of a seeded one, and remembers the CSS with it.
export function applyPalette(name, css, remember) {
    globalThis.trailblazorPaletteCss = css ?? undefined;
    restorePaletteStyle();
    if (remember) {
        try {
            if (css) {
                localStorage.setItem('trailblazor.tbPaletteStyle', css);
            } else {
                localStorage.removeItem('trailblazor.tbPaletteStyle');
            }
        } catch {
            // Storage can be off, as in a private window.
        }
    }

    apply('tbPalette', name, remember);
}

// Puts the CSS of a seeded palette chosen at runtime in a style of its own, marked so it can be found again, since an
// enhanced navigation drops the style or reuses it for one of the server's. The style takes the nonce the page loaded
// with, since the page keeps that response's Content Security Policy, and goes first, so the server's newer CSS for a
// palette of the same name wins over remembered CSS.
export function restorePaletteStyle() {
    const css = globalThis.trailblazorPaletteCss;
    let style = /** @type {HTMLStyleElement | null} */ (document.head.querySelector('style[data-tb-palette-style]'));
    if (!css) {
        style?.remove();
        return;
    }

    if (!style) {
        style = Object.assign(document.createElement('style'), { nonce: globalThis.trailblazorNonce ?? '' });
        style.dataset.tbPaletteStyle = '';
        document.head.prepend(style);
    }

    style.textContent = css;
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
