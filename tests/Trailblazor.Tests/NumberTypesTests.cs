namespace Trailblazor.Tests;

public class NumberTypesTests
{
    public static TheoryData<object, string> Numbers => new()
    {
        { 0.15, "0.15" },
        { 0.1 + 0.2, "0.3" },
        { -1234.56, "-1234.56" },
        { 1e-7, "0.0000001" },
        { 1e20, "100000000000000000000" },
        { 8.1f, "8.1" },
        { 0.15m, "0.15" },
        { 42, "42" },
    };

    [Theory]
    [MemberData(nameof(Numbers))]
    public void TryToDecimal_ShouldGiveTheNumberAsItIsWritten_WhenGivenANumber(object value, string expected)
    {
        Assert.True(NumberTypes.TryToDecimal(value, out var number));
        Assert.Equal(expected, number.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.MaxValue)]
    public void TryToDecimal_ShouldReturnFalse_WhenGivenADoubleADecimalCannotHold(double value)
    {
        Assert.False(NumberTypes.TryToDecimal(value, out _));
    }
}
