import { canMoveTo } from './option-reasons.js';

// At once, even under an app's scroll-behavior: smooth, so the list is where it was scrolled to when it's next measured.
const scrollBy = (listbox, top) => listbox.scrollBy({ top, behavior: 'instant' });

// Scrolls only the list, not the page.
export function keepInView(listbox, option) {
    const [box, frame] = [option.getBoundingClientRect(), listbox.getBoundingClientRect()];
    scrollBy(listbox, Math.min(box.top - frame.top, 0) + Math.max(box.bottom - frame.bottom, 0));
}

// Finds and reaches the options of a virtualized list: only those in view are in the page, each with its place.
export function createVirtualOptions(listbox) {
    const isVirtual = () => 'count' in listbox.dataset;
    const count = () => Number(listbox.dataset.count);
    const place = option => option?.dataset.index === undefined ? null : Number(option.dataset.index);
    const atPlace = index => listbox.querySelector(`[role="option"][data-index="${index}"]`);
    // Scrolls toward an option out of the page, from a drawn option's place and height.
    const scrollToward = index => {
        const near = listbox.querySelector('[role="option"][data-index]');
        if (near) {
            scrollBy(listbox, (index - place(near)) * near.offsetHeight
                + near.getBoundingClientRect().top - listbox.getBoundingClientRect().top);
        }
    };
    // The place held in view, or null. A drawing measures the options again, which moves what's in view, and on a slow
    // connection the drawings of earlier guesses still arrive after an option is found. So the option the keys went to
    // is brought back into view after each drawing, until something else scrolls the list.
    let held = null;
    let scrolledTo = 0;
    let drawings = 0;
    const maxDrawings = 20;
    // The browser itself scrolls back when the list gets shorter than where it was scrolled to.
    const scrolledAway = () =>
        Math.abs(listbox.scrollTop - Math.min(scrolledTo, listbox.scrollHeight - listbox.clientHeight)) > 1;
    const redrawn = new MutationObserver(() => {
        if (++drawings > maxDrawings || scrolledAway()) {
            release();
            return;
        }

        const option = atPlace(held);
        if (option) {
            keepInView(listbox, option);
        } else {
            scrollToward(held);
        }

        scrolledTo = listbox.scrollTop;
    });
    const release = () => {
        held = null;
        redrawn.disconnect();
    };
    const holdAt = index => {
        held = index;
        scrolledTo = listbox.scrollTop;
        drawings = 0;
        redrawn.observe(listbox, { childList: true, subtree: true });
    };
    // Holds an option in view, or none. The options of a list that isn't virtualized stay where they are.
    const hold = option => isVirtual() && place(option) !== null ? holdAt(place(option)) : release();
    // Only the newest search goes on. A newer one, or a key that moves without searching, takes a new ticket, and the
    // older search stops.
    let latest = 0;
    const newTicket = () => {
        release();
        return ++latest;
    };
    const isLatest = ticket => ticket === latest;
    // Brings an option that isn't in the page into view and waits for the server to draw it. A list just opened has
    // none drawn to measure from, and options of different heights can make a guess miss, so each drawing scrolls
    // closer. It gives up once nothing more is drawn for a while, and ends the search once something else has scrolled
    // the list.
    const optionWait = 2000;
    const render = (index, ticket) => new Promise(resolve => {
        let timer = 0;
        const done = () => {
            drawn.disconnect();
            clearTimeout(timer);
            const option = atPlace(index);
            if (!option && isLatest(ticket) && (held !== index || scrolledAway())) {
                newTicket();
            }

            resolve(option);
        };
        const wait = () => {
            clearTimeout(timer);
            timer = setTimeout(done, optionWait);
        };
        const drawn = new MutationObserver(() =>
            !isLatest(ticket) || atPlace(index) || held !== index ? done() : wait());
        drawn.observe(listbox, { childList: true, subtree: true });
        wait();
        scrollToward(index);
        holdAt(index);
    });
    // The first option at or past a place, in the step's direction, that the keys can stop on, or null. It gives
    // undefined once it's no longer the newest search.
    const reach = async (index, step, stopsOn = canMoveTo) => {
        const ticket = newTicket();
        for (let at = index; at >= 0 && at < count(); at += step) {
            const option = atPlace(at) ?? await render(at, ticket);
            if (!isLatest(ticket)) {
                return undefined;
            }

            if (!option) {
                return null;
            }

            if (stopsOn(option)) {
                return option;
            }
        }

        return null;
    };
    return { isVirtual, count, place, atPlace, hold, newTicket, isLatest, reach };
}
