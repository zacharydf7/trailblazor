using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests;

// BoxedNamesTests checks that all three browsers read the same names from the same markup.
public class PartLayoutTests : BunitContext
{
    public PartLayoutTests() => this.AddTrailblazor();

    [Theory]
    [InlineData("<span>Jobs<span class=\"tb-chip\">Allowed</span><span class=\"tb-chip\">High Risk</span></span>",
        "Jobs Allowed High Risk")]
    [InlineData("<div class=\"tb-stack\"><span>Ridge</span><span>Easy</span></div>", "Ridge Easy")]
    [InlineData("<div>Ridge</div><div>Easy</div>", "Ridge Easy")]
    [InlineData("<span>Ridge<br>Easy</span>", "Ridge Easy")]
    [InlineData("<span>Ridge<span class=\"tb-visually-hidden\">new</span></span>", "Ridge new")]
    [InlineData("<span><b>Gui</b>de</span>", "Guide")]
    [InlineData("<b>Gui</b>de", "Gui de")]
    public async Task Options_ShouldReadThePartsABrowserSetsApartAsWords_WhenTheMarkupHasNoSpaceBetweenThem(
        string content, string expected)
    {
        var cut = Render<TbSelect<string>>(parameters => parameters.Add(select => select.Label, "Trail")
            .AddChildContent<TbOption<string>>(option => option.Add(each => each.Value, "one")
                .Add(each => each.ChildContent, (RenderFragment)(builder => builder.AddMarkupContent(0, content)))));
        var select = cut.Tb().Select("Trail");

        Assert.Equal([expected], select.Options);
        await select.ChooseAsync(expected);

        Assert.Equal("one", cut.Instance.Value);
    }

    [Fact]
    public async Task Autocomplete_ShouldReadASpaceBetweenAnOptionsChips_WhenTheMarkupHasNone()
    {
        var cut = Render<TbAutocomplete<string>>(parameters => parameters.Add(field => field.Label, "Permission")
            .Add(field => field.Items, ["Jobs.Cancel"])
            .Add(field => field.ItemTemplate, item => builder =>
            {
                builder.AddContent(0, item);
                foreach (var text in new[] { "Allowed", "High Risk" })
                {
                    builder.OpenComponent<TbChip>(1);
                    builder.AddComponentParameter(2, nameof(TbChip.ChildContent),
                        (RenderFragment)(content => content.AddContent(0, text)));
                    builder.CloseComponent();
                }
            }));
        var field = cut.Tb().Autocomplete("Permission");

        await field.TypeAsync("Jobs");

        Assert.Equal(["Jobs.Cancel Allowed High Risk"], field.Suggestions);
    }

    [Fact]
    public void Checkbox_ShouldBeFoundByTheLabelItReads_WhenTheLabelHoldsAChip()
    {
        var cut = Render<TbCheckbox<bool>>(parameters => parameters
            .AddChildContent("Agree").AddChildContent<TbChip>(chip => chip.AddChildContent("New")));

        Assert.Equal("Agree New", cut.Tb().Checkbox("Agree New").Label);
    }

    // The tabs' styles are in a stylesheet of their own.
    [Fact]
    public async Task Tab_ShouldBeSelectedByTheNameItReads_WhenItsPartsHaveNoSpaceBetween()
    {
        var cut = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.AriaLabel, "Mail")
            .AddChildContent<TbTab>(tab => tab.Add(each => each.Text, "Sent"))
            .AddChildContent<TbTab>(tab => tab.Add(each => each.TextContent, "<span>Inbox</span><span>3</span>")));
        var mail = cut.Tb().Tabs("Mail");

        Assert.Equal(["Sent", "Inbox 3"], mail.Tabs);
        await mail.SelectAsync("Inbox 3");

        Assert.Equal("Inbox 3", mail.Selected);
    }
}
