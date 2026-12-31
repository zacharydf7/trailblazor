using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Tests.Components;

public class TextFieldMaskTests : BunitContext
{
    private const string Phone = "(000) 000-0000";

    private static readonly string[] Cards = ["3X00 000000 00000", "0000 0000 0000 0000"];

    private static readonly Dictionary<char, MaskToken> CardTokens = new() { ['3'] = new("3"), ['X'] = new("[47]") };

    public TextFieldMaskTests() => this.AddTrailblazor();

    [Fact]
    public void Render_ShouldShowTheValueInTheMaskAndHintItsShape_WhenGivenAMask()
    {
        var filled = RenderPhone("5551234567");
        var empty = RenderPhone(null);

        Assert.Equal("(555) 123-4567", filled.Find("input").GetAttribute("value"));
        Assert.Equal("(___) ___-____", empty.Find("input").GetAttribute("placeholder"));
        Assert.Equal("numeric", empty.Find("input").GetAttribute("inputmode"));
        Assert.Equal([Phone], (IEnumerable<string>)JSInterop.Invocations["createMask"][0].Arguments[1]!);
    }

    [Fact]
    public void Render_ShouldShowEachValueFittedToTheMaskItMatches_WhenThePageIsStaticAndGivenMasks()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var amex = RenderCard("3782-822463-10005");
        var visa = RenderCard("4111111111111111");

