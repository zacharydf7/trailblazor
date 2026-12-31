import { textOf } from './option-reasons.js';

// Matching ignores case and accents, as TextFold does on the server: lowercase first, in the culture the list was
// drawn in, so Turkish "İ" becomes "i", then without accents, so "eagle" finds "Éagle". Only the combining diacritical
// marks and Hebrew's and Arabic's vowel and cantillation marks go, since other scripts' marks are letters. Greek's
// final sigma becomes σ, the lowercase of Σ.
export const fold = (text, locale) => text.toLocaleLowerCase(locale).replace(/ς/g, 'σ').normalize('NFD')
    .replace(/[\u0300-\u036f\u0591-\u05bd\u05bf\u05c1-\u05c2\u05c4-\u05c5\u05c7\u064b-\u065f\u0670]/g, '')
    .replace(/[\u1ab0-\u1aff\u1dc0-\u1dff\u20d0-\u20ff\ufe20-\ufe2f]/g, '');

// The list's culture, or the browser's when it has none or the browser doesn't know it.
export const localeOf = listbox => {
    try {
        return Intl.getCanonicalLocales(listbox.dataset.culture || [])[0];
    } catch {
        return undefined;
    }
};

// The changes in a listbox that call for filtering again: options that come or go, and new text or keywords.
export const optionChanges = {
    childList: true, subtree: true, characterData: true, attributeFilter: ['data-text', 'data-keywords'],
};

// Hides the options whose text and keywords both lack the query, and the groups left empty, and shows the status's
// no-results text when none is left, unless the listbox holds its own `data-part="status"` message, such as an empty
// list's.
// ruleFor(option) returns true to hide an option or false to show it whatever the text, or null to let the text
// decide; moreLeft() says whether options not drawn yet still match, as in a virtualized list.
export function filterOptions(listbox, query, status, ruleFor = option => null, moreLeft = () => false) {
    const locale = localeOf(listbox);
    const folded = fold(query, locale);
    for (const option of listbox.querySelectorAll('[role="option"]')) {
        const words = `${textOf(option)}\n${option.dataset.keywords ?? ''}`;
        const hide = ruleFor(option) ?? !fold(words, locale).includes(folded);
        if (option.hidden !== hide) {
            option.hidden = hide;
        }
    }

    for (const group of listbox.querySelectorAll('[role="group"]')) {
        const hide = !group.querySelector('[role="option"]:not([hidden])');
        if (group.hidden !== hide) {
            group.hidden = hide;
        }
    }

    const text = folded && !listbox.querySelector('[role="option"]:not([hidden]), [data-part="status"]') && !moreLeft()
        ? status?.dataset.text : '';
    if (status && status.textContent !== text) {
        status.textContent = text;
    }
}

// Reads out how many options a filter shows, but only a changed count, so typing doesn't announce on every key.
export function announceMatches(listbox, status, count) {
    const text = count > 0 ? status.dataset.text.replace('{0}', count.toLocaleString(localeOf(listbox))) : '';
    if (status.textContent !== text) {
        status.textContent = text;
    }
}
