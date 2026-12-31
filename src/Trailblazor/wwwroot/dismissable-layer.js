import { isComposing } from './composing.js';
import { callDotNet } from './dotnet-call.js';
import { keepHandle } from './handles.js';
// Layers stack in creation order; only the topmost one reacts to a dismiss gesture.
const layers = [];

// Manual popovers don't close on Escape natively; a tooltip or toast that uses the key marks it defaultPrevented.
const openAbove = 'dialog[open]:not([data-leaving]), [popover]:not([popover="manual"]):popover-open';

// A modeless dialog takes Escape only while focus is in it, and a minimized modal counts as modeless.
const takesEscape = open => open.localName !== 'dialog' || open.matches(':modal, [aria-modal="true"]')
    || open.contains(open.ownerDocument.activeElement);

export function createDismissableLayer(element, trigger, dotNetReference) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!element) {
        return null;
    }

    const layer = { element, trigger, dotNetReference, dismissPending: false, dispose };
    if (layers.length === 0) {
        document.addEventListener('keydown', onKeyDown);
        document.addEventListener('pointerdown', onPointerDown, { capture: true });
        document.addEventListener('focusin', onFocusIn, { capture: true });
    }

    layers.push(layer);
    markTopmost();
    // Tests wait for data-ready before pressing Escape.
    element.dataset.ready = '';
    return keepHandle(element, layer);

    function dispose() {
        delete element.dataset.dismissableLayer;
        delete element.dataset.ready;
        layers.splice(layers.indexOf(layer), 1);
        markTopmost();
        if (layers.length === 0) {
            document.removeEventListener('keydown', onKeyDown);
            document.removeEventListener('pointerdown', onPointerDown, { capture: true });
            document.removeEventListener('focusin', onFocusIn, { capture: true });
        }
    }
}

// Only the topmost layer gets Escape, so only it tells a dialog around it to leave the key alone.
function markTopmost() {
    const topmost = layers.at(-1);
    for (const layer of layers) {
        layer.element.toggleAttribute('data-dismissable-layer', layer === topmost);
    }
}

function onKeyDown(event) {
    if (event.key !== 'Escape' || event.defaultPrevented || isComposing(event)) {
        return;
    }

    // A menu, popover or dialog that doesn't hold the layer is above it, and takes the key first.
    const layer = layers.at(-1);
    const open = [...layer.element.ownerDocument.querySelectorAll(openAbove)];
    if (open.some(each => !each.contains(layer.element) && takesEscape(each))) {
        return;
    }

    // Stops a native <dialog> underneath from treating the same key press as its own close request.
    event.preventDefault();
    requestDismiss(layer, 'EscapeKey');
}

function onPointerDown(event) {
    const layer = layers.at(-1);
    if (!isInside(layer, event.target)) {
        requestDismiss(layer, 'PointerDownOutside');
    }
}

function onFocusIn(event) {
    const layer = layers.at(-1);
    if (!isInside(layer, event.target)) {
        requestDismiss(layer, 'FocusOutside');
    }
}

function isInside(layer, target) {
    return layer.element.contains(target) || (layer.trigger?.contains(target) ?? false);
}

// A pointer press outside also moves focus outside; one gesture must reach .NET as one dismiss request.
function requestDismiss(layer, reason) {
    if (layer.dismissPending) {
        return;
    }

    layer.dismissPending = true;
    callDotNet(layer.dotNetReference, 'OnDismissRequested', reason).finally(() => layer.dismissPending = false);
}
