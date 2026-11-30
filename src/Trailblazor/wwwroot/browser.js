import { callDotNet } from '../Trailblazor.Primitives/dotnet-call.js';
// The browser may still be reading a download's blob once the link's click returns, so it is let go well after.
const revokeDelay = 40_000;

// Reports once resizing pauses, so dragging a window's edge doesn't send a size for every frame.
const resizeSettleDelay = 100;

export async function copyText(text) {
    try {
        await navigator.clipboard.writeText(text);
        return true;
    } catch {
        // There's no clipboard on an insecure page, and the browser refuses it without a recent user action.
        return false;
    }
}

export async function download(streamRef, fileName, contentType) {
    const blob = new Blob([await streamRef.arrayBuffer()], { type: contentType ?? '' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = fileName;
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), revokeDelay);
}

export async function save(streamRef, fileName, contentType) {
    if (!('showSaveFilePicker' in window)) {
        await download(streamRef, fileName, contentType);
        return true;
    }

    let file;
    try {
        file = await showSaveFilePicker({ suggestedName: fileName });
    } catch (error) {
        if (error.name === 'AbortError') {
            return false;
        }

        // The browser opens the dialog only soon after a user action, but it still allows a download.
        if (error.name === 'SecurityError') {
            await download(streamRef, fileName, contentType);
            return true;
        }

        throw error;
    }

    await (await streamRef.stream()).pipeTo(await file.createWritable());
    return true;
}

export function canPickColor() {
    return 'EyeDropper' in window;
}

// The eyedropper samples the screen as displayed, so open dialogs clear their scrims until it closes.
export async function pickColor() {
    if (!canPickColor()) {
        return null;
    }

    const dialogs = [...document.querySelectorAll('dialog.tb-dialog[open]')];
    dialogs.forEach(dialog => dialog.setAttribute('data-picking', ''));
    try {
        return (await new EyeDropper().open()).sRGBHex;
    } catch (error) {
        if (error.name === 'AbortError') {
            return null;
        }

        throw error;
    } finally {
        dialogs.forEach(dialog => dialog.removeAttribute('data-picking'));
    }
}

export function scrollIntoView(element, block, smooth) {
    const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
    element.scrollIntoView({ block, inline: 'nearest', behavior: smooth && !reduced ? 'smooth' : 'instant' });
}

/** @param {string} selector @param {ScrollLogicalPosition} block @param {boolean} smooth */
export function scrollTo(selector, block, smooth) {
    const element = document.querySelector(selector);
    if (element) {
        scrollIntoView(element, block, smooth);
    }

    return element !== null;
}

/** @param {Element | null} container @param {boolean} smooth */
export function scrollToTop(container, smooth) {
    const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
    (container ?? document.scrollingElement ?? document.documentElement)
        .scrollTo({ top: 0, behavior: smooth && !reduced ? 'smooth' : 'instant' });
}

// The page stays locked while any lock is held; the CSS that locks it for a modal dialog reads the attribute too.
let scrollLocks = 0;

export function lockScroll() {
    scrollLocks++;
    document.documentElement.setAttribute('data-tb-scroll-lock', '');
    return {
        dispose() {
            if (--scrollLocks === 0) {
                document.documentElement.removeAttribute('data-tb-scroll-lock');
            }
        },
    };
}

export function getTimeZone() {
    return Intl.DateTimeFormat().resolvedOptions().timeZone;
}

export function getViewport() {
    return { width: innerWidth, height: innerHeight };
}

export function observeViewport(listener) {
    let timer;
    const report = () => callDotNet(listener, 'OnChange', getViewport());
    const onResize = () => {
        clearTimeout(timer);
        timer = setTimeout(report, resizeSettleDelay);
    };

    addEventListener('resize', onResize);
    report();
    return {
        dispose() {
            clearTimeout(timer);
            removeEventListener('resize', onResize);
        },
    };
}

// The breakpoint is the number of minimum widths the viewport reaches, which matches the enum's order.
export function observeBreakpoint(listener, minWidths) {
    const queries = minWidths.map(width => matchMedia(`(min-width: ${width}px)`));
    let reported;
    // Crossing several breakpoints at once fires a change for each, so only a new breakpoint is reported.
    const report = () => {
        const breakpoint = queries.filter(query => query.matches).length;
        if (breakpoint !== reported) {
            reported = breakpoint;
            callDotNet(listener, 'OnChange', breakpoint);
        }
    };

    queries.forEach(query => query.addEventListener('change', report));
    report();
    return {
        dispose() {
            queries.forEach(query => query.removeEventListener('change', report));
        },
    };
}

/** @param {string} query */
export function observeMediaQuery(listener, query) {
    const list = matchMedia(query);
    const report = () => callDotNet(listener, 'OnChange', list.matches);
    list.addEventListener('change', report);
    report();
    return {
        dispose() {
            list.removeEventListener('change', report);
        },
    };
}
