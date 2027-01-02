// Blazor runs this initializer itself, so consumers add no script tags.
import './pointer-origin.js';
import './resting-pointer.js';
import './read-only.js';
import './select-early-click.js';
import { watchPageWidths } from './number-field.js';
import { focusMarksOnPage } from './autofocus.js';
import './force-load.js';
import './password-reveal.js';
import './code-field.js';
import './form.js';
import { focusMarkedForms, forgetMarks, showEachFormsChecks } from './static-form.js';
import './file-upload.js';
import './accordion.js';
import './pagination.js';
import { settleStaticPanelStops } from './tabs.js';
import './lightbox.js';
import './tree-select.js';
import './field-box.js';
import './range-slider.js';
import './slider-keys.js';
import './radio-keys.js';
import './chip.js';
import './closing-popups.js';
import './tooltip.js';
import './throttled-input.js';
import './debounced-input.js';
import './text-count.js';
import './text-copy.js';
import './moved-press.js';
import './field-leave.js';
import { measurePageScrollbar } from './page-scroll.js';
import { restorePaletteStyle } from './theme.js';
import { keepStylesheets } from './component-stylesheets.js';
import { isApple } from './platform.js';
import { hasOtherWindows } from './pages.js';
import { checkStylesheets, checkTokens } from './stylesheet-check.js';
// Loaded late, it would leave a blocking focus scope that has already gone holding Tab.
import './blocking-region.js';
// Every module that another one imports loads here too, so a component's module finds its imports already loaded.
import './anchored-position.js';
import './composing.js';
import './digits.js';
import './dotnet-call.js';
import './focus-scope.js';
import './full-screen.js';
import { letGoOfOldHandles } from './handles.js';
import './grip-drag.js';
import './held-key.js';
import './pages.js';
import './pointer-drag.js';
import './press.js';
import './bar-drag.js';
import './roving-focus.js';
import './scroll-edges.js';
import './scroll-parent.js';
import './scroll-stops.js';
import './scroll-window.js';
import './svg-to-png.js';
import './swipe.js';
import './autocomplete.js';
import './browser.js';
import './date-grid.js';
import './scheduler-move.js';
import './scheduler-timeline.js';
import './dialog.js';
import './drawer.js';
import './field.js';
import './field-slots.js';
import './inert.js';
import './mention-suggestions.js';
import './move-group.js';
import { forwardToo } from './pop-out.js';
import './ribbon-key-tips.js';
import './rich-text-find.js';
import './rich-text-floating-toolbar.js';
import './option-filter.js';
import './option-reasons.js';
import './overlay.js';
import './shortcuts.js';
import './toolbar.js';
import './token-names.js';
import './tree-drop.js';
import './typeahead.js';
import './unnamed-options.js';
import './virtual-options.js';

// data-tb-script tells a test on a static page that its controls work; data-tb-apple makes the styles show Mod as ⌘.
// data-tb-navigated says an enhanced navigation has left the first page. TbRoot's mark speaks only for that page when
// interactivity is set page by page, so the mark comes off, and a test passes over it once this is set, even when the
// mark first renders afterward. Blazor also raises enhancedload on the first page, as its streamed content lands, so
// only a new address counts. This module can load after a navigation, while the session starts, so the first page is
// the one the browser loaded the document for.
const address = url => url.pathname + url.search;
const firstPage = address(new URL(performance.getEntriesByType('navigation')[0]?.name ?? location.href));
let navigated = false;
const markRoot = () => {
    document.documentElement.dataset.tbScript = '';
    navigated ||= address(location) !== firstPage;
    if (navigated) {
        document.documentElement.dataset.tbNavigated = '';
        document.querySelectorAll('[data-tb-interactive][data-tb-session]')
            .forEach(mark => mark.removeAttribute('data-tb-interactive'));
    }

    if (isApple()) {
        document.documentElement.dataset.tbApple = '';
    }
};
markRoot();

// A page rendered as static SSR has no interactive check, so TbRoot's mark asks for one, once per document.
let stylesheetsChecked = false;
const checkStaticStylesheets = () => {
    const mark = document.querySelector('template[data-tb-check-unlayered], template[data-tb-check-tokens]');
    if (mark && !stylesheetsChecked) {
        stylesheetsChecked = true;
        if (mark.hasAttribute('data-tb-check-unlayered')) {
            checkStylesheets();
        }

        if (mark.hasAttribute('data-tb-check-tokens')) {
            checkTokens();
        }
    }
};

