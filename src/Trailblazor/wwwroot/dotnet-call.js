import { replacingCircuit } from './handles.js';

// Calls a .NET method from a script. Once the circuit is gone, as when the server has dropped it, Blazor rejects every
// call, and as the page resumes on a new circuit, that one rejects an old script's. Either is dropped quietly instead
// of becoming an error in the page; any other failure still shows.
export function callDotNet(target, method, ...args) {
    return target.invokeMethodAsync(method, ...args).catch(error => {
        if (!circuitGone(error) && !replacingCircuit) {
            throw error;
        }
    });
}

// Reports a popup's opens and closes to .NET. Each toggle is checked against what the server last knew, since a popup
// that code opens and that closes before its toggle event runs gets a single toggle, from closed to closed.
export function createToggleReports(target) {
    let known = false;
    let waiting = 0;
    return {
        report(open) {
            if (open === known) {
                return;
            }

            known = open;
            if (target) {
                waiting++;
                callDotNet(target, 'OnToggle', open).finally(() => waiting--);
            }
        },
        // The server opened or closed the popup. A report still on its way may reach the server after that and undo it,
        // so what the server knows isn't certain, and the next toggle is reported whatever it is.
        setByServer(open) {
            known = waiting ? null : open;
        },
    };
}

const circuitGone = error =>
    /The circuit associated with this dispatcher is no longer available/.test(error?.message ?? '');
