using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class StylesheetCheckTests : BunitContext
{
    [Fact]
    public void Root_ShouldCheckThePagesStylesheets_WhenItRendersInteractively()
    {
        this.AddTrailblazor();

        Render<TbRoot>();

        Assert.Single(JSInterop.Invocations["checkStylesheets"]);
    }

    [Fact]
    public void Root_ShouldLeaveTheStylesheetsAlone_WhenTheAppTurnsTheWarningOff()
    {
        this.AddTrailblazor(options => options.WarnAboutUnlayeredStyles = false);

        Render<TbRoot>();

        Assert.Empty(JSInterop.Invocations["checkStylesheets"]);
    }

    [Fact]
    public void Root_ShouldCheckTheTokens_WhenItRendersInteractively()
    {
        this.AddTrailblazor();

        var cut = Render<TbRoot>();

        Assert.Single(JSInterop.Invocations["checkTokens"]);
        Assert.Empty(cut.FindAll("template[data-tb-check-unlayered], template[data-tb-check-tokens]"));
    }

    [Fact]
    public void Root_ShouldLeaveTheTokensAlone_WhenTheAppTurnsTheWarningOff()
    {
        this.AddTrailblazor(options => options.WarnAboutUnknownTokens = false);

        Render<TbRoot>();

        Assert.Empty(JSInterop.Invocations["checkTokens"]);
        Assert.Single(JSInterop.Invocations["checkStylesheets"]);
    }

    [Fact]
    public void Root_ShouldMarkThePageForTheScriptToCheck_WhenThePageIsStatic()
    {
        this.AddTrailblazor();
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbRoot>();

        Assert.Single(cut.FindAll("template[data-tb-check-unlayered][data-tb-check-tokens]"));
        Assert.Empty(JSInterop.Invocations["checkStylesheets"].Concat(JSInterop.Invocations["checkTokens"]));
    }

    [Fact]
    public void Root_ShouldMarkOnlyTheChecksTheAppWants_WhenThePageIsStatic()
    {
        this.AddTrailblazor(options => options.WarnAboutUnlayeredStyles = false);
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbRoot>();

        Assert.Single(cut.FindAll("template[data-tb-check-tokens]:not([data-tb-check-unlayered])"));
    }

    [Fact]
    public void Root_ShouldLeaveNoMark_WhenTheAppTurnsBothWarningsOff()
    {
        this.AddTrailblazor(options =>
        {
            options.WarnAboutUnlayeredStyles = false;
            options.WarnAboutUnknownTokens = false;
        });
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbRoot>();

        Assert.Empty(cut.FindAll("template"));
    }

    [Fact]
    public void Root_ShouldLeaveNoMark_WhenTheHostsWillCheckOnceInteractive()
    {
        this.AddTrailblazor();
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbRoot>(parameters =>
            parameters.Add(root => root.HostRenderMode, RenderMode.InteractiveServer));

        Assert.Empty(cut.FindAll("template[data-tb-check-unlayered], template[data-tb-check-tokens]"));
    }
}
