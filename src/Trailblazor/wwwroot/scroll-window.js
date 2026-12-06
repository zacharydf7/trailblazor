import { frames, watchSizes } from './pages.js';

// The rows and columns in view in a box that scrolls over rows of one height and columns of one width, under sticky
// headers along its top and start edges. start is how far row 0 and column 0 begin from the content's top and start,
// which is where those headers end; a right-to-left box scrolls its columns the other way.
export function inView(scroller, { rowSize, columnSize, rowStart, columnStart, rows, columns }) {
    const clamp = (value, count) => Math.min(Math.max(value, 0), count - 1);
    const top = scroller.scrollTop;
    const left = Math.abs(scroller.scrollLeft);
    return {
        rows: [clamp(Math.floor(top / rowSize), rows),
            clamp(Math.floor((top + scroller.clientHeight - rowStart - 1) / rowSize), rows)],
        columns: [clamp(Math.floor(left / columnSize), columns),
            clamp(Math.floor((left + scroller.clientWidth - columnStart - 1) / columnSize), columns)],
    };
}

// Watches a box whose server draws only the rows and columns around the view, and reports the ones in view whenever
// they leave those drawn, so the server draws the new ones. It knows nothing of what the rows hold: measure gives the
// sizes inView takes, or null while there's nothing to measure, and drawn the [first, last] rows and columns drawn.
// reportNow reports the view at the next frame even when it's inside those drawn.
export function watchScrollWindow(scroller, { measure, drawn, onChange }) {
    let sent = '';
    let lastDrawn = '';
    let reporting = 0;
    let forced = false;
    const report = () => {
        const sizes = measure();
        if (!sizes || !(sizes.rowSize > 0) || !(sizes.columnSize > 0) || sizes.rows <= 0 || sizes.columns <= 0) {
            return;
        }

        const view = inView(scroller, sizes);
        const windows = drawn();
        // A new render may have drawn other rows than those asked for, so the view is asked for again if it needs to.
        if (`${windows.rows},${windows.columns}` !== lastDrawn) {
            lastDrawn = `${windows.rows},${windows.columns}`;
            sent = '';
        }

        const inside = (window, view) => window !== null && view[0] >= window[0] && view[1] <= window[1];
        const shown = `${view.rows},${view.columns}`;
        if (!forced && ((inside(windows.rows, view.rows) && inside(windows.columns, view.columns)) || shown === sent)) {
            return;
        }

        forced = false;
        sent = shown;
        // Reported after the frame, so the render it brings doesn't lengthen the frame's own task.
        clearTimeout(reporting);
        reporting = setTimeout(() => onChange(view));
    };
    const frame = frames(scroller, report);
    const check = () => frame.request();
    scroller.addEventListener('scroll', check, { passive: true });
    const sizes = watchSizes(check);
    sizes.observe(scroller);
    return {
        check,
        reportNow() {
            forced = true;
            frame.request();
        },
        dispose() {
            frame.cancel();
            clearTimeout(reporting);
            scroller.removeEventListener('scroll', check);
            sizes.disconnect();
        },
    };
}
