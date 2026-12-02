/**
 * The window a node shows in. A viewer can show in a browser window of its own, where the page's `window` is the wrong
 * one to ask for its size, focus, frames and keys.
 */
export function windowOf(node: Node): Window & typeof globalThis {
  return node.ownerDocument?.defaultView ?? window;
}
