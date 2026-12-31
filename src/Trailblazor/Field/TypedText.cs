using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Trailblazor;

// Text typed in any script, as .NET's own parsers read it.
internal static partial class TypedText
{
    private static readonly ConditionalWeakTable<CultureInfo, CultureInfo> PlainCultures = [];

    // Any decimal digit, such as ٣, becomes its ASCII digit, as in digits.js.
    public static string AsciiDigits(string text) => Ascii.IsValid(text) ? text
        : string.Concat(text.EnumerateRunes().Select(rune =>
            Rune.GetUnicodeCategory(rune) == UnicodeCategory.DecimalDigitNumber
                ? ((int)Rune.GetNumericValue(rune)).ToString(CultureInfo.InvariantCulture) : rune.ToString()));

    // ASCII digits and no direction marks, to be read in the culture that Plain(culture) gives.
    public static string Plain(string text) => WithoutMarks(AsciiDigits(text));

    // As Plain does, with Arabic's decimal, group and percent signs turned into the culture's own. A culture that writes
    // Arabic's also takes "%", and a point between digits, which is what a number pad types.
    public static string PlainNumber(string text, CultureInfo culture)
    {
        var signs = Plain(culture).NumberFormat;
        var (point, percent) = (signs.NumberDecimalSeparator, signs.PercentSymbol);
        var number = Plain(text).Replace("٫", point, StringComparison.Ordinal)
            .Replace("٬", signs.NumberGroupSeparator, StringComparison.Ordinal)
            .Replace(percent == "٪" ? "%" : "٪", percent, StringComparison.Ordinal);
        return point == "٫" ? PointBetweenDigits().Replace(number, point) : number;
    }

    // The culture without the direction marks that Arabic, Persian, Hebrew and Urdu write in dates or signs. Nobody
    // types those, so .NET wouldn't read "20/3/2026" or "-5" there.
    public static CultureInfo Plain(CultureInfo culture) => PlainCultures.GetValue(culture, static marked =>
    {
        var plain = (CultureInfo)marked.Clone();
        var (dates, numbers) = (plain.DateTimeFormat, plain.NumberFormat);
        dates.DateSeparator = WithoutMarks(dates.DateSeparator);
        dates.ShortDatePattern = WithoutMarks(dates.ShortDatePattern);
        numbers.NegativeSign = WithoutMarks(numbers.NegativeSign);
        numbers.PositiveSign = WithoutMarks(numbers.PositiveSign);
        numbers.PercentSymbol = WithoutMarks(numbers.PercentSymbol);
        numbers.CurrencySymbol = WithoutMarks(numbers.CurrencySymbol);
        return CultureInfo.ReadOnly(plain);
    });

    [GeneratedRegex(@"(?<=\d)\.(?=\d)")]
    private static partial Regex PointBetweenDigits();

    private static string WithoutMarks(string text) => text.Replace("\u200E", "", StringComparison.Ordinal)
        .Replace("\u200F", "", StringComparison.Ordinal).Replace("\u061C", "", StringComparison.Ordinal);
}
