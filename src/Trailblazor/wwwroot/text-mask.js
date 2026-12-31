import { isComposing } from './composing.js';
import { asciiDigits } from './digits.js';
import { keepHandle } from './handles.js';

// Fits a field's text to its masks as it is typed, the way TextMask.cs fits it on the server: 0 takes a digit, a a
// letter and * either, a ? after a token lets its slot stay empty, \ makes the next character literal, and every other
// character is shown as it is. An app's tokens, each a pattern and a case change, add to those three or replace them.
const builtIn = { '0': ['[0-9]'], 'a': ['\\p{L}'], '*': ['[\\p{L}\\p{Nd}]'] };
// A mask swapped for another can be disposed after its replacement attaches, so only the input's current mask
// clears its data-ready.
const current = new WeakMap();

const parse = (pattern, tokens) => {
    const parts = [];
    for (let index = 0; index < pattern.length; index++) {
        const character = pattern[index];
        if (character === '\\' && index + 1 < pattern.length) {
            parts.push({ literal: pattern[++index] });
        } else if (tokens.has(character)) {
            const optional = pattern[index + 1] === '?';
            if (optional) {
                index++;
            }

            parts.push({ token: tokens.get(character), optional });
        } else {
            parts.push({ literal: character });
        }
    }

    return parts;
};

// The case changes before the pattern checks the character. .NET changes one character into one, so a change into
// more, such as ß into SS, keeps the character, as TextMask.cs does. A digit of another script that the pattern doesn't
// take goes in as its ASCII digit.
const take = (token, character) => {
    const changed = token.change === 'Upper' ? character.toUpperCase()
        : token.change === 'Lower' ? character.toLowerCase() : character;
    const taken = changed.length === 1 ? changed : character;
    return [taken, asciiDigits(taken)].find(candidate => token.pattern.test(candidate));
};

// A digit in the pattern can be typed in any script.
const isLiteral = (literal, character) => literal === character || literal === asciiDigits(character);

const takenLater = (parts, index, character, hasLiterals) => parts.slice(index + 1).some(part =>
    (part.token ? take(part.token, character) !== undefined : hasLiterals && isLiteral(part.literal, character)));

// Each slot takes the next character that fits it, and literals show once a slot after them is filled, or the
// pattern's end is reached. Text passes over as much of a run of literals as it starts with, so "+447700" skips the
// "+44" but a typed 4 still fills the slot after a literal "+44 ". It returns where each slot's character came from
// and went (for the caret), how many characters it passed over, and whether every required slot is filled. Only
// characters some slot of the masks takes count as passed over, since the text fitted again holds the current mask's
// separators, such as "-" or "(", and they mustn't keep that mask ahead.
const fit = (masks, parts, text, hasLiterals) => {
    const slotTakes = character =>
        masks.some(mask => mask.some(part => part.token && take(part.token, character) !== undefined));
    let shown = '';
    let pending = '';
    let at = 0;
    let passedOver = 0;
    let ranOut = false;
    let complete = true;
    const slots = [];
    for (let index = 0; index < parts.length; index++) {
        const part = parts[index];
        if (part.literal !== undefined) {
            let run = '';
            while (index < parts.length && parts[index].literal !== undefined) {
                run += parts[index++].literal;
            }

            index--;
            pending += run;
            for (let matched = 0; hasLiterals && matched < run.length && at < text.length
                && isLiteral(run[matched], text[at]); matched++) {
                at++;
            }

            continue;
        }

        let taken;
        let leftEmpty = false;
        for (; at < text.length && (taken = take(part.token, text[at])) === undefined; at++) {
            // An optional slot leaves a character to a later part that takes it, such as the "-" in "aa?-000".
            if (part.optional && takenLater(parts, index, text[at], hasLiterals)) {
                leftEmpty = true;
                break;
            }

            passedOver += slotTakes(text[at]) ? 1 : 0;
        }

        if (leftEmpty) {
            continue;
        }

        if (at === text.length) {
            complete = parts.slice(index).every(later => !later.token || later.optional);
            ranOut = true;
            break;
        }

        shown += pending;
        pending = '';
        slots.push({ from: at, to: shown.length });
        shown += taken;
        at++;
    }

    if (!ranOut) {
        shown += pending;
    }

    return { shown, slots, complete, passedOver: passedOver + text.slice(at).split('').filter(slotTakes).length };
};

