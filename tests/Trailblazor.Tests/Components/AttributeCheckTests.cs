using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class AttributeCheckTests : BunitContext
{
    private readonly FakeLogCollector _logs = new();

    public AttributeCheckTests()
    {
        Services.AddSingleton<ILogger<AttributeCheck>>(new FakeLogger<AttributeCheck>(_logs));
        this.AddTrailblazor();
    }

    private IEnumerable<string> Warnings => _logs.GetSnapshot().Select(log => log.Message);

    [Fact]
    public void Render_ShouldWarnOnceForEachComponentAndName_WhenGivenAttributesThatAreNotParameters()
    {
        for (var time = 0; time < 2; time++)
        {
            Render<TbTextField<string>>(field => field.Add(input => input.Label, "Password")
                .AddUnmatched("InputType", "password").AddUnmatched("Lable", "Password"));
            Render<TbBadge>(badge => badge.AddUnmatched("Lable", "New"));
        }

        Assert.Equal([Warning("TbTextField", "InputType"), Warning("TbTextField", "Lable"), Warning("TbBadge", "Lable")],
            Warnings);
    }

    [Fact]
    public void Render_ShouldWarn_WhenTheComponentThrowsForWantOfTheParameter()
    {
        Assert.ThrowsAny<Exception>(() => Render<TbIconButton>(button => button
            .Add(icon => icon.Icon, new Icon("<path />")).AddUnmatched("Arialable", "Close")));

        Assert.Equal([Warning("TbIconButton", "Arialable")], Warnings);
    }

    [Fact]
    public void Render_ShouldWarn_WhenGivenToAnErrorBoundary()
    {
        Render<TbErrorBoundary>(boundary => boundary.AddUnmatched("Fallback", "Sorry"));

        Assert.Equal([Warning("TbErrorBoundary", "Fallback")], Warnings);
    }

    [Theory]
    [InlineData("Title")]
    [InlineData("data-Trail")]
    [InlineData("hx-get")]
    [InlineData("unknown")]
    public void Render_ShouldNotWarn_WhenGivenHtmlOrALowercaseName(string name)
    {
        Render<TbBadge>(badge => badge.AddUnmatched(name, "x"));

        Assert.Empty(Warnings);
    }

    [Fact]
    public void Render_ShouldNotWarn_WhenTheComponentIsTheApps()
    {
        Render<OwnComponent>(component => component.AddUnmatched("Trail", "x"));

        Assert.Empty(Warnings);
    }

    [Fact]
    public void Render_ShouldNotWarn_WhenTheOptionIsOff()
    {
        Services.Configure<TrailblazorOptions>(options => options.WarnAboutUnknownAttributes = false);

        Render<TbBadge>(badge => badge.AddUnmatched("Lable", "New"));

        Assert.Empty(Warnings);
    }

    private static string Warning(string component, string name) =>
        $"{component} has no parameter {name}, and HTML has no such attribute, so it does nothing. Correct the name.";

    private sealed class OwnComponent : TbComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, "Trail");
    }
}
