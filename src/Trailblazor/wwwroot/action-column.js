import { callDotNet } from './dotnet-call.js';
import { frames, watchSizes } from './pages.js';
import { keepHandle } from './handles.js';

// An action column: each row's actions are one Tab stop whose arrow keys move between them, and the header's hidden
// ruler, which holds every action, tells the server each one's width and the room in a row. One measure serves every
// row, and the server fits each row's own actions from it.
export function attachActionColumn(ruler, listener) {
    const header = ruler?.closest('th');
    const table = header?.closest('table');
    // Blazor passes null for an element that was removed before this call arrived.
    if (!table) {
        return null;
    }

    const column = header.dataset.column;
    const groupOf = element => {
        const group = element.closest?.('[data-part=actions]');
        const cell = group?.parentElement;
        return cell?.dataset.column === column && cell.closest('table') === table ? group : null;
    };
    const buttonsOf = group => [...group.querySelectorAll('button')].filter(button => !button.closest('[popover]'));
    const stopsOf = group => buttonsOf(group).filter(button => !button.disabled);

    let sequence = 0;
    let reported = null;
    const measure = () => {
        // A grid that isn't shown, such as one in a hidden tab, has nothing to measure.
        if (!ruler.checkVisibility()) {
            return;
        }

        const widthOf = element => element.getBoundingClientRect().width;
        const widths = [...ruler.querySelectorAll('[data-ruler-action]')].map(widthOf);
        // The ruler draws before the actions join the column; until they do, there's nothing to fit.
        if (widths.length === 0) {
            ruler.dataset.measured = sequence;
            return;
        }

        const more = widthOf(ruler.querySelector('[data-ruler-more]'));
        const gap = parseFloat(getComputedStyle(ruler).columnGap) || 0;
        const group = table.querySelector(
            `:scope > tbody > tr > td[data-column="${CSS.escape(column)}"] > [data-part=actions]`);
        const style = getComputedStyle(header);
        const room = group?.clientWidth
            ?? header.clientWidth - parseFloat(style.paddingInlineStart) - parseFloat(style.paddingInlineEnd);
        const report = [...widths, more, gap, room].join(' ');
        if (report !== reported) {
            reported = report;
            sequence++;
            callDotNet(listener, 'OnMeasure', sequence, widths, more, gap, room);
        }

        // Tests wait until the server's data-shown matches it, so the rows show what this measured.
        ruler.dataset.measured = sequence;
    };
    const frame = frames(ruler, measure);
    const resizes = watchSizes(() => frame.request());
    resizes.observe(header);
    resizes.observe(ruler);

    // Leaving a row's actions puts its Tab stop back on the first, as the server drew it, so a later render that moves
    // an action into the menu can't take the row's only stop with it.
    const moveStop = (group, stop) => {
        for (const button of buttonsOf(group)) {
            button.tabIndex = button === stop ? 0 : -1;
        }
    };
    const onKeyDown = event => {
        const group = groupOf(event.target);
        if (!group || event.target.closest('[popover]') || event.altKey || event.ctrlKey || event.metaKey) {
            return;
        }

        const stops = stopsOf(group);
        const index = stops.indexOf(event.target);
        if (index < 0) {
            return;
        }

        const rtl = getComputedStyle(group).direction === 'rtl';
        const target = {
            [rtl ? 'ArrowLeft' : 'ArrowRight']: stops[(index + 1) % stops.length],
            [rtl ? 'ArrowRight' : 'ArrowLeft']: stops[(index - 1 + stops.length) % stops.length],
            Home: stops[0],
            End: stops.at(-1),
        }[event.key];
        if (target) {
            // Caught on the way down, so the grid's own arrow keys don't move to another cell.
            event.preventDefault();
            event.stopPropagation();
            moveStop(group, target);
            target.focus();
        }
    };
    const onFocusOut = event => {
        const group = groupOf(event.target);
        if (group && !group.contains(event.relatedTarget)) {
            moveStop(group, stopsOf(group)[0]);
        }
    };
    table.addEventListener('keydown', onKeyDown, true);
    table.addEventListener('focusout', onFocusOut);
    frame.request();
    // Marks that the arrow keys work, which tests wait for.
    ruler.dataset.ready = '';

    return keepHandle(ruler, {
        // Call after the actions change, since a new label may not change the ruler's size. It reports even when the
        // numbers match the last report, since the server keeps widths by action and new actions need theirs.
        measure: () => {
            reported = null;
            frame.request();
        },
        dispose() {
            frame.cancel();
            resizes.disconnect();
            table.removeEventListener('keydown', onKeyDown, true);
            table.removeEventListener('focusout', onFocusOut);
            delete ruler.dataset.ready;
            delete ruler.dataset.measured;
        },
    });
}
