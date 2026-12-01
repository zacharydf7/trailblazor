using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Globalization;
using System.Resources;

namespace Trailblazor;

// The shipped translations, read once per culture from the satellite assemblies built from Translations/*.resx.
internal static class Translations
{
    private static readonly ResourceManager Resources =
        new("Trailblazor.Localization.Translations.Strings", typeof(Translations).Assembly);

    private static readonly ConcurrentDictionary<string, FrozenDictionary<string, string>> ByCulture = new();

    // The texts for culture and its parents, such as de-AT and then de, with the most specific first.
    public static FrozenDictionary<string, string> For(CultureInfo culture) => ByCulture.GetOrAdd(culture.Name, _ =>
    {
        var texts = new Dictionary<string, string>();
        for (var each = culture; !Equals(each, CultureInfo.InvariantCulture); each = each.Parent)
        {
            // Without tryParents, a culture with no satellite gives null instead of throwing.
            if (Resources.GetResourceSet(each, createIfNotExists: true, tryParents: false) is { } set)
            {
                foreach (DictionaryEntry entry in set)
                {
                    texts.TryAdd((string)entry.Key, (string)entry.Value!);
                }
            }
        }

        return texts.ToFrozenDictionary();
    });
}
