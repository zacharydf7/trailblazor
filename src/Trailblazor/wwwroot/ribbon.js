import { createAnchoredPosition } from './anchored-position.js';
import { isComposing } from './composing.js';
import { callDotNet } from './dotnet-call.js';
import { focusWentElsewhere, watchTab } from './focus-scope.js';
import { frames, viewOf, watchSizes } from './pages.js';
import { createRovingFocus } from './roving-focus.js';
import { attachKeyTips } from './ribbon-key-tips.js';
import { controls } from './toolbar.js';
import { keepHandle } from './handles.js';

// A ribbon tab's row of commands is one tab stop whose arrow keys move between its controls, across its groups. When
// the row is too narrow, its groups collapse one at a time into a button that opens the group's controls as a popup:
// those with a collapse order first, lowest first, and then the others from the last. The controls stay where they
// are in the page, so they keep their state.
export function attachRibbon(toolbar) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!toolbar) {
        return null;
    }

    const groups = () => [...toolbar.querySelectorAll(':scope > [data-part="group"]')];
    const buttonOf = group => group.querySelector(':scope > [data-part="group-button"]');
    const itemsOf = group => group.querySelector(':scope > [data-part="items"]');
    const groupPopup = element => element.dataset?.part === 'items' && element.parentElement?.parentElement === toolbar;
    // A control inside a menu's popup belongs to the menu, which has keys of its own. A collapsed group's popup holds
    // the row's own controls, which the arrow keys reach while it is open.
    const inPopup = control => {
        const popup = control.closest('[popover]');
        return popup !== null && toolbar.contains(popup) && !groupPopup(popup);
    };
    const focus = createRovingFocus(toolbar, {
        items: controls,
        filter: control => !inPopup(control) && control.checkVisibility(),
    });

    const positions = new Map();
    const returnFocus = new Set();
    const openedFrom = new Map();
    const place = popup => {
        if (popup.matches(':popover-open') && !positions.has(popup)) {
            positions.set(popup, createAnchoredPosition(popup, buttonOf(popup.parentElement),
                { side: 'Bottom', align: 'Start', offset: 4 }));
        }
    };
    // The placement writes its position onto the popup, which mustn't keep it once it sits in the row again.
    const unplace = popup => {
        positions.get(popup)?.dispose();
        positions.delete(popup);
        popup.removeAttribute('style');
        popup.removeAttribute('data-side');
    };

    const collapseOrder = () => {
        const all = groups();
        const ordered = all.filter(group => 'collapseOrder' in group.dataset)
            .sort((one, other) => one.dataset.collapseOrder - other.dataset.collapseOrder);
        return [...ordered, ...all.filter(group => !('collapseOrder' in group.dataset)).reverse()];
    };
    // The button and the mark change the row's layout; the popover attribute goes on once the fit has settled.
    const mark = (group, collapsed) => {
        group.toggleAttribute('data-collapsed', collapsed);
        buttonOf(group).hidden = !collapsed;
    };
    // Puts a group's items back in the row, which closes a popup that is open. Firefox sends no toggle for a popup
    // closed by losing its attribute, so what a close would clear is cleared here.
    const restore = group => {
        const popup = itemsOf(group);
        unplace(popup);
        returnFocus.delete(popup);
        openedFrom.delete(popup);
        buttonOf(group).setAttribute('aria-expanded', 'false');
        popup.removeAttribute('popover');
        mark(group, false);
    };
    const overflows = () => toolbar.scrollWidth > toolbar.clientWidth;
    // The row's width and each group's as the last fit left them. A resize report with these same sizes comes from
    // that fit itself, and fitting again would close a popup opened since.
    const sizes = () => [toolbar.clientWidth, ...groups().map(group => group.offsetWidth)].join();
    let fitted = '';
    const fit = () => {
        delete toolbar.dataset.fitting;
        // A row that isn't shown, as when another tab is, has no width to fit, and keeps its last fit.
        if (!toolbar.checkVisibility()) {
            return;
        }

        const focused = toolbar.ownerDocument.activeElement;
        const all = groups();
        // A popup takes no room in the row, open or closed, so every group is measured as part of the row again.
        all.forEach(restore);

        for (const group of collapseOrder()) {
            if (!overflows()) {
                break;
            }

            const before = toolbar.scrollWidth;
            mark(group, true);
            // A group no wider than its button stays as it is.
            if (toolbar.scrollWidth >= before) {
                mark(group, false);
            }
        }

        for (const group of all.filter(group => group.hasAttribute('data-collapsed'))) {
            itemsOf(group).popover = 'auto';
        }

        focus.sync();
        // Focus can't stay on a control that went into a closed popup, so it goes to the group's button, and from a
        // button whose group came back it goes to the group's first control. A button that was hidden only while the
        // row was measured may have lost focus, and takes it back.
        if (toolbar.contains(focused)) {
            const group = focused.closest('[data-part="group"]');
            const target = focused.checkVisibility() ? focused
                : group?.hasAttribute('data-collapsed') ? buttonOf(group)
                : focus.focusable().find(control => group?.contains(control));
            if (target && target !== toolbar.ownerDocument.activeElement) {
                target.focus();
            }
        }

        fitted = sizes();
    };

    const onBeforeToggle = event => {
        const popup = event.target;
        if (!groupPopup(popup)) {
            return;
        }

        if (event.newState === 'closed') {
            if (popup.contains(popup.ownerDocument.activeElement)) {
                returnFocus.add(popup);
            } else {
                returnFocus.delete(popup);
            }

            return;
        }

        openedFrom.set(popup, popup.ownerDocument.activeElement);
        // toggle fires a task later, possibly after a paint, so the popup is placed in the next frame, before it paints.
        viewOf(popup).requestAnimationFrame(() => place(popup));
    };
    const onToggle = event => {
        const popup = event.target;
        if (!groupPopup(popup)) {
            return;
        }

        const open = event.newState === 'open';
        const button = buttonOf(popup.parentElement);
        button.setAttribute('aria-expanded', String(open));
        focus.sync();
        if (open) {
            place(popup);
            focus.focusable().find(control => popup.contains(control))?.focus();
            return;
        }

        unplace(popup);
        const elsewhere = focusWentElsewhere(popup, openedFrom.get(popup));
        openedFrom.delete(popup);
        if (returnFocus.delete(popup) && !elsewhere) {
            button.focus();
        }
    };
    // A popup closes as focus leaves it for anything but its own button, which closes it itself when pressed.
    const tabKey = watchTab(toolbar);
    const onFocusOut = event => {
        const popup = event.target.closest?.('[data-part="items"]:popover-open');
        if (popup && groupPopup(popup) && event.relatedTarget !== buttonOf(popup.parentElement)
            && tabKey.leaves(event, popup)) {
            popup.hidePopover();
        }
    };

    const frame = frames(toolbar, fit);
    // Marks a fit that is still to come, which a test waits out before using a control that may move.
    const fitSoon = () => {
        toolbar.dataset.fitting = '';
        frame.request();
    };
    // Groups change size as fonts load or their content changes, so each one is watched along with the row.
    const resizes = watchSizes(() => {
        if (sizes() !== fitted) {
            fitSoon();
        }
    });
    const watch = () => {
        resizes.disconnect();
        resizes.observe(toolbar);
        for (const group of groups()) {
            resizes.observe(group);
        }
    };
    const changes = new MutationObserver(() => {
        watch();
        fitSoon();
    });
    changes.observe(toolbar, { childList: true });
    // toggle and beforetoggle don't bubble, so they are caught on their way down.
    toolbar.addEventListener('beforetoggle', onBeforeToggle, true);
    toolbar.addEventListener('toggle', onToggle, true);
    toolbar.addEventListener('focusout', onFocusOut);
    watch();
    fit();
    // Marks that the keys work and the first fit is done, which tests wait for.
    toolbar.dataset.ready = '';

    return keepHandle(toolbar, {
        // Collapsed groups come back, so a script attached in its place starts from the row as rendered.
        dispose() {
            frame.cancel();
            resizes.disconnect();
            changes.disconnect();
            focus.dispose();
            toolbar.removeEventListener('beforetoggle', onBeforeToggle, true);
            toolbar.removeEventListener('toggle', onToggle, true);
            toolbar.removeEventListener('focusout', onFocusOut);
            tabKey.dispose();
            groups().forEach(restore);

            delete toolbar.dataset.ready;
            delete toolbar.dataset.fitting;
        },
    });
}

