import { flush } from './debounced-input.js';
import { typedInSelector } from './pointer-origin.js';
import { frontModal, isWindowHeld } from './dialog.js';
import { isApple } from './platform.js';
import { matchesShortcut, parseShortcut } from './shortcuts.js';
import { keepHandle } from './handles.js';

// Every hotkey on the page, heard through one listener so that only one of those with the same keys fires.
const hotkeys = new Set();
let listening = false;
// The code of the key that last fired a hotkey. The next keydown that isn't a repeat clears it.
let fired = null;
// The hotkey each marker's data-ready belongs to. A replaced hotkey can be disposed after its replacement attached, and
// must leave the replacement's mark alone.
const owners = new WeakMap();

// A field that takes typing keeps its keys, so a character key hotkey never fires in one. Nor does a Page hotkey on a
// key that edits or moves through text, which sliders and radio buttons use too.
const typing = `${typedInSelector}, select`;
const editing = `${typing}, input[type=range], input[type=radio]`;
const caretKeys = ['backspace', 'delete', 'insert', 'arrowup', 'arrowdown', 'arrowleft', 'arrowright', 'home', 'end'];
const editingKeys = [...caretKeys, 'enter', 'pageup', 'pagedown'];
// The controls that Enter and Space press. The browser presses most itself, so defaultPrevented doesn't show it.
const pressedBy = {
    enter: 'a[href], button, summary, [role=button], [role=link], input:not([type=checkbox])',
    ' ': 'button, summary, [role=button], input:not([type=range])',
};

// Undo, copy and the like, and the caret keys with Mod, or also Option on Apple devices, to act on a word or a line.
const isTextCommand = ({ key: pressed, ctrlKey, metaKey, altKey, shiftKey }) => {
    const key = pressed?.toLowerCase();
    const apple = isApple();
    const mod = !altKey && (apple ? metaKey && !ctrlKey : ctrlKey && !metaKey);
    const option = apple && altKey && !ctrlKey && !metaKey;
    const letters = shiftKey ? ['v', 'z'] : ['a', 'c', 'v', 'x', 'z', ...apple ? [] : ['y']];
    return (mod && letters.includes(key)) || ((mod || option) && caretKeys.includes(key));
};

const depth = element => {
    let count = 0;
    for (let node = element; node; node = node.parentElement) {
        count++;
    }

    return count;
};

// A blocking focus scope marks what it holds in its own window, and the app's other windows are held whole. A dialog
// stays usable wherever it sits.
const isHeld = marker => isWindowHeld(marker.ownerDocument)
    || marker.closest('dialog, [data-tb-blocked]')?.hasAttribute('data-tb-blocked');

// A hotkey also matches by where its key sits, so the key typed is checked too: on a German Mac, Cmd+Z matches Mod+Y.
const keptByTheControl = (hotkey, shortcut, focus, event) => !hotkey.marker.hasAttribute('data-allow-editing-key')
    && ((shortcut.editingKey && focus?.closest(editing))
        || (shortcut.plain && shortcut.key in pressedBy && focus?.matches(pressedBy[shortcut.key]))
        || ((isTextCommand(shortcut) || isTextCommand(event)) && focus?.closest(typedInSelector)));

// While a modal dialog is open, only hotkeys inside it fire, and while focus is in a non-modal one or in a region that
// keeps its own hotkeys, only those inside it. A Parent hotkey fires only while focus is inside the element it sits in.
// A marker the page has already removed never fires; it only waits for its script to be disposed.
const applies = (hotkey, shortcut, focus, modal, event) => hotkey.marker.isConnected
    && !hotkey.marker.hasAttribute('data-disabled')
    && !isHeld(hotkey.marker)
    && !(shortcut.characterKey && focus?.closest(typing))
    && !(hotkey.marker.hasAttribute('data-ignore-in-text-fields') && focus?.closest(typedInSelector))
    && (!modal || modal.contains(hotkey.marker))
    && (focus?.closest('dialog, [data-tb-own-hotkeys]')?.contains(hotkey.marker) ?? true)
    && (hotkey.scope === 'Page' ? !keptByTheControl(hotkey, shortcut, focus, event)
        : !!focus && hotkey.marker.parentElement.contains(focus));

const onKeyDown = event => {
    if (!event.repeat) {
        fired = null;
    }

    if (event.defaultPrevented) {
        return;
    }

    // Held down, a key fires its hotkey once, and its repeats stay the hotkey's: they don't scroll the page or type in
    // a field the hotkey moved focus to.
    if (event.repeat && event.code && event.code === fired) {
        event.preventDefault();
        return;
    }

    const focus = event.target.nodeType === Node.ELEMENT_NODE ? event.target : null;
    // dialog.js knows which of its dialogs is in front; when none is open, a dialog the page opened itself counts while
    // the browser shows it as modal.
    const page = focus?.ownerDocument ?? document;
    if (isWindowHeld(page)) {
        return;
    }

    const modal = frontModal(page) ?? [...page.querySelectorAll('dialog:modal')].at(-1);
    const found = [...hotkeys].filter(hotkey => hotkey.shortcuts
        .some(shortcut => matchesShortcut(event, shortcut) && applies(hotkey, shortcut, focus, modal, event)));
    if (found.length === 0) {
        return;
    }

    // A Parent hotkey, whose element holds focus, wins over the page's; among the same kind, the deepest wins.
    const rank = hotkey => [hotkey.scope === 'Parent' ? 1 : 0, depth(hotkey.marker)];
    const innermost = found.reduce((best, hotkey) => {
        const [scope, deep] = rank(hotkey);
        const [bestScope, bestDeep] = rank(best);
        return scope > bestScope || (scope === bestScope && deep > bestDeep) ? hotkey : best;
    });
    event.preventDefault();
    fired = event.code;
    // Text a field still holds back for a pause in typing goes first, so the hotkey acts on what was typed.
    if (focus) {
        flush(focus);
    }

    innermost.marker.dispatchEvent(new CustomEvent('tb-hotkey', { bubbles: true }));
};

// Listens for the hotkey's keys, and tells the marker when they're pressed where the hotkey applies.
export function attachHotkey(marker, keys, scope) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!marker) {
        return null;
    }

    // Alternates come one space apart, and each fires the hotkey.
    const shortcuts = keys.split(' ').map(parseShortcut).map(shortcut => {
        const plain = !shortcut.ctrlKey && !shortcut.metaKey && !shortcut.altKey;
        return { ...shortcut, plain, characterKey: plain && shortcut.key.length === 1,
            editingKey: plain && editingKeys.includes(shortcut.key) };
    });
    const hotkey = { marker, shortcuts, scope };
    hotkeys.add(hotkey);
    if (!listening) {
        document.addEventListener('keydown', onKeyDown);
        listening = true;
    }

    // Marks which keys work, so a test waits for the ones the app set last.
    owners.set(marker, hotkey);
    marker.dataset.ready = keys;
    return keepHandle(marker, {
        dispose() {
            hotkeys.delete(hotkey);
            if (owners.get(marker) === hotkey) {
                owners.delete(marker);
                delete marker.dataset.ready;
            }
        },
    });
}
