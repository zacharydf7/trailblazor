namespace Trailblazor.Tests.Components;

public class RichTextPageSetupTests
{
    [Fact]
    public void PageRule_ShouldSetThePaperAndMarginsAndPutPageNumbersInTheMarginBoxes_WhenGivenAHeaderAndFooter()
    {
        var setup = new RichTextPageSetup
        {
            Paper = RichTextPaper.A4, Landscape = true, Margin = "2cm 1.5cm", Header = "Acme",
            Footer = "Page {page} of {pages}",
        };

        Assert.Equal("@page { size: A4 landscape; margin: 2cm 1.5cm; "
            + "@top-center { content: \"Acme\"; font-size: 9pt; color: #555; white-space: pre-line; } "
            + "@bottom-center { content: \"Page \" counter(page) \" of \" counter(pages); font-size: 9pt; color: #555; "
            + "white-space: pre-line; } }", setup.PageRule());
    }

    [Fact]
    public void PageRule_ShouldLeaveOutTheMarginBoxes_WhenTheHeaderAndFooterAreMissingOrBlank()
    {
        Assert.Equal("@page { size: letter portrait; margin: 1in; }", new RichTextPageSetup().PageRule());
        Assert.Equal("@page { size: legal portrait; margin: 1in; }",
            new RichTextPageSetup { Paper = RichTextPaper.Legal, Header = " ", Footer = "" }.PageRule());
    }

    [Fact]
    public void PageRule_ShouldKeepTheTextInsideItsString_WhenTheTextHoldsQuotesBackslashesOrLineBreaks()
    {
        var setup = new RichTextPageSetup { Header = "Say \"hi\" \\\nnext {page}{pages}{Page}" };

        Assert.Contains("@top-center { content: \"Say \\\"hi\\\" \\\\\\A next \" "
            + "counter(page) counter(pages) \"{Page}\";", setup.PageRule());
    }

    [Fact]
    public void ViewStyle_ShouldGiveThePapersWidthAndShapeAndEachMarginAsAShareOfIt_WhenGivenMarginsInEachUnit()
    {
        var setup = new RichTextPageSetup { Paper = RichTextPaper.A5, Margin = "1in 20mm 1.5cm 36pt" };

        Assert.Equal("--_tb-rich-text-editor-page-width: 148mm; --_tb-rich-text-editor-page-ratio: 148 / 210; "
            + "--_tb-rich-text-editor-page-margin: min(25.4mm, 17.1622%) min(20mm, 13.5135%) min(15mm, 10.1351%) "
            + "min(12.7mm, 8.5811%)", setup.ViewStyle());
        Assert.StartsWith("--_tb-rich-text-editor-page-width: 279.4mm; "
            + "--_tb-rich-text-editor-page-ratio: 279.4 / 215.9;",
            new RichTextPageSetup { Landscape = true }.ViewStyle());
    }

    [Theory]
    [InlineData("1in", "1in")]
    [InlineData(" 1IN   2Cm ", "1in 2cm")]
    [InlineData("0 .5in 0 .5in", "0 .5in 0 .5in")]
    public void Margin_ShouldBeWrittenInLowercaseWithSingleSpaces_WhenGivenOneToFourLengths(string given, string kept)
    {
        Assert.Equal(kept, new RichTextPageSetup { Margin = given }.Margin);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("1px")]
    [InlineData("5%")]
    [InlineData("-1in")]
    [InlineData("auto")]
    [InlineData("1in 1in 1in 1in 1in")]
    [InlineData("1in; color: red")]
    public void Margin_ShouldThrow_WhenGivenSomethingOtherThanOneToFourLengthsInPaperUnits(string margin)
    {
        Assert.Throws<ArgumentException>(() => new RichTextPageSetup { Margin = margin });
    }
}
