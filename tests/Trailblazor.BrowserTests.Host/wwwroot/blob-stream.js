// A Blob of the given size whose bytes count up from 0 to 250 and start over, so .NET can check they arrive in order.
export function makeBlob(size) {
    const bytes = new Uint8Array(size);
    for (let at = 0; at < size; at++) {
        bytes[at] = at % 251;
    }

    return new Blob([bytes]);
}
