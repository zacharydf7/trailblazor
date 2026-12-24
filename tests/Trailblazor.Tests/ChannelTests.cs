using Trailblazor.Tokens;

namespace Trailblazor.Tests;

public class ChannelTests
{
    [Theory]
    [InlineData("h", 0.52, 260)]
    [InlineData("min(l, 0.47)", 0.52, 0.47)]
    [InlineData("max(l, 0.81)", 0.52, 0.81)]
    [InlineData("calc(c / 0.05)", 0.52, 3.4)]
    [InlineData("calc(1 + 2 * 3)", 0.52, 7)]
    [InlineData("calc((1 + 2) * 3)", 0.52, 9)]
    [InlineData("calc(10 - 4 - 3)", 0.52, 3)]
    [InlineData("calc(-l + 1)", 0.52, 0.48)]
    [InlineData("calc(l - 0.06 + 0.12 * clamp(0, (0.2 - l) * 1000, 1))", 0.52, 0.46)]
    [InlineData("calc(l - 0.06 + 0.12 * clamp(0, (0.2 - l) * 1000, 1))", 0.15, 0.21)]
    public void Evaluate_ShouldReturnTheChannel_WhenGivenAnExpression(string expression, double l, double expected)
    {
        Assert.Equal(NumberTypes.ToDecimal(expected),
            Channel.Evaluate(expression, NumberTypes.ToDecimal(l), 0.17m, 260m));
    }

    [Theory]
    [InlineData("calc(l) 1")]
    [InlineData("clamp(0, l)")]
    [InlineData("calc(l")]
    [InlineData("calc(l * 50%)")]
    [InlineData("calc(l # 2)")]
    [InlineData("alpha")]
    public void Evaluate_ShouldThrow_WhenGivenAnExpressionItCantRead(string expression)
    {
        Assert.Throws<InvalidOperationException>(() => Channel.Evaluate(expression, 0.52m, 0.17m, 260m));
    }
}