// Blazor calls onCircuitClosed once a circuit is gone for good, such as just before it resumes the page on a new one.
export function beforeServerStart(options) {
    options.circuitHandlers = [...options.circuitHandlers ?? [], { onCircuitClosed: letGoOfOldHandles }];
}

// Blazor Web Apps call afterWebStarted; standalone WebAssembly and older hosts call afterStarted.
export function afterWebStarted(blazor) {
    registerEvents(blazor);
    checkStaticStylesheets();
    // An enhanced navigation copies the server's <html>, which has no theme, so the one the page showed goes back.
    blazor.addEventListener('enhancedload', () => {
        if (globalThis.trailblazorTheme) {
            Object.assign(document.documentElement.dataset, globalThis.trailblazorTheme);
        }

        restorePaletteStyle();
        keepStylesheets();

        // The navigation removed the root's inline style and marks too, and the root may not have resized.
        measurePageScrollbar();
        markRoot();
        watchPageWidths();
        settleStaticPanelStops();
        forgetMarks();
        showEachFormsChecks();
        // AutoFocus first, so a failed post's first error takes focus last.
        focusMarksOnPage();
        focusMarkedForms();
        checkStaticStylesheets();
    });
}

export function afterStarted(blazor) {
    registerEvents(blazor);
}

let registered = false;

