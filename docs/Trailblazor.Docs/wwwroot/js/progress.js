// A thin bar across the top while the next page builds. Building a large page keeps the browser's main thread busy, so
// the bar starts, and is painted, before the page renders; from then on its CSS animation runs off that thread. The
// bar appears only after a short delay, so a quick page never shows it.
let stopping;

export function start() {
    document.documentElement.dataset.loading = '';
    // If another handler, such as a leave guard, cancels the navigation, no page renders to stop the bar, so it also
    // stops on its own.
    clearTimeout(stopping);
    stopping = setTimeout(stop, 5000);
    return new Promise(painted => requestAnimationFrame(() => setTimeout(painted)));
}

export function stop() {
    clearTimeout(stopping);
    delete document.documentElement.dataset.loading;
}