// Text fits the mask that skips the fewest of its characters; on a tie, one it fills wins, then the earlier one.
const fitBest = (masks, text, hasLiterals) => masks
    .map(parts => ({ parts, ...fit(masks, parts, text, hasLiterals) }))
    .reduce((best, next) => (next.passedOver < best.passedOver
        || (next.passedOver === best.passedOver && next.complete && !best.complete) ? next : best));

// .NET has already read each pattern, but JavaScript's Unicode mode refuses some that .NET takes, such as \- or
// [a-z-[aeiou]], so the error names the token.
const compile = (character, pattern) => {
    try {
        return new RegExp(`^(?:${pattern})$`, 'u');
    } catch (error) {
        throw new Error(`The mask token '${character}' has the pattern "${pattern}", which JavaScript can't read in `
            + `Unicode mode: ${error.message}`);
    }
};

export function createMask(input, patterns, appTokens) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!input) {
        return null;
    }

    const tokens = new Map(Object.entries({ ...builtIn, ...appTokens }).map(([character, [pattern, change]]) =>
        [character, { pattern: compile(character, pattern), change }]));
    const masks = patterns.map(pattern => parse(pattern, tokens));
    let before = '';
    const onBeforeInput = () => {
        before = input.value;
    };
    // Runs before Blazor hears the input, so the value it reads is already fitted.
    const onInput = event => {
        const caret = input.selectionEnd ?? input.value.length;
        let { parts, shown, slots } = fitBest(masks, input.value, true);
        let filled = fit(masks, parts, input.value.slice(0, caret), true).slots.length;
        // Backspace after a literal only removes the literal, which fitting puts back, so it takes the slot before it.
        if (event.inputType === 'deleteContentBackward' && shown === before && filled > 0) {
            const kept = slots.map(slot => input.value[slot.from]);
            kept.splice(filled - 1, 1);
            ({ shown, slots } = fitBest(masks, kept.join(''), false));
            filled--;
        }

        if (shown !== input.value) {
            input.value = shown;
            const place = filled === 0 ? 0 : slots[filled - 1].to + 1;
            input.setSelectionRange(place, place);
        }
    };

    // WebKit sends no change for text a script rewrote, so blur sends one for text changed since the last commit.
    let committed = input.value;
    const onCommit = () => {
        committed = input.value;
    };
    const commit = () => {
        if (input.value !== committed) {
            input.dispatchEvent(new Event('change', { bubbles: true }));
        }
    };
    // Enter commits the text too, so OnEnter and the form's submit, which come after it, see the fitted text. An Enter
    // that ends an input method's composition belongs to the input method, so it commits nothing.
    const onKeyDown = event => {
        if (event.key === 'Enter' && !isComposing(event)) {
            commit();
        }
    };

    input.addEventListener('beforeinput', onBeforeInput);
    input.addEventListener('input', onInput);
    input.addEventListener('focus', onCommit);
    input.addEventListener('change', onCommit);
    input.addEventListener('blur', commit);
    input.addEventListener('keydown', onKeyDown);
    input.dataset.ready = '';
    const mask = {
        dispose(unmasked = false) {
            if (current.get(input) === mask) {
                current.delete(input);
                if (!unmasked) {
                    delete input.dataset.ready;
                }
            }

            input.removeEventListener('beforeinput', onBeforeInput);
            input.removeEventListener('input', onInput);
            input.removeEventListener('focus', onCommit);
            input.removeEventListener('keydown', onKeyDown);
            input.removeEventListener('change', onCommit);
            input.removeEventListener('blur', commit);
        },
    };
    current.set(input, mask);
    return keepHandle(input, mask);
}
