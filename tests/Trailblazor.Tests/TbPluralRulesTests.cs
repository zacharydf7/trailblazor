using System.Globalization;

namespace Trailblazor.Tests;

public class TbPluralRulesTests
{
    [Theory]
    [InlineData("en-US", new[] { 1 }, new[] { 0, 2, 11, 21, 101, 1_000_000 })]
    [InlineData("de-DE", new[] { 1 }, new[] { 0, 2, 21, 1_000_000 })]
    [InlineData("nl-NL", new[] { 1 }, new[] { 0, 2, 21, 1_000_000 })]
    public void CategoryOf_ShouldGiveOneOrOther_WhenGivenALanguageWithTwoForms(string culture, int[] ones,
        int[] others)
    {
        AssertCategories(culture, (PluralCategory.One, ones), (PluralCategory.Other, others));
    }

    [Theory]
    [InlineData("fr-FR")]
    [InlineData("pt-BR")]
    public void CategoryOf_ShouldGiveOneForZeroAndOneAndManyForMillions_WhenGivenFrenchOrPortuguese(string culture)
    {
        AssertCategories(culture, (PluralCategory.One, [0, 1]), (PluralCategory.Many, [1_000_000, 3_000_000]),
            (PluralCategory.Other, [2, 21, 100, 1_000_001, 999_999]));
    }

    [Theory]
    [InlineData("es-ES")]
    [InlineData("it-IT")]
    [InlineData("pt-PT")]
    public void CategoryOf_ShouldGiveOneOnlyForOneAndManyForMillions_WhenGivenSpanishItalianOrEuropeanPortuguese(
        string culture)
    {
        AssertCategories(culture, (PluralCategory.One, [1]), (PluralCategory.Many, [1_000_000, 3_000_000]),
            (PluralCategory.Other, [0, 2, 21, 1_000_001]));
    }

    [Theory]
    [InlineData("ja-JP")]
    [InlineData("zh-Hans")]
    [InlineData("zh-TW")]
    public void CategoryOf_ShouldGiveOtherForEveryCount_WhenGivenJapaneseOrChinese(string culture)
    {
        AssertCategories(culture, (PluralCategory.Other, [0, 1, 2, 21, 1_000_000, 1_000_001]));
    }

    [Fact]
    public void CategoryOf_ShouldGiveOneFewAndMany_WhenGivenRussian()
    {
        AssertCategories("ru-RU", (PluralCategory.One, [1, 21, 31, 101, 1001]),
            (PluralCategory.Few, [2, 3, 4, 22, 24, 102]),
            (PluralCategory.Many, [0, 5, 9, 10, 11, 12, 13, 14, 15, 20, 25, 100, 111, 112, 114]));
    }

    [Fact]
    public void CategoryOf_ShouldGiveOneOnlyForOne_WhenGivenPolish()
    {
        AssertCategories("pl-PL", (PluralCategory.One, [1]), (PluralCategory.Few, [2, 3, 4, 22, 23, 24, 102]),
            (PluralCategory.Many, [0, 5, 11, 12, 13, 14, 21, 31, 101, 112]));
    }

    [Fact]
    public void CategoryOf_ShouldGiveAllSixCategories_WhenGivenArabic()
    {
        AssertCategories("ar-EG", (PluralCategory.Zero, [0]), (PluralCategory.One, [1]), (PluralCategory.Two, [2]),
            (PluralCategory.Few, [3, 10, 103, 110]), (PluralCategory.Many, [11, 26, 99, 111, 1011]),
            (PluralCategory.Other, [100, 101, 102, 200, 1000]));
    }

    [Fact]
    public void CategoryOf_ShouldTakeTheAbsoluteValue_WhenGivenANegativeCount()
    {
        AssertCategories("ru-RU", (PluralCategory.One, [-1, -21]), (PluralCategory.Few, [-3]),
            (PluralCategory.Many, [int.MinValue]));
    }

    private static void AssertCategories(string culture, params (PluralCategory Expected, int[] Counts)[] cases)
    {
        var info = CultureInfo.GetCultureInfo(culture);

        Assert.All(cases.SelectMany(each => each.Counts.Select(count => (each.Expected, count))),
            each => Assert.Equal((each.count, each.Expected), (each.count, TbPluralRules.CategoryOf(each.count, info))));
    }
}
