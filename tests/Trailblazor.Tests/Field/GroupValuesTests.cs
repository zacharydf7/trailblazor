namespace Trailblazor.Tests.Field;

public class GroupValuesTests
{
    [Fact]
    public void TryFit_ShouldTakeTheValue_WhenItIsTheGroupsTypeOrItsNullable()
    {
        Assert.True(GroupValues.TryFit<int?>(2, out var size));
        Assert.True(GroupValues.TryFit<DayOfWeek?>(DayOfWeek.Friday, out var day));
        Assert.True(GroupValues.TryFit<int?>(null, out var none));

        Assert.Equal((2, DayOfWeek.Friday, null), (size, day, none));
    }

    [Fact]
    public void TryFit_ShouldTakeTheNumber_WhenTheGroupsTypeHoldsItExactly()
    {
        Assert.True(GroupValues.TryFit<decimal>(5, out var price));
        Assert.True(GroupValues.TryFit<decimal?>(0.1, out var rate));
        Assert.True(GroupValues.TryFit<long?>(5, out var id));
        Assert.True(GroupValues.TryFit<byte>(5.0, out var small));
        Assert.True(GroupValues.TryFit<double>(0.1m, out var share));

        Assert.Equal((5m, 0.1m, 5L, (byte)5, 0.1), (price, rate, id, small, share));
    }

    [Theory]
    [InlineData(2.5)]
    [InlineData(3_000_000_000L)]
    [InlineData(double.NaN)]
    [InlineData("2")]
    [InlineData('2')]
    [InlineData(true)]
    [InlineData(DayOfWeek.Friday)]
    public void TryFit_ShouldRefuseTheValue_WhenTheGroupsTypeCantHoldIt(object value)
    {
        Assert.False(GroupValues.TryFit<int?>(value, out _));
    }

    [Fact]
    public void TryFit_ShouldRefuseANumber_WhenTheGroupHoldsAnEnum()
    {
        Assert.False(GroupValues.TryFit<DayOfWeek>(5, out _));
    }

    [Fact]
    public void TryFit_ShouldRefuseNull_WhenTheGroupsTypeCantHoldIt()
    {
        Assert.False(GroupValues.TryFit<int>(null, out _));
    }
}
