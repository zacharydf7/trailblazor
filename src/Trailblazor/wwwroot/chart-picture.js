import { viewOf } from './pages.js';

export { toPng } from './svg-to-png.js';

const svgNamespace = 'http://www.w3.org/2000/svg';

// Each CSS color as the element shows it, in the page's theme and palette, written as a hex color, or rgba() when it
// lets what is under it show, which means the same outside the page. A pixel on a canvas turns any color into sRGB,
// light-dark() and oklch() included.
export function resolveColors(element, colors) {
    checkElement(element);
    const page = element.ownerDocument;
    // A probe in the chart's body inherits its theme without the chart's script seeing the plot change.
    const inSvg = element.namespaceURI === svgNamespace;
    const probe = (inSvg ? element : element.parentElement ?? element)
        .appendChild(inSvg ? page.createElementNS(svgNamespace, 'g') : page.createElement('span'));
    const canvas = page.createElement('canvas');
    canvas.width = canvas.height = 1;
    const context = canvas.getContext('2d', { willReadFrequently: true });
    const resolved = {};
    try {
        for (const color of colors) {
            probe.style.color = '';
            probe.style.color = color;
            context.clearRect(0, 0, 1, 1);
            context.fillStyle = viewOf(element).getComputedStyle(probe).color;
            context.fillRect(0, 0, 1, 1);
            const [red, green, blue, alpha] = context.getImageData(0, 0, 1, 1).data;
            resolved[color] = alpha === 255
                ? `#${[red, green, blue].map(part => part.toString(16).padStart(2, '0')).join('')}`
                : `rgba(${red}, ${green}, ${blue}, ${Math.round(alpha / 255 * 1000) / 1000})`;
        }
    } finally {
        probe.remove();
    }

    return resolved;
}

// The fonts the element's text is set in, as CSS lists them.
export function fontFamily(element) {
    checkElement(element);
    return viewOf(element).getComputedStyle(element).fontFamily;
}

// The element's direction, "ltr" or "rtl", by which the chart's stylesheet mirrors it.
export function direction(element) {
    checkElement(element);
    return viewOf(element).getComputedStyle(element).direction;
}

// Blazor passes null for an element that was removed before the call arrived, and a picture of it can't be drawn.
function checkElement(element) {
    if (!element) {
        throw new Error('The chart was removed from the page before its picture was drawn.');
    }
}
