import { createTypeahead } from './typeahead.js';
import { watchForUnnamedOptions } from './unnamed-options.js';
import { announceMatches, filterOptions, optionChanges } from './option-filter.js';
import { callDotNet } from './dotnet-call.js';
import { isComposing } from './composing.js';
import { movableOptions } from './option-reasons.js';
import { keepHandle } from './handles.js';
import { createVirtualOptions, keepInView } from './virtual-options.js';

// How many option ids go to the server in one call, to stay within a circuit's message size limit.
const rangeBatch = 100;

// Keys and the active option stay in the browser; choosing clicks the option, which reaches the server.
export function attachListBox(listbox, events) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!listbox) {
        return null;
    }

    // Marks that the keys work, which tests wait for.
    listbox.dataset.ready = '';
    const unnamed = watchForUnnamedOptions(listbox);
    const { isVirtual, count, place, atPlace, hold, newTicket, reach } = createVirtualOptions(listbox);
    // An option the server removes, such as one moved to another list, can't stay the active one, and one it adds is
    // filtered like the rest. The active one stays in view when it moves; only the list scrolls, not the page.
    const removals = new MutationObserver(records => {
        if (active && !listbox.contains(active)) {
            findActiveAgain();
        } else if (active && records.some(record => [...record.addedNodes].includes(active))) {
            keepInView(listbox, active);
            hold(active);
        }

        applyFilter();
    });
    removals.observe(listbox, optionChanges);
    const label = listbox.ownerDocument.getElementById(listbox.getAttribute('aria-labelledby'));
    let active = null;
    // Where a range from a Shift+click starts.
    let rangeFrom = null;
    // Where a range from Shift+Space starts: the option last chosen or toggled by a key or a click.
    let lastToggled = null;
    // A press sets the active option before focus arrives, so onFocus keeps it there.
    let pressed = false;
    // What was chosen when focus left, to tell whether code has changed it since.
    let chosenWhenLeft = null;
    // The option last chosen in a single listbox, by a key, the pointer or assistive technology. Until the server's
    // render arrives, aria-selected can be left over from an earlier choice, so only a move onto this option that
    // shows it chosen can skip choosing it.
    let lastChosen = null;
    // The item Alt+Up or Alt+Down marked itself, to move it, until the user marks or unmarks any.
    let markedToMove = null;
    const typing = createTypeahead();

    const disabled = () => listbox.getAttribute('aria-disabled') === 'true';
    const multiple = () => listbox.getAttribute('aria-multiselectable') === 'true';
    // What the keys can choose: the options a filter shows that aren't off.
    const enabled = () => [...listbox.querySelectorAll('[role="option"]:not([aria-disabled="true"]):not([hidden])')];
    const selected = () => listbox.querySelector(
        '[role="option"][aria-selected="true"]:not([aria-disabled="true"]):not([hidden])');
    const isSelected = option => option.getAttribute('aria-selected') === 'true';

    const setActive = option => {
        active?.removeAttribute('data-active');
        active = option ?? null;
        if (active) {
            active.setAttribute('data-active', '');
            listbox.setAttribute('aria-activedescendant', active.id);
            // An option drawn after focus has left the list doesn't scroll the page back to it.
            if (isVirtual() && !pressed && !listbox.matches(':focus')) {
                keepInView(listbox, active);
            } else {
                active.scrollIntoView({ block: 'nearest' });
            }
        } else {
            listbox.removeAttribute('aria-activedescendant');
        }

        hold(active);
    };
    // A virtualized list draws an option again once it scrolls back into the page, so the active one is found by its
    // id. Scrolled out of the page it stays active, unless the list has ended or another option has taken its place.
    const findActiveAgain = () => {
        const again = listbox.ownerDocument.getElementById(active.id);
        // An option moved to another list can keep its id there.
        if (listbox.contains(again)) {
            const moved = place(again) !== place(active);
            active = again;
            again.setAttribute('data-active', '');
            listbox.setAttribute('aria-activedescendant', again.id);
            if (moved) {
                keepInView(listbox, again);
                hold(again);
            }
        } else if (!isVirtual() || place(active) >= count() || atPlace(place(active))) {
            setActive(null);
        } else {
            listbox.removeAttribute('aria-activedescendant');
        }
    };
    const activeIsAway = () => active !== null && !active.isConnected;
    // Scrolls to the active option when it's out of the page, and leaves none active when it's gone.
    const bringActiveBack = async () => {
        await reach(place(active), 1, () => true);
        setActive(activeIsAway() ? null : active);
    };
    // Drawing an option of a virtualized list can take a trip to the server, so each key there waits for the one before
    // it. A press, or a new filter, ends those still waiting. The repeats of a held key don't line up, or the list would
    // go on moving after the key is let go.
    let waiting = Promise.resolve();
    let inLine = 0;
    let presses = 0;
    const inTurn = (action, repeated = false) => {
        if (!isVirtual()) {
            action();
            return;
        }

        if (repeated && inLine > 0) {
            return;
        }

        inLine++;
        const started = presses;
        const run = () => started === presses ? action() : undefined;
        const leave = () => {
            inLine--;
        };
        waiting = waiting.then(run, run).then(leave, leave);
    };
    const endWaiting = () => {
        presses++;
        newTicket();
    };
    const userToggled = option => {
        lastToggled = option;
        markedToMove = null;
    };
    // A single listbox chooses the option it moves to, as a native list does; Shift extends a multiple one.
    const moveTo = (option, extend) => {
        if (!option) {
            return;
        }

        setActive(option);
        if (lastChosen && !listbox.contains(lastChosen)) {
            lastChosen = null;
        }

        // Shift+Arrow only adds: a click would toggle, and the page may not yet show the option the last Shift+Arrow
        // chose.
        if (multiple()) {
            if (extend) {
                userToggled(option);
                chooseRange([option], false, true);
            }

            return;
        }

        const chosen = isSelected(option) && (lastChosen === null || lastChosen === option);
        if (!chosen) {
            option.click();
        }
    };
    const step = by => {
        const options = movableOptions(listbox);
        // An option the server removed is gone from the list, so the move starts over from the top.
        const index = options.indexOf(active);
        return options[Math.min(Math.max(index + by, 0), options.length - 1)];
    };
    // Goes to the first option the keys stop on, from a place on in the step's direction, or back the other way when
    // there's none.
    const goTo = async (index, by, then) => {
        const at = Math.min(Math.max(index, 0), count() - 1);
        const option = await reach(at, by);
        const target = option === null ? await reach(at, -by) : option;
        if (target) {
            then(target);
        }
    };
    const isEnabled = option => option.getAttribute('aria-disabled') !== 'true';
    // Where a move starts in a virtualized list with no active option: at the chosen one.
    const placeNow = () => place(active) ?? chosenNow() ?? -1;
    // Moves by some options, or to one end.
    const moveBy = (by, then) => isVirtual() ? goTo(placeNow() + by, Math.sign(by), then) : then(step(by));
    const moveToEnd = (last, then) => isVirtual() ? goTo(last ? count() - 1 : 0, last ? -1 : 1, then)
        : then(movableOptions(listbox).at(last ? -1 : 0));
    // Goes to the option that starts with what has been typed. A letter whose turn comes after more were typed leaves
    // the search to the last of them.
    let typedKeys = 0;
    const moveToTyped = key => {
        if (!isVirtual()) {
            moveTo(typing.find(movableOptions(listbox), active ?? selected(), key));
            return;
        }

        const typed = typing.type(key);
        const typedKey = ++typedKeys;
        inTurn(async () => {
            if (typedKey === typedKeys) {
                const index = await callDotNet(events, 'OnFind', placeNow(), typed);
                if (index >= 0) {
                    await goTo(index, 1, moveTo);
                }
            }
        });
    };
    // The filter box comes and goes with Filterable, so it's looked up each time; the listbox's parent stays put.
    const body = listbox.parentElement;
    const filterBox = () => body.querySelector(':scope > [data-part="filter"]');
    const query = () => filterBox()?.value.trim() ?? '';
    // Matching works as a select's filter does. Once the filter box is removed the pass runs one last time to show
    // what it hid, so a list that never filters keeps its empty groups.
    let filtered = false;
    // What the server filters a virtualized list by.
    let sent = '';
    const applyFilter = async () => {
        if (!filtered && !filterBox()) {
            return;
        }

        filtered = !!filterBox();
        if (isVirtual() && sent !== query()) {
            const text = sent = query();
            setActive(null);
            endWaiting();
            await (waiting = callDotNet(events, 'OnFilter', text));
            if (sent !== text) {
                return;
            }
        }

        // The server has filtered the options of a virtualized list, so none of those drawn is hidden.
        filterOptions(listbox, query(), body.querySelector(':scope > [data-part="no-results"]'),
            () => isVirtual() ? false : null, () => isVirtual() && count() > 0);
        if (filtered) {
            announceMatches(listbox, body.querySelector(':scope > [data-part="result-count"]'), !query() ? 0
                : isVirtual() ? count() : listbox.querySelectorAll('[role="option"]:not([hidden])').length);
        } else {
            for (const group of listbox.querySelectorAll('[role="group"][hidden]')) {
                group.hidden = false;
            }
        }

        if (active?.hidden) {
            setActive(null);
        }
    };
    const onFilterInput = event => {
        if (event.target === filterBox()) {
            applyFilter();
        }
    };
    // Down Arrow moves from the filter into the list, where the other keys work.
    const onFilterKeyDown = event => {
        if (event.target === filterBox() && event.key === 'ArrowDown' && !event.altKey && !isComposing(event)) {
            event.preventDefault();
            listbox.focus();
        }
    };
    // Adding or removing the filter box filters the options again right away.
    const filterShown = new MutationObserver(applyFilter);
    filterShown.observe(body, { childList: true });

    const rowsShown = () => Math.max(1, Math.floor(listbox.clientHeight / (enabled()[0]?.offsetHeight || 1)));
    // The options from one option through another, in either direction; one that's gone starts at the other. The server
    // leaves out those that are off.
    const between = (from, to) => {
        const options = movableOptions(listbox);
        const [start, end] = [options.indexOf(from), options.indexOf(to)];
        return options.slice(Math.min(start < 0 ? end : start, end), Math.max(start, end) + 1);
    };
    // A range reaches the server as one change to the value, not as a click on each option.
    // A range is a Shift+click, a Shift+Arrow, or Ctrl+A over the options a filter shows.
    const chooseRange = async (options, all, keyboard = all) => {
        const ids = options.map(option => option.id);
        for (let start = 0; start < ids.length; start += rangeBatch) {
            const last = start + rangeBatch >= ids.length;
            await callDotNet(events, 'OnChooseRange', ids.slice(start, start + rangeBatch), last, all, keyboard);
        }
    };

    const chooseBetween = (from, to, keyboard) => isVirtual()
        ? callDotNet(events, 'OnChooseBetween', from?.id ?? null, to.id, keyboard)
        : chooseRange(between(from, to), false, keyboard);

    // Focus arrives before the click, so the option under the pointer becomes active first and focus doesn't
    // scroll the list away from it.
    const onPointerDown = event => {
        const option = event.target.closest('[role="option"]:not([aria-disabled="true"])');
        if (option && !disabled()) {
            pressed = true;
            rangeFrom = active;
            endWaiting();
            setActive(option);
        }
    };
    // Runs first, so the option's own click doesn't toggle it as well.
    const onClick = event => {
        const option = event.target.closest('[role="option"]:not([aria-disabled="true"])');
        if (option && !multiple() && !disabled()) {
            lastChosen = option;
        }

        if (option && multiple() && !disabled()) {
            userToggled(option);
            if (event.shiftKey) {
                event.stopPropagation();
                chooseBetween(rangeFrom, option, false);
            }
        }
    };
    // The chosen option, or its place in a virtualized list, whose chosen option may not be in the page.
    const chosenNow = () => !isVirtual() ? selected()
        : 'chosen' in listbox.dataset ? Number(listbox.dataset.chosen) : null;
    const onFocus = () => {
        if (disabled()) {
            return;
        }

        const byPress = pressed;
        inTurn(async () => {
            const chosen = chosenNow();
            const moved = !multiple() && !byPress && chosen !== null && chosen !== chosenWhenLeft;
            if (!moved && activeIsAway()) {
                await bringActiveBack();
            }

            if (moved || !active) {
                const option = isVirtual() ? await reach(chosen ?? 0, 1, isEnabled) : chosen ?? enabled()[0];
                if (option) {
                    setActive(option);
                }
            }
        });
    };
    // Blur ends a press, but one that became a scroll never took focus, so pointercancel has to end it too.
    const forgetPress = () => {
        pressed = false;
    };
    const onBlur = () => {
        forgetPress();
        chosenWhenLeft = chosenNow();
    };
    const chooseActive = async extend => {
        if (activeIsAway()) {
            await bringActiveBack();
        }

        if (active && multiple() && extend) {
            markedToMove = null;
            chooseBetween(lastToggled ?? active, active, true);
        } else if (active && multiple()) {
            active.click();
        } else {
            moveTo(active);
        }
    };
    const onKeyDown = event => {
        const key = event.key;
        if (multiple() && !disabled() && (event.ctrlKey || event.metaKey) && !event.altKey && !event.shiftKey
            && key.toLowerCase() === 'a') {
            event.preventDefault();
            markedToMove = null;
            // While a filter narrows the list, only the options it shows are chosen. For a virtualized list, the server
            // knows which those are.
            inTurn(() => query() && !isVirtual() ? chooseRange(enabled(), true) : callDotNet(events, 'OnChooseAll'));
            return;
        }

        // Shift+Home and Shift+End, with Ctrl or Cmd or without, choose from the active option to the first or last.
        if (multiple() && !disabled() && event.shiftKey && !event.altKey && (key === 'Home' || key === 'End')) {
            event.preventDefault();
            inTurn(() => {
                const from = active;
                return moveToEnd(key === 'End', to => {
                    if (to) {
                        setActive(to);
                        userToggled(to);
                        chooseBetween(from, to, true);
                    }
                });
            });

            return;
        }

        // Alt+Up and Alt+Down press a transfer list's Move up and Move down, which move only marked items. So the
        // active one is marked first when nothing is, or in place of the item these keys marked before when the user
        // has marked and unmarked nothing since.
        const order = listbox.closest('.tb-transfer-list [data-part="chosen"]')?.parentElement
            .querySelector(':scope > [data-part="order"]');
        if (order && !disabled() && event.altKey && !event.ctrlKey && !event.metaKey && !event.shiftKey
            && (key === 'ArrowUp' || key === 'ArrowDown')) {
            event.preventDefault();
            inTurn(async () => {
                if (activeIsAway()) {
                    await bringActiveBack();
                }

                if (active && !isSelected(active) && (chosenNow() === null || markedToMove)) {
                    lastToggled = markedToMove = active;
                    callDotNet(events, 'OnChooseOnly', active.id);
                }

                order.querySelector(`[data-part="${key === 'ArrowUp' ? 'move-up' : 'move-down'}"]`).click();
            }, event.repeat);

            return;
        }

        if (disabled() || event.ctrlKey || event.metaKey || event.altKey) {
            return;
        }

        switch (key) {
            case 'ArrowDown':
                inTurn(() => moveBy(1, option => moveTo(option, event.shiftKey)), event.repeat);
                break;
            case 'ArrowUp':
                inTurn(() => moveBy(-1, option => moveTo(option, event.shiftKey)), event.repeat);
                break;
            case 'Home':
                inTurn(() => moveToEnd(false, moveTo));
                break;
            case 'End':
                inTurn(() => moveToEnd(true, moveTo));
                break;
            case 'PageDown':
                inTurn(() => moveBy(rowsShown(), moveTo), event.repeat);
                break;
            case 'PageUp':
                inTurn(() => moveBy(-rowsShown(), moveTo), event.repeat);
                break;
            case ' ':
                if (typing.typing()) {
                    moveToTyped(key);
                } else {
                    inTurn(() => chooseActive(event.shiftKey));
                }

                break;
            default:
                if (key.length !== 1) {
                    return;
                }

                moveToTyped(key);
                break;
        }

        event.preventDefault();
    };
    // The label names the listbox without a for attribute, so a click on it doesn't focus the listbox by itself.
    const onLabelClick = () => {
        if (!disabled()) {
            listbox.focus();
        }
    };

    listbox.addEventListener('pointerdown', onPointerDown);
    listbox.addEventListener('click', onClick, { capture: true });
    listbox.addEventListener('focus', onFocus);
    listbox.addEventListener('blur', onBlur);
    listbox.addEventListener('pointercancel', forgetPress);
    listbox.addEventListener('keydown', onKeyDown);
    label?.addEventListener('click', onLabelClick);
    body.addEventListener('input', onFilterInput);
    body.addEventListener('keydown', onFilterKeyDown);
    // Text may have been typed into the filter before the script attached.
    applyFilter();
    return keepHandle(listbox, {
        dispose() {
            endWaiting();
            unnamed.disconnect();
            removals.disconnect();
            listbox.removeEventListener('pointerdown', onPointerDown);
            listbox.removeEventListener('click', onClick, { capture: true });
            listbox.removeEventListener('focus', onFocus);
            listbox.removeEventListener('blur', onBlur);
            listbox.removeEventListener('pointercancel', forgetPress);
            listbox.removeEventListener('keydown', onKeyDown);
            label?.removeEventListener('click', onLabelClick);
            filterShown.disconnect();
            body.removeEventListener('input', onFilterInput);
            body.removeEventListener('keydown', onFilterKeyDown);
        },
    });
}
