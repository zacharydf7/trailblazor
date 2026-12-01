using System.Globalization;
using Microsoft.Extensions.Options;

namespace Trailblazor;

/// <summary>An <see cref="ITbLocalizer"/> that answers in the language of <see cref="CultureInfo.CurrentUICulture"/>
/// from the translations this package ships, listed in <see cref="Languages"/>. The app's overrides from
/// <see cref="TrailblazorOptions.Strings"/> come first, and English answers for any key a translation lacks and in
/// every other language. <c>AddTrailblazorLocalization()</c> registers it.</summary>
public sealed class TbResourceLocalizer(IOptions<TrailblazorOptions> options) : ITbLocalizer
{
    /// <summary>The languages this package translates Trailblazor into, as neutral culture names such as <c>de</c>.
    /// A regional culture such as <c>de-AT</c> reads its language's translation. Traditional Chinese cultures such as
    /// <c>zh-TW</c> read English, since only Simplified Chinese ships.</summary>
    public static IReadOnlyList<string> Languages { get; } = ["de", "es", "fr", "it", "ja", "nl", "pl", "pt", "zh-Hans"];

    /// <summary>The text for <paramref name="key"/> in the current UI culture's language: the app's override, the
    /// translation, or English.</summary>
    public string this[string key] => Find(key, CultureInfo.CurrentUICulture) ?? TbStrings.English(key);

    /// <summary>The text for <paramref name="key"/> in the form that fits <paramref name="count"/>. A count of 1 gives
    /// the key's one-form if it has one, such as <see cref="TbStrings.FileUploadChosenOne"/>. Otherwise, the
    /// localizer finds the count's CLDR category in the current UI culture with <see cref="TbPluralRules.CategoryOf"/>
    /// and reads the form named for it, such as <c>FileUpload.Chosen#many</c>, from the app's overrides, or from the
    /// translation unless the app overrides the key itself. When there's no such form, or the category is
    /// <see cref="PluralCategory.Other"/>, it reads the key's own text.</summary>
    public string Plural(string key, int count)
    {
        var oneForm = TbStrings.OneFormOf(key);
        if (count == 1 && oneForm != key)
        {
            return this[oneForm];
        }

        var culture = CultureInfo.CurrentUICulture;
        var category = TbPluralRules.CategoryOf(count, culture);
        if (category != PluralCategory.Other)
        {
            var form = $"{key}#{category.ToString().ToLowerInvariant()}";
            var strings = options.Value.Strings;
            if (strings.TryGetValue(form, out var own))
            {
                return own;
            }

            // A translated form beside the app's own wording for the key would mix the two.
            var overridden = strings.ContainsKey(key)
                || (category == PluralCategory.One && strings.ContainsKey(oneForm));
            if (!overridden && Translations.For(culture).TryGetValue(form, out var translated))
            {
                return translated;
            }
        }

        return this[key];
    }

    private string? Find(string key, CultureInfo culture) => options.Value.Strings.TryGetValue(key, out var text)
        ? text : Translations.For(culture).GetValueOrDefault(key);
}
