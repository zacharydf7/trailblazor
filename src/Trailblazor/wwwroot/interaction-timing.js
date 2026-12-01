import { callDotNet } from '../Trailblazor.Primitives/dotnet-call.js';

// Times each click on a control marked data-tb-telemetry, from the click to the first paint after the app has handled
// it, and sends the times to .NET in batches. On Interactive Server the time holds the round trip and the render.
const batchSize = 20;
const flushDelay = 10_000;
const mostWaiting = 20;

let listener = null;
let longest = 0;
let waiting = [];
let batch = [];
let flushTimer = 0;
// A hidden page doesn't paint, so a click that waited across a hide isn't timed.
let hides = 0;

// The counter a click raises once it's handled: data-clicks on a button, or data-commits on the menu of an item that
// runs a handler. Only Blazor's render of the app's answer changes it; Trailblazor's own scripts change the page
// sooner, such as when a menu closes.
const counterOf = target => {
    const item = target.closest?.('[role^="menuitem"]');
    if (item) {
        // A submenu's trigger only opens it, and a disabled item runs nothing.
        return item.matches('[aria-haspopup], [aria-disabled="true"]') ? null : item.closest('[data-commits]');
    }

    return target.closest?.('[data-clicks]');
};
const countOf = counter => counter.getAttribute('data-clicks') ?? counter.getAttribute('data-commits');

// Each click that reaches the handler adds one to the counter, so a click is answered once the counter has gone up by
// the clicks it stands for, or once the counter leaves the page, as when the app removes the control.
const changes = new MutationObserver(() => {
    const answered = waiting.filter(click => !click.counter.isConnected
        || Number(countOf(click.counter)) - Number(click.count) >= click.needed);
    if (answered.length === 0) {
        return;
    }

    waiting = waiting.filter(click => !answered.includes(click));
    if (waiting.length === 0) {
        changes.disconnect();
    }

    // A task queued from an animation frame runs after that frame has painted.
    requestAnimationFrame(() => setTimeout(() => {
        const painted = performance.now();
        for (const click of answered) {
            const took = painted - click.start;
            if (click.hides === hides && took <= longest) {
                add({ name: click.name, keyboard: click.keyboard, milliseconds: Math.round(took * 10) / 10 });
            }
        }
    }));
});

export function watch(target, longestMilliseconds) {
    stop();
    listener = target;
    longest = longestMilliseconds;
    // Heard on the window, ahead of Blazor's listener on the document, since WebAssembly can change the page while it
    // handles the click.
    window.addEventListener('click', clicked, true);
    document.addEventListener('visibilitychange', visibilityChanged);
    return {
        dispose: () => {
            // A later root may have taken over already.
            if (listener === target) {
                stop();
            }
        },
    };
}

function stop() {
    window.removeEventListener('click', clicked, true);
    document.removeEventListener('visibilitychange', visibilityChanged);
    changes.disconnect();
    clearTimeout(flushTimer);
    flushTimer = 0;
    listener = null;
    waiting = [];
    batch = [];
}

function clicked(event) {
    const counter = counterOf(event.target);
    // A click whose handler still runs, or that its control never answers, stops waiting once it's too late to time.
    waiting = waiting.filter(click => event.timeStamp - click.start <= longest);
    // Which answer belongs to which click can't be told apart, so any click while another waits on the same counter,
    // timed or not, makes the earlier one wait for both, as when a busy button ignores the second click.
    const earlier = counter && waiting.find(click => click.counter === counter);
    if (earlier) {
        earlier.needed++;
        return;
    }

    // A script's click isn't timed, nor is one in a panel's own window, which reaches this page only as a copy.
    const control = event.target.closest?.('[data-tb-telemetry]');
    if (!event.isTrusted || !control || !counter?.contains(control) || waiting.length >= mostWaiting) {
        return;
    }

    // A click the keyboard made, with Enter or Space, has a click count of 0.
    waiting.push({ name: control.dataset.tbTelemetry, keyboard: event.detail === 0, start: event.timeStamp, hides,
        counter, count: countOf(counter), needed: 1 });
    changes.observe(document.body,
        { subtree: true, childList: true, attributes: true, attributeFilter: ['data-clicks', 'data-commits'] });
}

function add(time) {
    batch.push(time);
    if (batch.length >= batchSize) {
        flush();
    } else if (!flushTimer) {
        flushTimer = setTimeout(flush, flushDelay);
    }
}

function flush() {
    clearTimeout(flushTimer);
    flushTimer = 0;
    if (batch.length > 0 && listener) {
        callDotNet(listener, 'OnChange', batch);
        batch = [];
    }
}

// Browsers hide a page before they close it or leave it, and before Blazor Server's pagehide closes the circuit.
function visibilityChanged() {
    if (document.visibilityState === 'hidden') {
        hides++;
        flush();
    }
}
