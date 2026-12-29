using System.Text.Json;

namespace Trailblazor.PdfViewer.Tests;

public class PdfGuideTests
{
    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.5)]
    [InlineData(double.NaN)]
    public void Fraction_ShouldThrow_WhenGivenANumberOutsideTheRectangle(double fraction)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGuide(PdfGuideAxis.Vertical, fraction));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new PdfGuide(PdfGuideAxis.Vertical, 0.5) with { Fraction = fraction });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Fraction_ShouldBeKeptThroughJson_WhenOnAnEdge(double fraction)
    {
        var guide = new PdfGuide(PdfGuideAxis.Horizontal, 0.5) with { Fraction = fraction };

        Assert.Equal(guide, JsonSerializer.Deserialize<PdfGuide>(JsonSerializer.Serialize(guide)));
        Assert.Equal(fraction, guide.Fraction);
    }

    [Fact]
    public void Fraction_ShouldThrow_WhenReadFromJsonOutsideTheRectangle()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => JsonSerializer.Deserialize<PdfGuide>("""{ "Axis": "vertical", "Fraction": 1.5 }"""));
    }
}
