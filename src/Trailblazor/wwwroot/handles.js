// What Trailblazor's scripts have given .NET to dispose of, each with the element it works for. When a circuit is gone,
// nothing on the server can dispose of them any more, yet Blazor can resume the page on a new circuit, as it does after
// the computer has slept for a while. So the page lets go of what the old circuit left.

/** @type {Map<{ dispose: Function }, Node | null>} */
const handles = new Map();

// The time the new circuit has to connect and draw the page.
const drawnWithin = 30_000;

// True from when a circuit closes until the new one has drawn the page, when an old script can call .NET once more, as
// on the focusout of a field that goes. The new circuit doesn't know what it calls.
export let replacingCircuit = false;

// Every function that gives .NET a handle returns it through here or through keepPageHandle.
/** @template {{ dispose: Function }} T @param {Node | null} element @param {T} handle @returns {T} */
export function keepHandle(element, handle) {
    const { dispose } = handle;
    handles.set(handle, element);
    handle.dispose = (...args) => handles.delete(handle) && dispose.apply(handle, args);
    return handle;
}

// For a handle that works for the whole page: it goes with its circuit, or stays when .NET runs in the browser.
/** @template {{ dispose: Function }} T @param {boolean} onServer @param {T} handle @returns {T} */
export function keepPageHandle(onServer, handle) {
    return keepHandle(onServer ? null : document, handle);
}

// Called as Blazor gives up a circuit. The old elements stay until the new circuit first draws the page, and an element
// that is still there after that belongs to a component that runs in WebAssembly, which keeps its handle.
export function letGoOfOldHandles() {
    const old = new Set(handles.keys());
    const disposeRemoved = () => {
        for (const handle of old) {
            if (!handles.get(handle)?.isConnected) {
                old.delete(handle);
                handle.dispose();
            }
        }
    };

    replacingCircuit = true;
    disposeRemoved();
    const drawn = new MutationObserver(disposeRemoved);
    drawn.observe(document, { childList: true, subtree: true });
    setTimeout(() => {
        drawn.disconnect();
        replacingCircuit = false;
    }, drawnWithin);
}
