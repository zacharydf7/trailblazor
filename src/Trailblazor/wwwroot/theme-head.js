// Loaded by TbThemeHead as a plain script in <head>, so it runs before the page paints and a remembered theme never
// flashes in after it. Its own data attributes carry the app's defaults.
(() => {
    const { mode, palette, density, remember } = document.currentScript.dataset;
    // The nonce the page loaded with, which its Content Security Policy keeps; a dock panel's window copies the page's
    // styles with it, since an enhanced navigation writes each new response's nonce onto the head's elements.
    globalThis.trailblazorNonce = document.currentScript.nonce;
    const remembered = name => {
        try {
            return remember === 'true' ? localStorage.getItem(`trailblazor.${name}`) : null;
        } catch {
            return null;
        }
    };

    // Kept where theme.js updates it and the initializer puts it back after an enhanced navigation.
    globalThis.trailblazorTheme = {
        tbTheme: remembered('tbTheme') ?? mode,
        tbPalette: remembered('tbPalette') ?? palette,
        tbDensity: remembered('tbDensity') ?? density,
    };
    Object.assign(document.documentElement.dataset, globalThis.trailblazorTheme);

    // A remembered seeded palette comes back with the CSS theme.js kept for it, in a style marked and placed first as
    // theme.js does it: before the server's style, so an enhanced navigation leaves the server's style where it is.
    const css = remembered('tbPalette') === null ? null : remembered('tbPaletteStyle');
    if (css) {
        globalThis.trailblazorPaletteCss = css;
        const style = Object.assign(document.createElement('style'), { nonce: globalThis.trailblazorNonce });
        style.dataset.tbPaletteStyle = '';
        style.textContent = css;
        document.head.prepend(style);
    }
})();
