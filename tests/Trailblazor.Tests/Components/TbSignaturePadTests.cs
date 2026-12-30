using System.Diagnostics.Metrics;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.JSInterop;
using Trailblazor.Internal.Events;
using Trailblazor.Testing;
using Trailblazor.Tests.Primitives;

namespace Trailblazor.Tests.Components;

public class TbSignaturePadTests : BunitContext
{
    public TbSignaturePadTests()
    {
        this.AddTrailblazor();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private Signature? Signed { get; set; }

    private IRenderedComponent<TbSignaturePad> RenderPad(bool disabled = false, bool readOnly = false,
        double spaceHeight = Signature.Height, bool fullScreen = false) =>
        Render<TbSignaturePad>(parameters => parameters.Add(pad => pad.Label, "Signature")
            .Add(pad => pad.Value, Signed).Add(pad => pad.Disabled, disabled).Add(pad => pad.ReadOnly, readOnly)
            .Add(pad => pad.SpaceHeight, spaceHeight).Add(pad => pad.ShowFullScreen, fullScreen)
            .Add(pad => pad.ValueChanged, (Signature signature) => Signed = signature));

    private static string? SurfaceLabel(IRenderedComponent<TbSignaturePad> cut) =>
        cut.Find("[data-part=surface]").GetAttribute("aria-label");

    [Fact]
    public void Pad_ShouldSayNothingIsDrawn_WhenItStartsEmpty()
    {
        var cut = RenderPad();

        Assert.Equal("Signature, nothing drawn", SurfaceLabel(cut));
        Assert.Equal("img", cut.Find("[data-part=surface]").GetAttribute("role"));
        Assert.Equal("true", cut.Find("[data-part=undo]").GetAttribute("aria-disabled"));
        Assert.Equal("true", cut.Find("[data-part=clear]").GetAttribute("aria-disabled"));
        Assert.False(cut.Tb().SignaturePad("Signature").IsSigned);
    }

    [Fact]
    public async Task UndoAndClear_ShouldBeRefused_WhenNothingIsDrawn()
    {
        var pad = RenderPad().Tb().SignaturePad("Signature");

        await Assert.ThrowsAsync<InvalidOperationException>(pad.UndoAsync);
        await Assert.ThrowsAsync<InvalidOperationException>(pad.ClearAsync);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void UndoAndClear_ShouldLeaveTheTabOrder_WhenThePadIsDisabledOrReadOnly(bool disabled, bool readOnly)
    {
        var cut = RenderPad(disabled, readOnly);

        Assert.True(cut.Find("[data-part=undo]").HasAttribute("disabled"));
        Assert.True(cut.Find("[data-part=clear]").HasAttribute("disabled"));
    }

    [Theory]
    [InlineData(true, "true")]
    [InlineData(false, "false")]
    public async Task Toggle_ShouldFollowTheSignatureTheAppEndsWith_WhenItRendersTheOldOneWhileItsHandlerRuns(
        bool stored, string typing)
    {
        var drawn = new Signature([new SignatureStroke([new(10, 20), new(30, 40)])]);
        var changed = new TaskCompletionSource();
        var cut = Render<TbSignaturePad>(parameters => parameters.Add(pad => pad.Label, "Signature")
            .Add(pad => pad.Value, drawn).Add(pad => pad.ValueChanged, (Signature _) => changed.Task));

        var switching = cut.Find("[data-part=type-name]").ClickAsync(new());
        // The app's own component renders as soon as its handler starts, with the signature it still holds, and
        // again as the handler ends, with the cleared signature or the one it kept.
        cut.Render(parameters => parameters.Add(pad => pad.Value, drawn));
        cut.Render(parameters => parameters.Add(pad => pad.Value, stored ? null : drawn));
        await cut.InvokeAsync(changed.SetResult);
        await switching;

        Assert.Equal(typing, cut.Find("[data-part=type-name]").GetAttribute("aria-pressed"));
    }

    [Fact]
    public async Task Draw_ShouldCountTheStrokeOnceValueChangedHasFinished_WhenTheHandlerIsSlow()
    {
        var changed = new TaskCompletionSource();
        var cut = Render<TbSignaturePad>(parameters => parameters.Add(pad => pad.Label, "Signature")
            .Add(pad => pad.ValueChanged, (Signature _) => changed.Task));
        string? Commits() => cut.Find(".tb-signature-pad").GetAttribute("data-commits");

        var drawing = cut.Tb().SignaturePad("Signature").DrawAsync((10, 20), (30, 40));
        // The app can render the pad while its handler runs, which mustn't show the stroke counted yet.
        cut.Render();
        var pending = Commits();
        await cut.InvokeAsync(changed.SetResult);
        await drawing;

        Assert.Equal(("0", "1"), (pending, Commits()));
    }

    [Fact]
    public async Task DrawAsync_ShouldAddTheStrokeToTheValue_WhenAStrokeIsDrawn()
    {
        var cut = RenderPad();

        await cut.Tb().SignaturePad("Signature").DrawAsync((10, 20), (30, 40), (50.5, 60));

        Assert.Equal([new SignaturePoint(10, 20), new(30, 40), new(50.5, 60)], Signed!.Strokes.Single().Points);
        Assert.Equal("Signature, signed", SurfaceLabel(cut));
        Assert.Equal("M10 20 L30 40 L50.5 60", cut.Find("[data-part=surface] > svg > path").GetAttribute("d"));
        Assert.True(cut.Tb().SignaturePad("Signature").IsSigned);
    }

    [Fact]
    public async Task DrawAsync_ShouldKeepThePointsInsideThePad_WhenAStrokeRunsOffIt()
    {
        var cut = RenderPad();

        await cut.Tb().SignaturePad("Signature").DrawAsync((-5, 250), (700, 100));

        Assert.Equal([new SignaturePoint(0, 200), new(600, 100)], Signed!.Strokes.Single().Points);
    }

    [Fact]
    public async Task UndoAsync_ShouldTakeBackTheLastStroke_WhenThereAreSeveral()
    {
        var cut = RenderPad();
        var pad = cut.Tb().SignaturePad("Signature");
        await pad.DrawAsync((10, 20), (30, 40));
        await pad.DrawAsync((100, 20), (130, 40));

        await pad.UndoAsync();

        Assert.Equal(new SignaturePoint(10, 20), Signed!.Strokes.Single().Points[0]);
        await pad.UndoAsync();
        Assert.Null(Signed);
    }

    [Fact]
    public void Undo_ShouldTakeBackAStrokeOnEachPress_WhenValueChangedIsStillRunning()
    {
        // Undo takes every press, even while the app is still saving the signature before.
        var saving = new TaskCompletionSource();
        var cut = Render<TbSignaturePad>(parameters => parameters.Add(pad => pad.Label, "Signature")
            .Add(pad => pad.Value, new Signature([new SignatureStroke([new(10, 20), new(30, 40)]),
                new SignatureStroke([new(100, 20), new(130, 40)])]))
            .Add(pad => pad.ValueChanged, (Signature _) => saving.Task));

        _ = cut.Find("[data-part=undo]").ClickAsync(new MouseEventArgs());
        _ = cut.Find("[data-part=undo]").ClickAsync(new MouseEventArgs());

        Assert.Equal("Signature, nothing drawn", SurfaceLabel(cut));
    }

    [Fact]
    public async Task ClearAsync_ShouldEmptyThePad_WhenSomethingIsDrawn()
    {
        var cut = RenderPad();
        var pad = cut.Tb().SignaturePad("Signature");
        await pad.DrawAsync((10, 20), (30, 40));

        await pad.ClearAsync();

        Assert.Null(Signed);
        Assert.Empty(cut.FindAll("[data-part=surface] > svg > path"));
    }

    [Fact]
    public async Task TypeNameAsync_ShouldSignWithTheTypedName_WhenTheNameIsTyped()
    {
        var cut = RenderPad();

        await cut.Tb().SignaturePad("Signature").TypeNameAsync("Ada Lovelace");

        Assert.Equal(("Ada Lovelace", 0), (Signed!.TypedName, Signed.Strokes.Count));
        Assert.Equal("true", cut.Find("[data-part=type-name]").GetAttribute("aria-pressed"));
        Assert.Empty(cut.FindAll("[data-part=surface]"));
    }

    [Fact]
    public async Task TypeNameAsync_ShouldLeaveThePadUnsigned_WhenTheNameIsOnlySpaces()
    {
        var cut = RenderPad();

        await cut.Tb().SignaturePad("Signature").TypeNameAsync("   ");

        Assert.Null(Signed);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Validate_ShouldCountAnEmptySignatureAsMissing_WhenThePadIsRequired(bool signed, bool valid)
    {
        var context = new EditContext(new object());
        Render<EditForm>(parameters => parameters.Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
            {
                builder.OpenComponent<TbSignaturePad>(0);
                builder.AddAttribute(1, nameof(TbSignaturePad.Label), "Signature");
                builder.AddAttribute(2, nameof(TbSignaturePad.Required), true);
                builder.AddAttribute(3, nameof(TbSignaturePad.Value), signed ? new Signature([], "Ada") : Signature.Empty);
                builder.CloseComponent();
            })));

        Assert.Equal(valid, context.Validate());
    }

    [Fact]
    public async Task TypeName_ShouldStartTheSignatureOver_WhenTheToggleSwitchesBackToDrawing()
    {
        var cut = RenderPad();
        await cut.Tb().SignaturePad("Signature").TypeNameAsync("Ada Lovelace");

        await cut.Find("[data-part=type-name]").ClickAsync(new());

        Assert.Null(Signed);
        Assert.Equal("false", cut.Find("[data-part=type-name]").GetAttribute("aria-pressed"));
        Assert.Single(cut.FindAll("[data-part=surface]"));
    }

    [Fact]
    public void TypeName_ShouldShowTheNameField_WhenTheValueIsATypedName()
    {
        Signed = new Signature([], "Ada Lovelace");

        var cut = RenderPad();

        Assert.Equal("true", cut.Find("[data-part=type-name]").GetAttribute("aria-pressed"));
        Assert.Equal("Ada Lovelace", cut.Find("[data-part=typed-name] input").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-part=surface]"));
    }

    [Fact]
    public async Task TypeName_ShouldSwitchToTheNameField_WhenTheAppKeepsAnEmptySignature()
    {
        Signed = Signature.Empty;
        var cut = RenderPad();

        await cut.Find("[data-part=type-name]").ClickAsync(new());
        cut.Render(parameters => parameters.Add(pad => pad.Value, Signature.Empty));

        Assert.Equal("true", cut.Find("[data-part=type-name]").GetAttribute("aria-pressed"));
        Assert.Single(cut.FindAll("[data-part=typed-name]"));
    }

    [Fact]
    public void Pad_ShouldAttachItsScriptAgain_WhenTheValueGoesFromTypedBackToDrawn()
    {
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var module = JSInterop.SetupModule("./_content/Trailblazor/signature-pad.js");
        module.SetupModule("createSignaturePad", _ => true);
        var cut = RenderPad();

        cut.Render(parameters => parameters.Add(pad => pad.Value, new Signature([], "Ada Lovelace")));
        cut.Render(parameters => parameters.Add(pad => pad.Value, new Signature([new([new(1, 2), new(3, 4)])])));

        cut.WaitForAssertion(() => Assert.Equal(2, module.Invocations["createSignaturePad"].Count));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task DrawAsync_ShouldChangeNothing_WhenThePadIsDisabledOrReadOnly(bool disabled, bool readOnly)
    {
        var cut = RenderPad(disabled, readOnly);

        await cut.Tb().SignaturePad("Signature").DrawAsync((10, 20), (30, 40));

        Assert.Null(Signed);
        Assert.True(cut.Find("[data-part=surface]").HasAttribute("data-locked"));
        Assert.True(cut.Find("[data-part=type-name]").HasAttribute("disabled"));
    }

    [Fact]
    public void ToSvg_ShouldDrawEachStrokeAsARoundEndedPath_WhenCalled()
    {
        var signature = new Signature([new([new(1, 2), new(3, 4)]), new([new(5, 6)])]);

        var svg = signature.ToSvg("#123");

        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 600 200\"", svg);
        Assert.Contains("<path d=\"M1 2 L3 4\" fill=\"none\" stroke=\"#123\" stroke-width=\"3\" stroke-linecap=\"round\"", svg);
        Assert.Contains("<path d=\"M5 6 L5 6\"", svg);
    }

    [Fact]
    public void ToSvg_ShouldDrawInThePensWidthOverTheBackground_WhenGivenThem()
    {
        var signature = new Signature([new([new(1, 2), new(3, 4)])]);

        var svg = signature.ToSvg("#123", 1.5, "#fffbe6");
        var plain = signature.ToSvg();

        Assert.Contains("<rect width=\"600\" height=\"200\" fill=\"#fffbe6\"/>", svg);
        Assert.True(svg.IndexOf("<rect", StringComparison.Ordinal) < svg.IndexOf("<path", StringComparison.Ordinal));
        Assert.Contains("stroke=\"#123\" stroke-width=\"1.5\"", svg);
        Assert.DoesNotContain("<rect", plain);
    }

    [Fact]
    public void Render_ShouldDrawThePadInThePensColorWidthAndBackground_WhenGivenThem()
    {
        var cut = Render<TbSignaturePad>(parameters => parameters.Add(pad => pad.Label, "Signature")
            .Add(pad => pad.StrokeColor, "#1F3A93").Add(pad => pad.StrokeWidth, 4.5)
            .Add(pad => pad.Background, "#FFFBE6"));
        var plain = Render<TbSignaturePad>(parameters => parameters.Add(pad => pad.Label, "Plain"));

        Assert.Equal("color: #1F3A93; background: #FFFBE6; --_tb-signature-pad-stroke-width: 4.5",
            cut.Find("[data-part=surface]").GetAttribute("style"));
        Assert.Null(plain.Find("[data-part=surface]").GetAttribute("style"));
    }

    [Fact]
    public async Task ToPngAsync_ShouldDrawWithThePadsPen_WhenCalled()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/signature-pad.js");
        module.Setup<IJSStreamReference>("toPng", _ => true).SetResult(new BlobReference([1]));
        var cut = Render<TbSignaturePad>(parameters => parameters.Add(pad => pad.Label, "Signature")
            .Add(pad => pad.Value, new Signature([new([new(1, 2)])])).Add(pad => pad.StrokeColor, "#1F3A93")
            .Add(pad => pad.StrokeWidth, 2).Add(pad => pad.Background, "white"));

        await cut.InvokeAsync(cut.Instance.ToPngAsync);

        var svg = (string)module.VerifyInvoke("toPng").Arguments[0]!;
        Assert.Contains("fill=\"white\"", svg);
        Assert.Contains("stroke=\"#1F3A93\" stroke-width=\"2\"", svg);
    }

