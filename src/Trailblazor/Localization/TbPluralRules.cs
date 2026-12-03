using System.Globalization;

namespace Trailblazor;

/// <summary>A CLDR plural category: which form of a counted message a number takes in a language, such as Russian's
/// "few" for 2, 3 and 4.</summary>
public enum PluralCategory
{
    /// <summary>A form for 0, as in Arabic.</summary>
    Zero,

    /// <summary>The singular: 1 in English, and 0 and 1 in French.</summary>
    One,

    /// <summary>A form for 2, as in Arabic.</summary>
    Two,

    /// <summary>A form for small numbers, such as Russian's and Polish's for 2 to 4.</summary>
    Few,

    /// <summary>A form for large numbers, such as Russian's for 5 to 20, or French's for whole millions.</summary>
    Many,

    /// <summary>The form for every number no other category takes: the plural in English.</summary>
    Other,
}

/// <summary>The CLDR plural rules for whole numbers, which <see cref="TbResourceLocalizer"/> uses to choose a counted
/// message's form. They cover English, German, Dutch, French, Spanish, Italian, Portuguese (with Portugal's own rule
/// for <c>pt-PT</c>), Russian, Polish, Arabic, Japanese and Chinese; any other language takes English's rule, one for 1
/// and other for the rest.</summary>
public static class TbPluralRules
{
    /// <summary>The category <paramref name="count"/> takes in <paramref name="culture"/>'s language, such as
    /// <see cref="PluralCategory.Few"/> for 3 in Russian and <see cref="PluralCategory.One"/> for 0 in French. A
    /// negative count takes the category of its absolute value.</summary>
    public static PluralCategory CategoryOf(int count, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        var n = Math.Abs((long)count);
        // CLDR gives pt-PT Spanish's rule; other regions, such as pt-AO, take pt's, as .NET's Parent sends them to pt.
        var language = culture.Name == "pt-PT" ? culture.Name : culture.TwoLetterISOLanguageName;
        return language switch
        {
            "fr" or "pt" => n is 0 or 1 ? PluralCategory.One
                : IsMillions(n) ? PluralCategory.Many : PluralCategory.Other,
            "es" or "it" or "pt-PT" => n == 1 ? PluralCategory.One
                : IsMillions(n) ? PluralCategory.Many : PluralCategory.Other,
            "ru" => (n % 10, n % 100) switch
            {
                (1, not 11) => PluralCategory.One,
                (>= 2 and <= 4, < 12 or > 14) => PluralCategory.Few,
                _ => PluralCategory.Many,
            },
            "pl" => n == 1 ? PluralCategory.One : (n % 10, n % 100) switch
            {
                (>= 2 and <= 4, < 12 or > 14) => PluralCategory.Few,
                _ => PluralCategory.Many,
            },
            "ar" => n switch
            {
                0 => PluralCategory.Zero,
                1 => PluralCategory.One,
                2 => PluralCategory.Two,
                _ => (n % 100) switch
                {
                    >= 3 and <= 10 => PluralCategory.Few,
                    >= 11 => PluralCategory.Many,
                    _ => PluralCategory.Other,
                },
            },
            "ja" or "zh" => PluralCategory.Other,
            _ => n == 1 ? PluralCategory.One : PluralCategory.Other,
        };
    }

    // The "many" of French, Spanish, Italian and Portuguese is for whole millions, which take "de" or "di":
    // "1 000 000 de fichiers".
    private static bool IsMillions(long n) => n != 0 && n % 1_000_000 == 0;
}