function registerEvents(blazor) {
    if (registered) {
        return;
    }

    registered = true;
    // Blazor listens for each of these on this page's document, so a panel that shows in a browser window of its own
    // has to send them on from there.
    const register = (name, options) => {
        forwardToo(options.browserEventName);
        blazor.registerCustomEventType(name, options);
    };

    // A number input reports text it can't parse as an empty value; badInput tells that apart from a cleared field.
    // Going to or from such text in an empty field fires no change event, so leaving the field reports too.
    const numberEventArgs = event => ({ value: event.target.value, badInput: event.target.validity.badInput });
    register('tbnumberchange', { browserEventName: 'change', createEventArgs: numberEventArgs });
    register('tbnumberleave', { browserEventName: 'focusout', createEventArgs: numberEventArgs });
    register('tbnumberinput', { browserEventName: 'input', createEventArgs: numberEventArgs });
    // number-field.js sends these for Page Up and Page Down, and for a held step button. The browser event has a name
    // of its own, since one matching the Blazor event's name would reach the handler twice.
    register('tbnumberstep',
        { browserEventName: 'tb-number-step', createEventArgs: event => event.detail });

    // A field's OnFocus and OnBlur count only focus that crosses its root, not moves between its own parts. The edit
    // around such a field, a data grid's cell or row edit, a tree row's rename or an in-place editor that saves on blur,
    // has a root of its own, and Blazor hands every handler the same arguments, so each root gets its own answer.
    const fieldFocusEventArgs = event => {
        const crosses = root => !root || !root.contains(event.relatedTarget);
        return {
            crossesField: crosses(event.target.closest?.('[data-tb-focus-root]')),
            crossesEdit: crosses(event.target.closest?.('[data-tb-focus-root="edit"]')),
        };
    };
    register('tbfocusenter',
        { browserEventName: 'focusin', createEventArgs: fieldFocusEventArgs });
    // A field stays its document's active element when its window loses focus, as when the user looks something up in
    // another app. The edit around it then waits for them, unless they may have gone to another window of this app.
    const fieldLeaveEventArgs = event => {
        const args = fieldFocusEventArgs(event);
        const isWaiting = event.target === event.target.ownerDocument.activeElement && !hasOtherWindows();
        return { ...args, crossesEdit: args.crossesEdit && !isWaiting };
    };
    // A text field's OnEnter hears an Enter pressed and released in the same field, after the change it commits; the
    // server hears no other key. An Enter that ends an input method composition doesn't count, and Safari marks it only
    // with keyCode 229.
    let enterDown = null;
    document.addEventListener('keydown', event => {
        enterDown = event.key === 'Enter' && !event.isComposing && event.keyCode !== 229 ? event.target : null;
    }, true);
    document.addEventListener('keyup', event => {
        if (event.key === 'Enter' && event.target === enterDown) {
            enterDown = null;
            event.target.dispatchEvent(new CustomEvent('tb-enter', { bubbles: true }));
        }
    }, true);
    register('tbenter', { browserEventName: 'tb-enter' });
    register('tbfocusleave',
        { browserEventName: 'focusout', createEventArgs: fieldLeaveEventArgs });
    // field-leave.js sends this to a field that's checked as the user leaves it.
    register('tbleave', { browserEventName: 'tb-leave' });
    // A label can't take focus, so pressing one sends focus to the page, then back when its click focuses the box.
    // In a field that already holds focus, the press leaves focus where it is, so moving between options isn't leaving.
    // A link or other control inside a label still takes focus when pressed.
    const ownPress = 'a[href], button, input, select, textarea, summary, [tabindex], [contenteditable]';
    document.addEventListener('mousedown', event => {
        const target = /** @type {Element} */ (event.target);
        const root = target.closest?.('[data-tb-focus-root]');
        const label = target.closest?.('label');
        if (event.button === 0 && root?.contains(root.ownerDocument.activeElement) && label
            && !label.contains(target.closest(ownPress))) {
            event.preventDefault();
        }
    }, true);

    // A press on a field's show-password button leaves focus, and the caret, in the field.
    document.addEventListener('mousedown', event => {
        const field = /** @type {Element} */ (event.target).closest?.('.tb-field [data-part="reveal"]')
            ?.closest('.tb-field');
        if (event.button === 0 && field?.contains(field.ownerDocument.activeElement)) {
            event.preventDefault();
        }
    }, true);

    // Safari and Firefox on macOS don't focus a pressed button, so pressing an edit's own Save or Cancel, in a data
    // grid's row or an in-place editor that saves on blur, would leave the edit, and save it, before the click. The
    // press keeps focus in the field, which then sends the change that leaving it would have, so its text commits.
    document.addEventListener('mousedown', event => {
        const edit = /** @type {Element} */ (event.target).closest?.('[data-tb-edit-actions] button')
            ?.closest('[data-tb-focus-root="edit"]');
        const active = edit?.ownerDocument.activeElement;
        if (event.button !== 0 || !edit?.contains(active)) {
            return;
        }

        event.preventDefault();
        if (active.matches('input, select, textarea')) {
            active.dispatchEvent(new Event('change', { bubbles: true }));
        }
    }, true);

    // A click on a data grid row says whether the row should ignore it, as when it landed on a control in the row,
    // whose click is the control's own.
    const rowControls = 'a[href], button, input, select, textarea, label, summary, [contenteditable], '
        + '[role="button"], [role="checkbox"], [role="combobox"], [role="switch"], [role="link"]';
    // A drag ends in a click where it was released. Enter clicks a row with detail 0, so it never counts as a drag.
    const dragThreshold = 4;
    let pressedAt = null;
    document.addEventListener('pointerdown', event => pressedAt = { x: event.clientX, y: event.clientY }, true);
    const endsTextDrag = event => event.detail === 1 && !event.target.ownerDocument.getSelection().isCollapsed
        && pressedAt !== null && Math.hypot(event.clientX - pressedAt.x, event.clientY - pressedAt.y) >= dragThreshold;
    // A press that selected cells, by dragging across them or with Shift, ends in a click the row ignores.
    const cellGesture = event => !!event.target.closest?.('table[data-cell-gesture]');
    // The second click of a double-click leaves the row alone, so it doesn't toggle the row's selection back or raise
    // its click again. So does a drag that selects the row's text or its cells, and any click in an edit, such as
    // choosing an option.
    register('tbrowclick', {
        browserEventName: 'click',
        createEventArgs: event => ({
            ignored: !!event.target.closest?.(rowControls) || !!event.target.closest?.('[data-part=editor]')
                || event.detail > 1 || endsTextDrag(event) || event.detail > 0 && cellGesture(event),
            shiftKey: event.shiftKey,
            input: event.detail > 0 ? 'pointer' : 'keyboard',
        }),
    });
    // The grid's script raises these only for their keys and clicks, so other keys cost no trip to the server.
    // Each browser event's name differs from the registered one, since Blazor would otherwise handle it twice.
    register('tbrowextend', {
        browserEventName: 'tb-row-extend',
        createEventArgs: event => ({ from: event.detail }),
    });
    register('tbrowfocus', { browserEventName: 'tb-row-focus', createEventArgs: () => ({}) });
    register('tbcellrange', {
        browserEventName: 'tb-cell-range',
        createEventArgs: event => event.detail,
    });
    register('tbcellscopy', { browserEventName: 'tb-cells-copy', createEventArgs: () => ({}) });
    register('tbcellspaste', { browserEventName: 'tb-cells-paste', createEventArgs: event => event.detail });
    register('tbcellsundo', { browserEventName: 'tb-cells-undo', createEventArgs: () => ({}) });
    register('tbcellsredo', { browserEventName: 'tb-cells-redo', createEventArgs: () => ({}) });
    register('tbcellsfill', { browserEventName: 'tb-cells-fill', createEventArgs: () => ({}) });
    register('tbsignaturestroke', {
        browserEventName: 'tb-signature-stroke',
        createEventArgs: event => ({ points: event.detail.points }),
    });
    register('tbcolumnwindow', {
        browserEventName: 'tb-column-window',
        createEventArgs: event => event.detail,
    });
    register('tbtreedrop', {
        browserEventName: 'tb-tree-drop',
        createEventArgs: event => event.detail,
    });
    register('tbcontextmenuopen', {
        browserEventName: 'tb-context-menu-open',
        createEventArgs: event => ({ key: event.detail.key, request: event.detail.request }),
    });
    register('tbcolumnwidths', {
        browserEventName: 'tb-column-widths',
        createEventArgs: event => ({ widths: event.detail.widths }),
    });
    register('tbcolumnkeyresize', { browserEventName: 'tb-column-key-resize', createEventArgs: event => event.detail });
    register('tbcolumnorder', {
        browserEventName: 'tb-column-order',
        createEventArgs: event => ({ order: event.detail.order }),
    });
    register('tbselectall', { browserEventName: 'tb-select-all', createEventArgs: () => ({}) });
    register('tbhotkey', { browserEventName: 'tb-hotkey', createEventArgs: () => ({}) });
    register('tbtooltipdismiss', { browserEventName: 'tb-tooltip-dismiss', createEventArgs: () => ({}) });
    register('tbcharactersleft',
        { browserEventName: 'tb-characters-left', createEventArgs: event => ({ left: event.detail }) });
    register('tbtreefilterdown', {
        browserEventName: 'tb-tree-filter-down',
        createEventArgs: () => ({}),
    });
    register('tbrichtextchange', {
        browserEventName: 'tb-rich-text-change',
        createEventArgs: event => ({ html: event.detail.html, continues: event.detail.continues }),
    });
    register('tbrichtextpaste', {
        browserEventName: 'tb-rich-text-paste',
        createEventArgs: event => ({ html: event.detail.html, continues: event.detail.continues }),
    });
    register('tbrichtextlink', {
        browserEventName: 'tb-rich-text-link',
        createEventArgs: event => ({ link: event.detail.link, insert: event.detail.insert }),
    });
    register('tbrichtextimage', { browserEventName: 'tb-rich-text-image', createEventArgs: () => ({}) });
    register('tbrichtextused', {
        browserEventName: 'tb-rich-text-used',
        createEventArgs: event => ({ action: event.detail.action }),
    });
    register('tbrichtextformat', {
        browserEventName: 'tb-rich-text-format',
        createEventArgs: event => ({ name: event.detail.name, on: event.detail.on }),
    });
    register('tbtagadd', {
        browserEventName: 'tb-tag-add',
        createEventArgs: event => ({ text: event.detail.text }),
    });
    register('tbtagremove', {
        browserEventName: 'tb-tag-remove',
        createEventArgs: event => ({ key: event.detail.key, focus: event.detail.focus }),
    });
    register('tbeditstart', { browserEventName: 'tb-edit-start', createEventArgs: () => ({}) });

    register('tbeditkey', {
        browserEventName: 'tb-edit-key',
        createEventArgs: event => ({
            key: event.detail.key,
            isComposing: event.detail.isComposing,
            handled: event.detail.handled,
        }),
    });
}
