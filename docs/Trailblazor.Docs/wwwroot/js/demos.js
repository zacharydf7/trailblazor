import { holdLink } from './linked-section.js';

// Mounts each example's demo once its frame is in view, or within a screen below it, so a page with many demos appears
// right away and builds the rest as they're reached. Frames mount only once scrolling rests: one passed on the way to a
// section, or one above the view, would otherwise change size and move what the reader is looking at. Before
// printing, every demo mounts.
const waiting = new Map();
const near = new Set();
let mounting;
let everything = false;
let printing = false;
let scrolling = false;
let resting;
let arriving = [];

const observer = new IntersectionObserver(entries => {
    entries.forEach(entry => entry.isIntersecting ? near.add(entry.target) : near.delete(entry.target));
    if (!scrolling) {
        show([...near]);
    }
}, { rootMargin: '0px 0px 100% 0px' });

// One call for all the frames, so their demos mount in one go.
function show(frames) {
    // A section a link has just scrolled to is held before the demos around it mount.
    holdLink();
    const ids = frames.filter(frame => waiting.has(frame)).map(frame => {
        const id = waiting.get(frame);
        unwatch(frame);
        return id;
    });
    if (ids.length > 0) {
        mounting.invokeMethodAsync('Show', ids);
    }
}

export function watch(frame, id, demos) {
    mounting = demos;
    waiting.set(frame, id);
    if (everything || printing) {
        // Frames arrive one call at a time as a page renders, so they mount together once the calls are in.
        if (arriving.push(frame) === 1) {
            setTimeout(() => {
                const frames = arriving;
                arriving = [];
                show(frames);
            });
        }
    } else {
        observer.observe(frame);
    }
}

export function unwatch(frame) {
    waiting.delete(frame);
    near.delete(frame);
    observer.unobserve(frame);
}

// Mounts every demo, now and on each page after, for a test that works with demos the reader hasn't scrolled to.
export function showAll() {
    everything = true;
    show([...waiting.keys()]);
}

// While the page prints, a frame that comes along later mounts too.
addEventListener('beforeprint', () => {
    printing = true;
    show([...waiting.keys()]);
});
addEventListener('afterprint', () => printing = false);

addEventListener('scroll', () => {
    scrolling = true;
    clearTimeout(resting);
    resting = setTimeout(() => {
        scrolling = false;
        show([...near]);
    }, 150);
}, { capture: true, passive: true });
