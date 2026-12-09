using System.Linq.Expressions;
using System.Runtime.Serialization;

namespace Trailblazor.Tests.Field;

public class FieldNamesTests
{
    private Order Model { get; } = new();

    [Fact]
    public void From_ShouldNameTheMemberChain_WhenGivenAPropertyOfTheComponent()
    {
        Expression<Func<string?>> expression = () => Model.Address.City;

        Assert.Equal("Model.Address.City", FieldNames.From(expression));
    }

    [Fact]
    public void From_ShouldStartAtTheCapturedVariable_WhenGivenALocal()
    {
        var order = new Order();
        Expression<Func<string?>> expression = () => order.Reference;

        Assert.Equal("order.Reference", FieldNames.From(expression));
    }

    [Fact]
    public void From_ShouldHoldTheIndex_WhenGivenAnItemOfAListAnArrayOrADictionary()
    {
        var (index, key) = (1, "gift");
        Expression<Func<string?>> inList = () => Model.Lines[index].Reference;
        Expression<Func<string?>> inArray = () => Model.Tags[0];
        Expression<Func<string?>> inDictionary = () => Model.Notes[key];
        Expression<Func<string?>> oddlyKeyed = () => Model.Notes["<18"];

        Assert.Equal("Model.Lines[1].Reference", FieldNames.From(inList));
        Assert.Equal("Model.Tags[0]", FieldNames.From(inArray));
        Assert.Equal("Model.Notes[gift]", FieldNames.From(inDictionary));
        Assert.Equal("Model.Notes[<18]", FieldNames.From(oddlyKeyed));
    }

    [Fact]
    public void From_ShouldLeaveOutTheCompilersNames_WhenGivenVariablesOfNestedScopes()
    {
        var order = new Order();
        foreach (var index in new[] { 2 })
        {
            Expression<Func<string?>> expression = () => order.Lines[index].Reference;

            Assert.Equal("order.Lines[2].Reference", FieldNames.From(expression));
        }
    }

    [Fact]
    public void From_ShouldUseTheDataMembersName_WhenThePropertyHasOne()
    {
        Expression<Func<string?>> expression = () => Model.Address.PostalCode;

        Assert.Equal("Model.Address.zip", FieldNames.From(expression));
    }

    [Fact]
    public void From_ShouldReturnNull_WhenGivenAnExpressionItCannotRead()
    {
        var index = 0;
        Expression<Func<string?>> computed = () => Model.Lines[index + 1].Reference;
        Expression<Func<string?>> nested = () => Model.Notes[Model.Lines[index].Reference!];
        Expression<Func<string?>> called = () => Model.Lines.First().Reference;

        Assert.Null(FieldNames.From(computed));
        Assert.Null(FieldNames.From(nested));
        Assert.Null(FieldNames.From(called));
    }

    private sealed class Order
    {
        public List<Order> Lines { get; } = [];

        public string[] Tags { get; } = [];

        public Dictionary<string, string> Notes { get; } = [];

        public string? Reference { get; set; }

        public Address Address { get; } = new();
    }

    private sealed class Address
    {
        public string? City { get; set; }

        [DataMember(Name = "zip")]
        public string? PostalCode { get; set; }
    }
}
