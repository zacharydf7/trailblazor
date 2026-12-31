const isDigit = character => /\p{Nd}/u.test(character);

// Any decimal digit becomes its ASCII digit, as in TypedText.cs. Each run of digits in Unicode counts 0 to 9 in order,
// so a digit's value is its distance from the start of its run, modulo 10.
export const asciiDigits = (/** @type {string} */ text) => text.replace(/\p{Nd}/gu, digit => {
    const point = digit.codePointAt(0);
    let start = point;
    while (isDigit(String.fromCodePoint(start - 1))) {
        start--;
    }

    return String((point - start) % 10);
});

// The same for a number box, which takes a point as its decimal sign and no group sign, so Arabic's become those.
export const asciiNumber = (/** @type {string} */ text) =>
    asciiDigits(text).replaceAll('٫', '.').replaceAll('٬', '');