// A ribbon collapsed to its tabs. Ctrl+F1 in the ribbon and a double-click on a tab ask the server to collapse it or
// show it again. While it is collapsed, choosing a tab shows that tab's commands over the page, which data-peek marks,
// until a command is chosen, Escape is pressed or focus leaves the ribbon. The ribbon's key tips are turned on here
// too.
export function attachRibbonRoot(root, events) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!root) {
        return null;
    }

    const collapsed = () => root.hasAttribute('data-collapsed');
    const peeking = () => root.hasAttribute('data-peek');
    const tabs = () => root.querySelector(':scope > .tb-tabs > [role="tablist"]');
    const selectedTab = () => tabs()?.querySelector(':scope > [aria-selected="true"]');
    const tabOf = target => tabs()?.contains(target) ? target.closest('[role="tab"]') : null;
    // A disabled tab that says why can still be pressed, which does nothing.
    const isOff = tab => tab?.getAttribute('aria-disabled') === 'true';
    // Not closest, which a tab panel nested in the commands would answer first.
    const inCommands = target => Boolean(target?.nodeType)
        && [...root.querySelectorAll(':scope > .tb-tabs > [role="tabpanel"]')].some(panel => panel.contains(target));
    // The commands are about to hide, and focus would go with them.
    const keepFocus = () => {
        if (inCommands(root.ownerDocument.activeElement)) {
            selectedTab()?.focus();
        }
    };
    const endPeek = () => {
        if (peeking()) {
            keepFocus();
            root.removeAttribute('data-peek');
        }
    };
    // A button that opens something, such as a menu's or a collapsed group's, isn't a command yet.
    const isCommand = target => target.closest('button')
        ?.matches(':not([aria-haspopup], [aria-expanded], [popovertarget])') === true;

    const onClick = event => {
        const tab = tabOf(event.target);
        if (!collapsed() || isOff(tab)) {
            return;
        }

        if (tab) {
            root.setAttribute('data-peek', '');
        } else if (isCommand(event.target)) {
            // A command chosen in the shown commands or beside the tabs hides the shown commands again.
            endPeek();
        }
    };
    const onDoubleClick = event => {
        const tab = tabOf(event.target);
        if (root.hasAttribute('data-collapsible') && tab && !isOff(tab)) {
            callDotNet(events, 'OnToggle');
        }
    };
    const onKeyDown = event => {
        if (event.key === 'F1' && event.ctrlKey && root.hasAttribute('data-collapsible')) {
            event.preventDefault();
            callDotNet(events, 'OnToggle');
        } else if (event.key === 'Escape' && peeking() && !event.defaultPrevented && !isComposing(event)
            && !root.querySelector(':popover-open')) {
            // A popup open in the commands, such as a menu, takes the first Escape. This one is marked as used, so a
            // dialog around the ribbon stays open.
            event.preventDefault();
            endPeek();
        }
    };
    const tabKey = watchTab(root);
    const onFocusOut = event => {
        if (tabKey.leaves(event)) {
            root.removeAttribute('data-peek');
        }
    };
    const onPointerDown = event => {
        if (!root.contains(event.target)) {
            root.removeAttribute('data-peek');
        }
    };
    // The server collapses the ribbon and shows it again, from the button, the keys or the app's own code.
    const states = new MutationObserver(() => {
        if (collapsed()) {
            keepFocus();
        } else {
            root.removeAttribute('data-peek');
        }
    });

    root.addEventListener('click', onClick);
    root.addEventListener('dblclick', onDoubleClick);
    root.addEventListener('keydown', onKeyDown);
    root.addEventListener('focusout', onFocusOut);
    document.addEventListener('pointerdown', onPointerDown, true);
    states.observe(root, { attributes: true, attributeFilter: ['data-collapsed'] });
    const detachKeyTips = attachKeyTips(root);
    root.dataset.ready = '';

    return keepHandle(root, {
        dispose() {
            root.removeEventListener('click', onClick);
            root.removeEventListener('dblclick', onDoubleClick);
            root.removeEventListener('keydown', onKeyDown);
            root.removeEventListener('focusout', onFocusOut);
            tabKey.dispose();
            document.removeEventListener('pointerdown', onPointerDown, true);
            states.disconnect();
            detachKeyTips();
            delete root.dataset.ready;
            delete root.dataset.peek;
        },
    });
}
