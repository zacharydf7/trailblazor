using System.Text.Json;
using System.Text.RegularExpressions;

namespace Trailblazor.Tests;

public class TextMaskTests
{
    private static readonly Dictionary<char, MaskToken> CardTokens = new() { ['3'] = new("3"), ['X'] = new("[47]") };

    private static readonly string[] Cards = ["3X00 000000 00000", "0000 0000 0000 0000"];

    // TextFieldTests runs the same cases through text-mask.js, so the browser and the server fit text alike.
    public static TheoryData<string> SharedCases => new(SharedCase.All.Select(shared => shared.Name));

    [Theory, MemberData(nameof(SharedCases))]
    public void Fit_ShouldFitTheTextAsTheSharedCaseSays_WhenGivenASharedCase(string name)
    {
        var shared = SharedCase.All.Single(shared => shared.Name == name);
        var mask = new TextMask(shared.Masks, shared.Tokens?.ToDictionary(pair => pair.Key[0],
            pair => new MaskToken(pair.Value[0]) { Case = Enum.Parse<MaskCase>(pair.Value[1]) }));

        var fitted = mask.Fit(shared.Text, hasLiterals: true);

        Assert.Equal((shared.Shown, shared.Slotted, shared.Complete), (fitted.Text, fitted.Slotted, fitted.Complete));
    }

    [Theory]
    [InlineData("000-0?0?", "1234", "123-4")]
    [InlineData("000-a?a?", "123a", "123-a")]
    [InlineData("000-*?*?", "123b5", "123-b5")]
    public void Fit_ShouldBeCompleteWithOrWithoutTheOptionalSlots_WhenGivenEachOptionalToken(string pattern,
        string longer, string shown)
    {
        var mask = new TextMask([pattern]);

        var required = mask.Fit("123", hasLiterals: true);
        var filled = mask.Fit(longer, hasLiterals: true);
        var cutShort = mask.Fit("12", hasLiterals: true);

        Assert.Equal(("123", true), (required.Text, required.Complete));
        Assert.Equal((shown, true), (filled.Text, filled.Complete));
        Assert.False(cutShort.Complete);
    }

    [Theory]
    [InlineData("4111 1111 1111 1111", "4111 1111 1111 1111")]
    [InlineData("4111-1111-1111-1111", "4111 1111 1111 1111")]
    public void Fit_ShouldChooseTheCardsMaskFromItsFirstDigits_WhenAStaticPostSendsTheTextAsTyped(string posted,
        string shown)
    {
        var fitted = new TextMask(Cards, CardTokens).Fit(posted, hasLiterals: true);

        Assert.Equal((shown, shown.Replace(" ", ""), true), (fitted.Text, fitted.Slotted, fitted.Complete));
    }

    [Fact]
    public void Fit_ShouldChooseTheFirstMask_WhenTwoFitEquallyApartFromTheirSeparators()
    {
        var mask = new TextMask(["000-000", "000 000"]);

        Assert.Equal("123-456", mask.Fit("123456", hasLiterals: true).Text);
        Assert.Equal("123-456", mask.Fit("123 456", hasLiterals: true).Text);
    }

    [Fact]
    public void Examples_ShouldFillEachMaskWithCharactersItsTokensTake_WhenGivenCustomTokens()
    {
        var hex = new TextMask(["hh:hh"], Token('h', "[0-9a-f]", MaskCase.Lower));

        Assert.Equal(["3412 345678 90123", "1234 5678 9012 3456"], new TextMask(Cards, CardTokens).Examples);
        Assert.Equal(["ab:cd"], hex.Examples);
        Assert.Equal(["(123) 456-7890 x1234"], new TextMask(["(000) 000-0000 x0?0?0?0?"]).Examples);
    }

    [Fact]
    public void Hint_ShouldShowTheFirstMasksSlotsAsUnderscores_WhenSlotsAreOptional()
    {
        var mask = new TextMask(["(000) 000-0000 x0?0?0?0?", "000"]);

        Assert.Equal("(___) ___-____ x____", mask.Hint);
    }

    [Theory]
    [InlineData("000-0?", null, true)]
    [InlineData("000", "[0-9]", true)]
    [InlineData("000", "[0-7]", false)]
    [InlineData("a00", null, false)]
    public void DigitsOnly_ShouldSayWhetherEverySlotTakesOnlyDigits_WhenGivenTokens(string pattern, string? zero,
        bool expected)
    {
        var tokens = zero is null ? null : Token('0', zero);

        Assert.Equal(expected, new TextMask([pattern], tokens).DigitsOnly);
    }

    [Fact]
    public void IsFor_ShouldCompareThePatternsAndTokens_WhenGivenNewInstances()
    {
        var mask = new TextMask(Cards, CardTokens);
        var upper = new Dictionary<char, MaskToken>(CardTokens) { ['X'] = new("[47]") { Case = MaskCase.Upper } };

        Assert.True(mask.IsFor([.. Cards], new Dictionary<char, MaskToken>(CardTokens)));
        Assert.False(mask.IsFor([.. Cards], upper));
        Assert.False(mask.IsFor([Cards[0]], CardTokens));
        Assert.False(mask.IsFor(Cards, null));
    }

    [Fact]
    public void ScriptTokens_ShouldGiveEachTokensPatternAndCase_WhenGivenTokens()
    {
        var mask = new TextMask(["hh"], Token('h', "[0-9A-F]", MaskCase.Upper));

        Assert.Equal(["[0-9A-F]", "Upper"], mask.ScriptTokens["h"]);
    }

    [Theory]
    [InlineData('?')]
    [InlineData('\\')]
    public void Constructor_ShouldThrow_WhenATokenIsACharacterTheMaskUsesItself(char token)
    {
        Assert.Throws<ArgumentException>(() => new TextMask(["00"], Token(token, "x")));
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenGivenNoPatternsOrATokenPatternThatIsntARegularExpression()
    {
        Assert.Throws<ArgumentException>(() => new TextMask([]));
        // The browser reads every token, so an unused one is checked too.
        Assert.Throws<RegexParseException>(() => new TextMask(["00"], Token('h', "[0-9")));
    }

    private static Dictionary<char, MaskToken> Token(char character, string pattern, MaskCase change = MaskCase.None) =>
        new() { [character] = new(pattern) { Case = change } };

    private sealed record SharedCase(string Name, string[] Masks, Dictionary<string, string[]>? Tokens, string Text,
        string Shown, string Slotted, bool Complete)
    {
        public static readonly SharedCase[] All = JsonSerializer.Deserialize<SharedCase[]>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TextMaskCases.json")), JsonSerializerOptions.Web)!;
    }
}
