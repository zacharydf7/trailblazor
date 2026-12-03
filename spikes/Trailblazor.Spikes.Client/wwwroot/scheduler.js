// Dragging an event follows the pointer from cell to cell with a transform, and .NET hears only the drop.
export function attachScheduler(dotNetReference) {
    let drag = null;
    let lastDrop = null;

    const cellAt = (x, y) => document.elementsFromPoint(x, y).find(element => element.classList.contains('sched-cell'));

    const onPointerDown = event => {
        const button = event.target.closest('.sched-week .sched-event');
        if (!button || event.button !== 0) {
            return;
        }

        event.preventDefault();
        button.setPointerCapture(event.pointerId);
        drag = { button, from: button.parentElement, target: button.parentElement };
        button.classList.add('dragging');
    };

    const onPointerMove = event => {
        if (!drag) {
            return;
        }

        const cell = cellAt(event.clientX, event.clientY);
        if (cell && cell !== drag.target) {
            drag.target = cell;
            const from = drag.from.getBoundingClientRect();
            const to = cell.getBoundingClientRect();
            drag.button.style.transform = `translate(${to.left - from.left}px, ${to.top - from.top}px)`;
        }
    };

    const onPointerUp = async () => {
        if (!drag) {
            return;
        }

        const { button, from, target } = drag;
        drag = null;
        const id = Number(button.dataset.event);
        if (target === from) {
            button.style.transform = '';
            button.classList.remove('dragging');
            return;
        }

        const started = performance.now();
        await dotNetReference.invokeMethodAsync('Move', id, Number(target.dataset.day), Number(target.dataset.slot));
        await untilPainted(() => target.querySelector(`[data-event="${id}"]`));
        lastDrop = performance.now() - started;
    };

    document.addEventListener('pointerdown', onPointerDown);
    document.addEventListener('pointermove', onPointerMove);
    document.addEventListener('pointerup', onPointerUp);

    // Measurement hooks; window-level so Playwright can drive the spike.
    let longTasks = [];
    let observer = null;
    window.schedulerSpike = {
        measureShow: count => measureShow(count),
        startLongTasks() {
            longTasks = [];
            observer = new PerformanceObserver(list => longTasks.push(...list.getEntries().map(entry => entry.duration)));
            observer.observe({ type: 'longtask' });
        },
        stopLongTasks() {
            observer?.disconnect();
            return { count: longTasks.length, longest: Math.max(0, ...longTasks) };
        },
        lastDrop: () => lastDrop,
        domNodes: () => document.querySelectorAll('main *').length,
        measureScroll: (pxPerFrame, frames) => measureScroll(pxPerFrame, frames),
    };

    return {
        dispose() {
            document.removeEventListener('pointerdown', onPointerDown);
            document.removeEventListener('pointermove', onPointerMove);
            document.removeEventListener('pointerup', onPointerUp);
            delete window.schedulerSpike;
        },
    };
}

function nextFrame() {
    return new Promise(resolve => requestAnimationFrame(resolve));
}

// Resolves on the first frame where found() returns something, once that frame has painted.
async function untilPainted(found) {
    while (!found()) {
        await nextFrame();
    }

    await new Promise(resolve => requestAnimationFrame(() => {
        const channel = new MessageChannel();
        channel.port1.onmessage = () => resolve();
        channel.port2.postMessage(null);
    }));
}

// From the click on Show until the given number of events has painted, timed in the page so no Playwright round trip
// counts; the server's round trip, through the latency proxy, does.
async function measureShow(count) {
    const started = performance.now();
    document.querySelector('[data-testid=show]').click();
    await untilPainted(() => document.querySelectorAll('.sched-event, .sched-bar').length >= count || null);
    return performance.now() - started;
}

// Scrolls the timeline a fixed distance per frame and reports frame intervals and long tasks.
async function measureScroll(pxPerFrame, frames) {
    const timeline = document.querySelector('.sched-timeline');
    const longTasks = [];
    const observer = new PerformanceObserver(list => longTasks.push(...list.getEntries().map(entry => entry.duration)));
    observer.observe({ type: 'longtask' });
    const intervals = [];
    let last = await nextFrame();
    for (let i = 0; i < frames; i++) {
        timeline.scrollTop += pxPerFrame;
        const now = await nextFrame();
        intervals.push(now - last);
        last = now;
    }

    // Long tasks are reported after they end, so give the last one a frame to arrive.
    await nextFrame();
    observer.disconnect();
    intervals.sort((a, b) => a - b);
    return {
        median: intervals[Math.floor(intervals.length / 2)],
        p95: intervals[Math.floor(intervals.length * 0.95)],
        longestTask: Math.max(0, ...longTasks),
        longTasks: longTasks.length,
        scrolledTo: timeline.scrollTop,
    };
}