    [Fact]
    public async Task ToPngAsync_ShouldThrow_WhenThePngIsLargerThanThePadReads()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/signature-pad.js");
        module.Setup<IJSStreamReference>("toPng", _ => true).SetResult(new BlobReference(new byte[10_000_001]));
        var cut = Render<TbSignaturePad>(parameters => parameters.Add(pad => pad.Label, "Signature")
            .Add(pad => pad.Value, new Signature([new([new(1, 2)])])));

        var exception =
            await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(cut.Instance.ToPngAsync));

        Assert.IsType<ArgumentOutOfRangeException>(exception.InnerException);
    }

    [Fact]
    public async Task ToPngAsync_ShouldMakeAnImageTheSizeOfTheSignaturesSpace_WhenTheSpaceIsHigher()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/signature-pad.js");
        module.Setup<IJSStreamReference>("toPng", _ => true).SetResult(new BlobReference([1]));
        var cut = Render<TbSignaturePad>(parameters => parameters.Add(pad => pad.Label, "Signature")
            .Add(pad => pad.Value, new Signature([new([new(1, 2)])]) { SpaceHeight = 400 }));

        await cut.InvokeAsync(cut.Instance.ToPngAsync);

        Assert.Equal([600d, 400d], module.VerifyInvoke("toPng").Arguments.Skip(1));
    }

    [Fact]
    public void ToSvg_ShouldWriteTheTypedNameAsText_WhenTheNameIsTyped()
    {
        var svg = new Signature([], "Ada <Byron>").ToSvg();

        Assert.Contains(">Ada &lt;Byron&gt;</text>", svg);
        Assert.DoesNotContain("<path", svg);
    }

    [Fact]
    public void Render_ShouldGiveThePadTheSpacesShape_WhenGivenASpaceHeight()
    {
        var cut = RenderPad(spaceHeight: 400);

        Assert.All(cut.FindAll("[data-part=surface] > svg"),
            svg => Assert.Equal("0 0 600 400", svg.GetAttribute("viewBox")));
        Assert.Equal("--_tb-signature-pad-aspect: 1.5", cut.Find("[data-part=surface]").GetAttribute("style"));
    }

    [Fact]
    public async Task DrawAsync_ShouldKeepTheStrokeInThePadsSpace_WhenGivenASpaceHeight()
    {
        var cut = RenderPad(spaceHeight: 400);

        await cut.Tb().SignaturePad("Signature").DrawAsync((10, 350), (700, 500));

        Assert.Equal([new SignaturePoint(10, 350), new(600, 400)], Signed!.Strokes.Single().Points);
        Assert.Equal(400, Signed.SpaceHeight);
    }

    [Fact]
    public async Task DrawAsync_ShouldKeepAStoredSignatureInItsOwnSpace_WhenThePadsSpaceDiffers()
    {
        Signed = new Signature([new([new(10, 20), new(30, 40)])]);
        var cut = RenderPad(spaceHeight: 400);

        Assert.Equal("0 0 600 200", cut.Find("[data-part=surface] > svg").GetAttribute("viewBox"));
        Assert.Null(cut.Find("[data-part=surface]").GetAttribute("style"));
        await cut.Tb().SignaturePad("Signature").DrawAsync((50, 350), (60, 100));

        Assert.Equal((2, 200d), (Signed.Strokes.Count, Signed.SpaceHeight));
        Assert.Equal(new SignaturePoint(50, 200), Signed.Strokes[1].Points[0]);
    }

    [Fact]
    public async Task UndoAsync_ShouldKeepTheSignaturesSpace_WhenAStrokeIsLeft()
    {
        var cut = RenderPad(spaceHeight: 600);
        var pad = cut.Tb().SignaturePad("Signature");
        await pad.DrawAsync((10, 20), (30, 500));
        await pad.DrawAsync((100, 20), (130, 40));

        await pad.UndoAsync();

        Assert.Equal((1, 600d), (Signed!.Strokes.Count, Signed.SpaceHeight));
    }

    [Fact]
    public async Task TypeNameAsync_ShouldKeepThePadsSpace_WhenGivenASpaceHeight()
    {
        var cut = RenderPad(spaceHeight: 300);

        await cut.Tb().SignaturePad("Signature").TypeNameAsync("Ada Lovelace");

        Assert.Equal(300, Signed!.SpaceHeight);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-200)]
    public void Render_ShouldThrow_WhenGivenASpaceHeightThatIsntPositive(double spaceHeight)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderPad(spaceHeight: spaceHeight));
    }

    [Fact]
    public void ToSvg_ShouldDrawTheWholeSpace_WhenTheSpaceIsHigher()
    {
        var drawn = new Signature([new([new(1, 380)])]) { SpaceHeight = 400 };
        var typed = new Signature([], "Ada") { SpaceHeight = 400 };

        var svg = drawn.ToSvg(background: "white");

        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 600 400\" width=\"600\" "
            + "height=\"400\">", svg);
        Assert.Contains("<rect width=\"600\" height=\"400\"", svg);
        Assert.Contains("y=\"220\"", typed.ToSvg());
    }

    [Fact]
    public void ToSvg_ShouldDrawAsBefore_WhenTheSignatureWasStoredWithoutASpace()
    {
        var drawn = JsonSerializer.Deserialize<Signature>(
            """{"Strokes":[{"Points":[{"X":1,"Y":2},{"X":3,"Y":4}]}]}""")!;
        var typed = JsonSerializer.Deserialize<Signature>("""{"Strokes":[],"TypedName":"Ada"}""")!;

        Assert.Equal(Signature.Height, drawn.SpaceHeight);
        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 600 200\" width=\"600\" "
            + "height=\"200\">", drawn.ToSvg());
        Assert.Contains("<text x=\"300\" y=\"120\"", typed.ToSvg());
        Assert.Equal(drawn, JsonSerializer.Deserialize<Signature>(JsonSerializer.Serialize(drawn)));
    }

    [Fact]
    public void Render_ShouldShowNoFullScreenButton_WhenShowFullScreenIsOff()
    {
        var cut = RenderPad();

        Assert.Empty(cut.FindAll("[data-part=full-screen]"));
        Assert.Empty(cut.FindAll("dialog"));
    }

    [Fact]
    public async Task FullScreen_ShouldOpenADialogThatDrawsOnTheSameSignature_WhenPressed()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var cut = Render<TbSignaturePad>(parameters => parameters.Add(pad => pad.Label, "Signature")
            .Add(pad => pad.ShowFullScreen, true).Add(pad => pad.SpaceHeight, 300)
            .Add(pad => pad.TelemetryName, "waiver").Add(pad => pad.ValueChanged, (Signature signature) => Signed = signature));

        await cut.Find("[data-part=full-screen]").ClickAsync(new());
        var dialog = cut.Find("dialog");
        await cut.Find("dialog [data-part=surface]").TriggerEventAsync("ontbsignaturestroke",
            new SignatureStrokeEventArgs { Points = [10, 250, 30, 40] });

        Assert.Contains("tb-dialog--full", dialog.ClassList);
        Assert.Equal("Signature", cut.Find($"#{dialog.GetAttribute("aria-labelledby")}").TextContent);
        Assert.Equal("0 0 600 300", cut.Find("dialog [data-part=surface] > svg").GetAttribute("viewBox"));
        Assert.Equal(new SignaturePoint(10, 250), Signed!.Strokes.Single().Points[0]);
        Assert.Equal(2, cut.FindAll("[data-part=surface] > svg:not([data-part=draft]) > path").Count);
        Assert.Contains("enter_full_screen",
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.action"]));
        await cut.Find("dialog [data-part=done]").ClickAsync(new());
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("dialog")));
    }

    [Fact]
    public async Task FullScreen_ShouldAttachTheScriptToTheDialogsSurface_WhenEachDialogOpens()
    {
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var module = JSInterop.SetupModule("./_content/Trailblazor/signature-pad.js");
        module.SetupModule("createSignaturePad", _ => true);
        var cut = RenderPad(fullScreen: true);

        await cut.Find("[data-part=full-screen]").ClickAsync(new());
        cut.WaitForAssertion(() => Assert.Equal(2, module.Invocations["createSignaturePad"].Count));
        await cut.Find("dialog [data-part=done]").ClickAsync(new());
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("dialog")));
        await cut.Find("[data-part=full-screen]").ClickAsync(new());

        cut.WaitForAssertion(() => Assert.Equal(3, module.Invocations["createSignaturePad"].Count));
    }

    [Fact]
    public async Task FullScreen_ShouldAttachTheScriptToTheNewDialog_WhenOpenedAgainWhileTheLastOneFadesOut()
    {
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var module = JSInterop.SetupModule("./_content/Trailblazor/signature-pad.js");
        module.SetupModule("createSignaturePad", _ => true);
        // The closed dialog's fade-out ends only when the test says so.
        var fade = JSInterop.SetupModule("./_content/Trailblazor/dialog.js").SetupModule("openDialog", _ => true)
            .SetupVoid("close");
        var cut = RenderPad(fullScreen: true);
        await cut.Find("[data-part=full-screen]").ClickAsync(new());

        await cut.Find("dialog [data-part=done]").ClickAsync(new());
        await cut.Find("[data-part=full-screen]").ClickAsync(new());
        await cut.InvokeAsync(fade.SetVoidResult);

        cut.WaitForAssertion(() => Assert.Equal(
            Assert.Single(cut.FindAll("dialog [data-part=surface]")).GetAttribute("blazor:elementreference"),
            ((ElementReference)module.Invocations["createSignaturePad"][^1].Arguments[0]!).Id));
    }

    [Fact]
    public async Task FullScreen_ShouldCloseAndStayClosed_WhenShowFullScreenIsTurnedOffAndOnAgain()
    {
        var cut = RenderPad(fullScreen: true);
        await cut.Find("[data-part=full-screen]").ClickAsync(new());

        cut.Render(parameters => parameters.Add(pad => pad.ShowFullScreen, false));
        cut.Render(parameters => parameters.Add(pad => pad.ShowFullScreen, true));

        Assert.Empty(cut.FindAll("dialog"));
    }

    [Fact]
    public void SpaceHeight_ShouldThrow_WhenASignatureIsGivenOneThatIsntPositive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Signature.Empty with { SpaceHeight = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            JsonSerializer.Deserialize<Signature>("""{"Strokes":[],"SpaceHeight":-1}"""));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void FullScreen_ShouldBeDisabled_WhenThePadIsDisabledOrReadOnly(bool disabled, bool readOnly)
    {
        var cut = RenderPad(disabled, readOnly, fullScreen: true);

        Assert.True(cut.Find("[data-part=full-screen]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task FullScreen_ShouldBeDisabled_WhenTheNameIsTyped()
    {
        var cut = RenderPad(fullScreen: true);

        await cut.Tb().SignaturePad("Signature").TypeNameAsync("Ada Lovelace");

        Assert.True(cut.Find("[data-part=full-screen]").HasAttribute("disabled"));
    }

    [Fact]
    public void Equals_ShouldCompareStrokesPointByPoint_WhenCalled()
    {
        Signature Make(double x) => new([new([new(1, 2), new(x, 4)])]);

        Assert.Equal(Make(3), Make(3));
        Assert.Equal(Make(3).GetHashCode(), Make(3).GetHashCode());
        Assert.NotEqual(Make(3), Make(5));
        Assert.NotEqual(new Signature([], "Ada"), new Signature([], "Byron"));
        Assert.NotEqual(Make(3), Make(3) with { SpaceHeight = 400 });
    }

    [Fact]
    public void IsEmpty_ShouldBeTrue_WhenNothingIsDrawnOrTyped()
    {
        Assert.True(Signature.Empty.IsEmpty);
        Assert.True(new Signature([], "  ").IsEmpty);
        Assert.False(new Signature([], "Ada").IsEmpty);
    }
}