        Assert.Equal("3782 822463 10005", amex.Find("input").GetAttribute("value"));
        Assert.Equal("4111 1111 1111 1111", visa.Find("input").GetAttribute("value"));
        Assert.Equal("____ ______ _____", visa.Find("input").GetAttribute("placeholder"));
        Assert.Null(visa.Find("input").GetAttribute("inputmode"));
    }

    [Fact]
    public void Change_ShouldTakeTheTextWithOrWithoutTheOptionalSlots_WhenTheMaskHasThem()
    {
        string? value = null;
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Label, "Phone").Add(field => field.Mask, "(000) 000-0000 x0?0?0?0?")
            .Add(field => field.ValueChanged, (string changed) => value = changed));
        var input = cut.Find("input");

        input.Change("5551234567");
        Assert.Equal("5551234567", value);
        input.Change("555123456789");

        Assert.Equal("555123456789", value);
        Assert.Equal("(555) 123-4567 x89", input.GetAttribute("value"));
        Assert.Null(input.GetAttribute("aria-invalid"));
        Assert.Equal("numeric", input.GetAttribute("inputmode"));
    }

    [Fact]
    public void Change_ShouldTakeTheCharacterInTheTokensCase_WhenATokenChangesCase()
    {
        string? value = null;
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Label, "Product key").Add(field => field.Mask, "hhhh-hhhh")
            .Add(field => field.MaskTokens, new Dictionary<char, MaskToken>
            {
                ['h'] = new("[0-9A-F]") { Case = MaskCase.Upper },
            })
            .Add(field => field.ValueChanged, (string changed) => value = changed));

        cut.Find("input").Change("ab12cd34");

        Assert.Equal("AB12CD34", value);
        Assert.Equal("AB12-CD34", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public async Task EnterAsync_ShouldBindTheDigitsInTheMaskTheyMatch_WhenTheFieldHasMasks()
    {
        string? value = null;
        var cut = RenderCard(null, changed => value = changed);

        await cut.Tb().TextField("Card number").EnterAsync("378282246310005");

        Assert.Equal("378282246310005", value);
        Assert.Equal("3782 822463 10005", cut.Tb().TextField("Card number").Text);
    }

    [Fact]
    public void Render_ShouldDescribeEveryMasksFormat_WhenGivenMasks()
    {
        var cut = RenderCard(null);
        var worded = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Card number")
            .Add(field => field.Masks, Cards).Add(field => field.MaskTokens, CardTokens)
            .Add(field => field.Labels, new() { MaskOr = "{0}; {1}" }));

        Assert.Equal("Enter it as 3412 345678 90123 or 1234 5678 9012 3456.",
            cut.Find("[data-part=mask-format]").TextContent);
        Assert.Equal("Enter it as 3412 345678 90123; 1234 5678 9012 3456.",
            worded.Find("[data-part=mask-format]").TextContent);
    }

    [Fact]
    public void Change_ShouldSayEveryFormat_WhenTheTextFillsNoMask()
    {
        var cut = RenderCard(null);

        cut.Find("input").Change("3782 8224");

        Assert.Equal("Card number isn't complete. Enter it as 3412 345678 90123 or 1234 5678 9012 3456.",
            cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldAttachTheScriptOnlyWhenTheMasksChange_WhenRenderedAgainWithEqualMasks()
    {
        var cut = RenderCard(null);

        cut.Render(parameters => parameters.Add(field => field.Masks, [.. Cards])
            .Add(field => field.MaskTokens, new Dictionary<char, MaskToken>(CardTokens)));
        Assert.Single(JSInterop.Invocations["createMask"]);
        cut.Render(parameters => parameters.Add(field => field.MaskTokens, new Dictionary<char, MaskToken>(CardTokens)
        {
            ['X'] = new("[4-7]"),
        }));

        var attached = JSInterop.Invocations["createMask"];
        Assert.Equal(2, attached.Count);
        Assert.Equal(Cards, (IEnumerable<string>)attached[1].Arguments[1]!);
        Assert.Equal(["[4-7]", "None"], ((Dictionary<string, string[]>)attached[1].Arguments[2]!)["X"]);
    }

    [Fact]
    public void Render_ShouldThrow_WhenGivenAMaskAndMasks()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Label, "Code").Add(field => field.Mask, "000").Add(field => field.Masks, ["000"])));

        Assert.Contains("not both", error.Message);
    }

    [Theory]
    [InlineData("(555) 123-4567")]
    [InlineData("555.123.4567 x")]
    public void Change_ShouldSetWhatWasTypedIntoTheSlots_WhenTheMaskIsFilled(string text)
    {
        string? value = null;
        var cut = RenderPhone(null, changed => value = changed);

        cut.Find("input").Change(text);

        Assert.Equal("5551234567", value);
        Assert.Equal("(555) 123-4567", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Change_ShouldKeepTheLiteralsInTheValue_WhenIncludeMaskLiteralsIsSet()
    {
        string? value = null;
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Label, "Expires").Add(field => field.Mask, "00/00")
            .Add(field => field.IncludeMaskLiterals, true)
            .Add(field => field.ValueChanged, (string changed) => value = changed));

        cut.Find("input").Change("1234");

        Assert.Equal("12/34", value);
    }

    [Fact]
    public void Change_ShouldSayTheFieldIsntCompleteAndKeepTheText_WhenSlotsAreEmpty()
    {
        var changed = false;
        var cut = RenderPhone("5551234567", _ => changed = true);

        cut.Find("input").Change("(555) 12");

        Assert.False(changed);
        Assert.Equal("(555) 12", cut.Find("input").GetAttribute("value"));
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-invalid"));
        Assert.Equal("Phone isn't complete. Enter it as (123) 456-7890.",
            cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Theory]
    [InlineData(Phone, "Enter it as (123) 456-7890.")]
    [InlineData("aa-0-**", "Enter it as AB-1-CD.")]
    public void Render_ShouldDescribeTheFormatInWords_WhenMasked(string mask, string expected)
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Code")
            .Add(field => field.Mask, mask).Add(field => field.Invalid, true));

        var format = cut.Find("[data-part=mask-format]");
        Assert.Equal(expected, format.TextContent);
        Assert.Contains("tb-visually-hidden", format.ClassList);
        Assert.Contains(format.Id, cut.Find("input").GetAttribute("aria-describedby")!.Split(' '));
    }

    [Fact]
    public void Render_ShouldSayTheGivenFormatWords_WhenLabelsWordTheFormat()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Phone")
            .Add(field => field.Mask, Phone).Add(field => field.Labels, new() { MaskFormat = "Type {0}." }));

        Assert.Equal("Type (123) 456-7890.", cut.Find("[data-part=mask-format]").TextContent);
    }

    [Fact]
    public void Change_ShouldSayTheGivenWordsWithTheLabel_WhenLabelsWordTheIncompleteMessage()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Phone")
            .Add(field => field.Mask, Phone).Add(field => field.Labels, new() { MaskIncomplete = "Finish {0}." }));

        cut.Find("input").Change("(555) 12");

        Assert.Equal("Finish Phone.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Theory]
    [InlineData(@"aa-\0-**", "AB0z", "AB0z", "AB-0-0z")]
    [InlineData("+44 0000", "4123", "4123", "+44 4123")]
    [InlineData("+44 0000", "+44 4123", "4123", "+44 4123")]
    [InlineData("+44 0000 000000", "+447700900123", "7700900123", "+44 7700 900123")]
    [InlineData("+44 0000", "+4 7700", "7700", "+44 7700")]
    [InlineData("+1 (000) 000-0000", "+15551234567", "5551234567", "+1 (555) 123-4567")]
    public void Change_ShouldPassOverOnlyTheLiteralsTheTextHolds_WhenAMaskLiteralCouldFillASlot(string mask,
        string text, string expected, string shown)
    {
        string? value = null;
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Label, "Code").Add(field => field.Mask, mask)
            .Add(field => field.ValueChanged, (string changed) => value = changed));

        cut.Find("input").Change(text);

        Assert.Equal(expected, value);
        Assert.Equal(shown, cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Change_ShouldEndWithTheMasksTrailingLiterals_WhenEverySlotIsFilled()
    {
        string? value = null;
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Label, "Area").Add(field => field.Mask, "(000)")
            .Add(field => field.IncludeMaskLiterals, true)
            .Add(field => field.ValueChanged, (string changed) => value = changed));

        cut.Find("input").Change("123");

        Assert.Equal("(123)", value);
        Assert.Equal("(123)", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Render_ShouldFitLettersAndEscapedLiterals_WhenTheMaskHasThem()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Label, "Code").Add(field => field.Mask, @"aa-\0-**").Add(field => field.Value, "AB7z"));

        Assert.Equal("AB-0-7z", cut.Find("input").GetAttribute("value"));
        Assert.Null(cut.Find("input").GetAttribute("inputmode"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenATextAreaIsGivenAMask()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Label, "Notes").Add(field => field.Lines, 3).Add(field => field.Mask, Phone)));

        Assert.Contains("Lines can't be 3", error.Message);
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheMaskHasNoSlots()
    {
        Assert.Throws<ArgumentException>(() => Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Label, "Code").Add(field => field.Mask, "--")));
    }

    private IRenderedComponent<TbTextField<string>> RenderPhone(string? value, Action<string?>? changed = null) =>
        Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Label, "Phone").Add(field => field.Mask, Phone).Add(field => field.Value, value)
            .Add(field => field.ValueChanged, (string text) => changed?.Invoke(text)));

    private IRenderedComponent<TbTextField<string>> RenderCard(string? value, Action<string?>? changed = null) =>
        Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Label, "Card number").Add(field => field.Masks, Cards)
            .Add(field => field.MaskTokens, CardTokens).Add(field => field.Value, value)
            .Add(field => field.ValueChanged, (string text) => changed?.Invoke(text)));
}
