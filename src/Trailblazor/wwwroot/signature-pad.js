import { keepHandle } from './handles.js';

export { toPng } from './svg-to-png.js';

const svgNamespace = 'http://www.w3.org/2000/svg';

// A press on the pad draws a stroke until it lifts, in the space its viewBox gives, whatever size it's shown at. The
// stroke stays in the draft layer until the server draws it with the rest.
export function createSignaturePad(surface) {
    if (!surface) {
        return null;
    }

    const draft = surface.querySelector('[data-part=draft]');
    /** @type {SVGSVGElement} */
    const ink = surface.querySelector('svg:not([data-part=draft])');
    let points = null;
    let path = null;
    // Strokes sent but not yet drawn by the server, oldest first; each stroke it draws takes the oldest away.
    const sent = [];

    const pointOf = event => {
        const box = surface.getBoundingClientRect();
        const space = ink.viewBox.baseVal;
        return [Math.round((event.clientX - box.left) / box.width * space.width * 10) / 10,
            Math.round((event.clientY - box.top) / box.height * space.height * 10) / 10];
    };
    const draw = () => path.setAttribute('d', `M${points.map(point => point.join(' ')).join(' L')}`);
    const start = event => {
        if (event.button !== 0 || surface.hasAttribute('data-locked')) {
            return;
        }

        event.preventDefault();
        surface.setPointerCapture(event.pointerId);
        points = [pointOf(event)];
        path = document.createElementNS(svgNamespace, 'path');
        draft.append(path);
        draw();
    };
    const move = event => {
        if (!points) {
            return;
        }

        // Points closer than a unit to the last one add nothing visible, and skipping them keeps a long stroke's message
        // small enough for the server.
        for (const each of event.getCoalescedEvents?.() ?? [event]) {
            const point = pointOf(each);
            const [x, y] = points.at(-1);
            if (Math.hypot(point[0] - x, point[1] - y) >= 1) {
                points.push(point);
            }
        }

        draw();
    };
    // A tap sends a lone point, which the pad draws as a dot.
    const end = () => {
        if (!points) {
            return;
        }

        const stroke = points.flat();
        points = null;
        sent.push(path);
        surface.dispatchEvent(new CustomEvent('tb-signature-stroke', { bubbles: true, detail: { points: stroke } }));
    };
    const drawn = new MutationObserver(records => {
        const added = records.reduce((count, record) => count + record.addedNodes.length, 0);
        sent.splice(0, added).forEach(stroke => stroke.remove());
    });

    surface.addEventListener('pointerdown', start);
    surface.addEventListener('pointermove', move);
    surface.addEventListener('pointerup', end);
    surface.addEventListener('pointercancel', end);
    drawn.observe(ink, { childList: true });
    surface.setAttribute('data-ready', '');
    return keepHandle(surface, {
        dispose() {
            surface.removeEventListener('pointerdown', start);
            surface.removeEventListener('pointermove', move);
            surface.removeEventListener('pointerup', end);
            surface.removeEventListener('pointercancel', end);
            drawn.disconnect();
            surface.removeAttribute('data-ready');
        },
    });
}
