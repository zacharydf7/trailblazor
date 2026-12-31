using System.Diagnostics.CodeAnalysis;
using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Field;

// Razor types an option by its literal, so Value="5" is an int in a group of decimal, and these options hold ints.
public class NumberLiteralOptionsTests : BunitContext
{
    private const string Prices = "Prices";

    private decimal? _price = 5;
    private IReadOnlyList<decimal> _prices = [5];

    public NumberLiteralOptionsTests() => this.AddTrailblazor();

    [Fact]
    public async Task RadioGroup_ShouldChooseByLiteral_WhenItHoldsAnotherNumberType()
    {
        var cut = Render<TbRadioGroup<decimal?>>(group => group.Add(g => g.Label, Prices).Bind(g => g.Value, _price,
            price => _price = price).Add(g => g.ChildContent, Options<TbRadio<int>>()));

        Assert.True(cut.Find("input").HasAttribute("checked"));
        await cut.Tb().RadioGroup(Prices).ChooseAsync("Ten");

        Assert.Equal(10m, _price);
    }

    [Fact]
    public async Task CheckboxGroup_ShouldChooseByLiteral_WhenItHoldsAnotherNumberType()
    {
        var cut = Render<TbCheckboxGroup<decimal>>(group => group.Add(g => g.Label, Prices).Bind(g => g.Value, _prices,
            prices => _prices = prices!).Add(g => g.ChildContent, Options<TbCheckboxItem<int>>()));

        Assert.True(cut.Find("input").HasAttribute("checked"));
        await cut.Tb().CheckboxGroup(Prices).CheckAsync("Ten");

        Assert.Equal([5m, 10m], _prices);
    }

    [Fact]
    public async Task MenuRadioGroup_ShouldChooseByLiteral_WhenItHoldsAnotherNumberType()
    {
        var cut = Render<TbMenu>(menu => menu.Add(m => m.Label, "View")
            .AddChildContent<TbMenuRadioGroup<decimal?>>(group => group.Add(g => g.Label, Prices)
                .Bind(g => g.Value, _price, price => _price = price)
                .Add(g => g.ChildContent, Options<TbMenuRadioItem<int>>())));

        Assert.Equal("true", cut.Find("[role=menuitemradio]").GetAttribute("aria-checked"));
        await cut.Tb().Menu("View").ChooseAsync("Ten");

        Assert.Equal(10m, _price);
    }

    [Fact]
    public async Task Select_ShouldChooseByLiteral_WhenItHoldsAnotherNumberType()
    {
        var cut = Render<TbSelect<decimal?>>(select => select.Add(s => s.Label, Prices).Bind(s => s.Value, _price,
            price => _price = price).Add(s => s.ChildContent, Options<TbOption<int>>()));

        Assert.Equal("Five", cut.Find("[data-part=value]").TextContent.Trim());
        await cut.Tb().Select(Prices).ChooseAsync("Ten");

        Assert.Equal(10m, _price);
    }

    [Fact]
    public async Task MultiListBox_ShouldChooseByLiteral_WhenItHoldsAnotherNumberType()
    {
        var cut = Render<TbMultiListBox<decimal>>(list => list.Add(l => l.Label, Prices).Bind(l => l.Value, _prices,
            prices => _prices = prices!).Add(l => l.ChildContent, Options<TbOption<int>>()));

        Assert.Equal("true", cut.Find("[role=option]").GetAttribute("aria-selected"));
        await cut.Tb().ListBox(Prices).ChooseAsync("Ten");

        Assert.Equal([5m, 10m], _prices);
    }

    [Fact]
    public async Task ToggleGroups_ShouldChooseByLiteral_WhenTheyHoldAnotherNumberType()
    {
        var one = Render<TbToggleGroup<decimal?>>(group => group.Add(g => g.Label, Prices).Bind(g => g.Value, _price,
            price => _price = price).Add(g => g.ChildContent, Options<TbToggleItem<int>>()));
        var many = Render<TbMultiToggleGroup<decimal>>(group => group.Add(g => g.Label, Prices).Bind(g => g.Value,
            _prices, prices => _prices = prices!).Add(g => g.ChildContent, Options<TbToggleItem<int>>()));

        Assert.All(new[] { one.Find("button"), many.Find("button") },
            five => Assert.Equal("true", five.GetAttribute("aria-pressed")));
        await one.Tb().ToggleGroup(Prices).ChooseAsync("Ten");
        await many.Tb().ToggleGroup(Prices).ChooseAsync("Ten");

        Assert.Equal(10m, _price);
        Assert.Equal([5m, 10m], _prices);
    }

    [Fact]
    public void Select_ShouldThrow_WhenItsTypeCantHoldTheNumber()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbSelect<int>>(select => select
            .Add(s => s.Label, Prices).AddChildContent<TbOption<double>>(option => option.Add(o => o.Value, 2.5))));

        Assert.Equal("A TbOption's value must be a Int32, the type of its select, but 2.5 is a Double.",
            error.Message);
    }

    [Fact]
    public void Items_ShouldThrow_WhenTheirNumberChangesToOneTheTypeCantHold()
    {
        var number = 5.0;
        var select = Render<TbSelect<int>>(select => select.Add(s => s.Label, Prices)
            .Add(s => s.ChildContent, Item<TbOption<double>>(() => number)));
        var group = Render<TbToggleGroup<int>>(group => group.Add(g => g.Label, Prices)
            .Add(g => g.ChildContent, Item<TbToggleItem<double>>(() => number)));

        number = 2.5;

        Assert.Throws<InvalidOperationException>(() => select.Render());
        Assert.Throws<InvalidOperationException>(() => group.Render());
    }

    private static RenderFragment Item<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TItem>(
        Func<double> value) where TItem : IComponent => builder =>
    {
        builder.OpenComponent<TItem>(0);
        builder.AddAttribute(1, "Value", value());
        builder.AddAttribute(2, "Text", "Five");
        builder.CloseComponent();
    };

    private static RenderFragment Options<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TOption>()
        where TOption : IComponent => builder =>
    {
        foreach (var (value, text) in new[] { (5, "Five"), (10, "Ten") })
        {
            builder.OpenComponent<TOption>(0);
            builder.AddAttribute(1, "Value", value);
            builder.AddAttribute(2, "ChildContent", (RenderFragment)(content => content.AddContent(0, text)));
            builder.CloseComponent();
        }
    };
}
