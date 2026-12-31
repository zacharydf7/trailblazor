import { isComposing } from './composing.js';
import { pointerMoved } from './resting-pointer.js';
import { keepHandle } from './handles.js';

const searchBox = '.tb-command-palette__input';

// The keys typed after a palette's shortcut and before its search box gets focus, which can take a few round trips on
// a slow link. They go into the box once it has focus. Null while no palette is opening this way.
let early = null;

const stopEarly = () => {
    clearTimeout(early?.timer);
    early = null;
};

// The palette's hidden marker holds the hotkey that opens it; the one in its dialog closes it. Pressed again while
// opening, it closes the palette too. The kept keys are dropped after five seconds, in case the palette never opens.
export function keepEarlyKeys(marker) {
    marker?.addEventListener('tb-hotkey', () => {
        const opening = !early;
        stopEarly();
        if (opening) {
            early = { keys: [], timer: setTimeout(stopEarly, 5000) };
        }
    });
}

document.addEventListener('keydown', event => {
    const target = /** @type {Element} */ (event.target);
    if (isComposing(event)) {
        return;
    }

    // Enter in a box whose key handler isn't attached yet waits for it, as Enter does while its results catch up.
    /** @type {HTMLElement} */
    const box = target.closest?.(searchBox);
    if (box && event.key === 'Enter' && !('ready' in box.dataset)) {
        event.preventDefault();
        box.dataset.enterWhenReady = '';
        return;
    }

    if (!early) {
        return;
    }

    const typed = event.key.length === 1 && !event.ctrlKey && !event.metaKey && !event.altKey;
    if (typed || event.key === 'Backspace' || event.key === 'Enter') {
        event.preventDefault();
        event.stopPropagation();
        early.keys.push(event.key);
    } else if (event.key === 'Escape') {
        stopEarly();
    }
}, { capture: true });

// A press elsewhere means the user has moved on.
document.addEventListener('pointerdown', stopEarly, { capture: true });

// Typing after Enter means the user wants more than they had typed, so that Enter is dropped.
document.addEventListener('input', event => {
    /** @type {HTMLElement} */
    const box = /** @type {Element} */ (event.target).closest?.(searchBox);
    if (box) {
        delete box.dataset.enterWhenReady;
    }
}, { capture: true });

document.addEventListener('focusin', event => {
    /** @type {HTMLInputElement} */
    const box = /** @type {Element} */ (event.target).closest?.(searchBox);
    if (!early || !box) {
        return;
    }

    const { keys } = early;
    stopEarly();
    let value = box.value;
    let enter = false;
    for (const key of keys) {
        enter = key === 'Enter';
        if (key === 'Backspace') {
            value = value.slice(0, -1);
        } else if (!enter) {
            value += key;
        }
    }

    if (value !== box.value) {
        box.value = value;
        box.dispatchEvent(new Event('input', { bubbles: true }));
    }

    if (enter) {
        box.dataset.enterWhenReady = '';
    }
}, { capture: true });

// Focus stays in the search box while the arrow keys move an active option, which Enter clicks, as in a combobox. The
// first option turns active whenever the results change, unless the user moved to one that is still there, so Enter
// right after typing runs the best match.
export function attachPalette(scope) {
    // Blazor passes null for an element that was removed before this call arrived.
    const input = scope?.querySelector('[role="combobox"]');
    const listbox = scope?.querySelector('[role="listbox"]');
    if (!input || !listbox) {
        return null;
    }

    const choosable = '[role="option"]:not([aria-disabled="true"])';
    const options = () => [...listbox.querySelectorAll(choosable)];
    let active = null;
    let activeText = '';
    // Whether the user moved to the active option, by key or pointer, since the box's text last brought new results.
    let picked = false;

    // Blazor reuses option elements as the results change and doesn't know about these attributes, so the option they
    // were set on is always cleared first.
    const setActive = option => {
        active?.removeAttribute('data-active');
        active?.setAttribute('aria-selected', 'false');
        active = option ?? null;
        if (active) {
            active.setAttribute('data-active', '');
            active.setAttribute('aria-selected', 'true');
            input.setAttribute('aria-activedescendant', active.id);
            activeText = active.textContent;
            active.scrollIntoView({ block: 'nearest' });
        } else {
            input.removeAttribute('aria-activedescendant');
        }
    };
    // The listbox's data-query names the search its commands are for, which lags the box on a slow link. The results of
    // the app's own search (data-searched) can be an earlier search's until aria-busy goes, so until then one is ready
    // to run only if the user moved to it.
    const caughtUp = () => listbox.dataset.query === input.value
        && (!listbox.hasAttribute('aria-busy') || picked || (!!active && !('searched' in active.dataset)));
    const enterWhenCaughtUp = () => {
        if ('enterWhenReady' in input.dataset && caughtUp()) {
            delete input.dataset.enterWhenReady;
            active?.click();
        }
    };
    const move = step => {
        delete input.dataset.enterWhenReady;
        const list = options();
        if (list.length > 0) {
            const index = list.indexOf(active);
            picked = true;
            setActive(index < 0 ? list[0] : list[(index + step + list.length) % list.length]);
        }
    };

    const onKeyDown = event => {
        if (isComposing(event)) {
            return;
        }

        switch (event.key) {
            case 'ArrowDown':
                move(1);
                break;
            case 'ArrowUp':
                move(-1);
                break;
            case 'Enter':
                // Results for an earlier search could run a command other than the best match for what's typed.
                if (!caughtUp()) {
                    input.dataset.enterWhenReady = '';
                } else if (active) {
                    active.click();
                } else {
                    return;
                }

                break;
            default:
                return;
        }

        event.preventDefault();
    };
    // Pressing an option would take focus from the search box.
    const onPointerDown = event => event.preventDefault();
    const onPointerMove = event => {
        const option = event.target.closest(choosable);
        // An Enter that waits for the results runs the best match, wherever the pointer goes meanwhile.
        if (option && option !== active && !('enterWhenReady' in input.dataset) && pointerMoved(event)) {
            picked = true;
            setActive(option);
        }
    };
    let shownFor = listbox.dataset.query;
    const observer = new MutationObserver(() => {
        // An option the user moved to stays active as later results come in for the same text.
        picked &&= listbox.dataset.query === shownFor && !!active?.isConnected && active.textContent === activeText;
        shownFor = listbox.dataset.query;
        setActive(picked ? active : options()[0]);
        enterWhenCaughtUp();
    });

    observer.observe(listbox, {
        childList: true, subtree: true, characterData: true, attributes: true,
        attributeFilter: ['data-query', 'aria-busy'],
    });
    input.addEventListener('keydown', onKeyDown);
    listbox.addEventListener('pointerdown', onPointerDown);
    listbox.addEventListener('pointermove', onPointerMove);
    setActive(options()[0]);
    // Marks that the keys work, which tests wait for.
    input.dataset.ready = '';
    enterWhenCaughtUp();

    return keepHandle(scope, {
        dispose() {
            observer.disconnect();
            input.removeEventListener('keydown', onKeyDown);
            listbox.removeEventListener('pointerdown', onPointerDown);
            listbox.removeEventListener('pointermove', onPointerMove);
        },
    });
}
