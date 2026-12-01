using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Trailblazor.Tests;

public partial class TranslationFilesTests
{
    private static readonly string[] Keys = typeof(TbStrings).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.IsLiteral).Select(field => (string)field.GetRawConstantValue()!).ToArray();

    public static TheoryData<string> Languages => new(TbResourceLocalizer.Languages);

    [Fact]
    public void Languages_ShouldNameEveryTranslationFile_WhenCalled()
    {
        var files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Translations"), "Strings.*.resx")
            .Select(file => Path.GetFileNameWithoutExtension(file)["Strings.".Length..]);

        Assert.Equal(TbResourceLocalizer.Languages.Order(), files.Order());
    }

    [Theory, MemberData(nameof(Languages))]
    public void Translation_ShouldHaveEveryKey_WhenGivenAShippedLanguage(string language)
    {
        var entries = Entries(language);

        var missing = Keys.Where(key => !entries.ContainsKey(key) || string.IsNullOrWhiteSpace(entries[key].Text));
        Assert.Empty(missing.ToArray());
    }

    [Theory, MemberData(nameof(Languages))]
    public void Translation_ShouldHaveOnlyKeysAndPluralFormsTheLanguageUses_WhenGivenAShippedLanguage(string language)
    {
        var culture = CultureInfo.GetCultureInfo(language);
        var categories = Enumerable.Range(0, 200).Append(1_000_000)
            .Select(count => TbPluralRules.CategoryOf(count, culture))
            .Where(category => category != PluralCategory.Other).Select(category => category.ToString().ToLowerInvariant()).ToHashSet();

        var unknown = Entries(language).Keys.Where(name => !Keys.Contains(name)
            && !(name.Split('#') is [var key, var category] && Keys.Contains(key) && categories.Contains(category)));
        Assert.Empty(unknown.ToArray());
    }

    [Theory, MemberData(nameof(Languages))]
    public void Translation_ShouldKeepEnglishsPlaceholders_WhenGivenAShippedLanguage(string language)
    {
        // A plural form may leave one out, as Arabic's "two" form leaves out the number.
        var mismatches = Entries(language).Where(entry => entry.Key.Split('#') is [var key, _]
            ? !Placeholders(entry.Value.Text).IsSubsetOf(Placeholders(TbStrings.English(key)))
            : !Placeholders(entry.Value.Text).SetEquals(Placeholders(TbStrings.English(entry.Key))));

        Assert.Empty(mismatches.Select(entry => $"{entry.Key}: {entry.Value.Text}"));
    }

    // The messages a field writes with its label, or Field.Unnamed when it has none, in {0}.
    private static readonly string[] FieldMessages = [TbStrings.FieldRequired, TbStrings.FieldInvalid,
        TbStrings.NumberFieldNotANumber, TbStrings.NumberFieldRange, TbStrings.NumberFieldAtLeast,
        TbStrings.NumberFieldAtMost, TbStrings.TextFieldTooLong, TbStrings.TextFieldTooLongOne,
        TbStrings.TextFieldMaskIncomplete, TbStrings.CodeFieldIncomplete, TbStrings.CodeFieldIncompleteOne];

    [Theory, MemberData(nameof(Languages))]
    public void Translation_ShouldPutTheUnnamedFieldWhereItsCaseFits_WhenAFieldMessageHasNoLabel(string language)
    {
        var entries = Entries(language);
        var unnamed = entries[TbStrings.FieldUnnamed].Text;

        // "Das Feld" only starts a message, "este campo" only goes inside one, and caseless "このフィールド" fits either.
        var misplaced = entries.Where(entry => FieldMessages.Contains(entry.Key.Split('#')[0])
            && (entry.Value.Text.StartsWith("{0}", StringComparison.Ordinal)
                ? char.IsLower(unnamed[0]) : char.IsUpper(unnamed[0])));
        Assert.Empty(misplaced.Select(entry => $"{entry.Key}: {entry.Value.Text}").ToArray());
    }

    [Theory, MemberData(nameof(Languages))]
    public void Translation_ShouldHoldTheEnglishText_WhenAnEntryIsMarkedUntranslated(string language)
    {
        var untranslated = Entries(language).Where(entry => entry.Value.Comment == "Untranslated");

        Assert.Empty(untranslated.Where(entry => entry.Value.Text != TbStrings.English(entry.Key))
            .Select(entry => entry.Key));
    }

    private static Dictionary<string, (string Text, string? Comment)> Entries(string language) =>
        XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Translations", $"Strings.{language}.resx"))
            .Root!.Elements("data").ToDictionary(data => (string)data.Attribute("name")!,
                data => ((string)data.Element("value")!, (string?)data.Element("comment")));

    private static HashSet<string> Placeholders(string text) =>
        PlaceholderPattern().Matches(text).Select(match => match.Value).ToHashSet();

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex PlaceholderPattern();
}
