using System.Diagnostics.Metrics;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;

namespace Trailblazor.Tests.Components;

public class TbRichTextEditorPageTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;

    public TbRichTextEditorPageTests()
    {
        this.AddTrailblazor();
        _module = JSInterop.SetupModule("./_content/Trailblazor/rich-text-editor.js");
        var handle = _module.SetupModule("attachRichTextEditor", _ => true);
        handle.SetupVoid("setValue", _ => true).SetVoidResult();
        handle.SetupVoid("setOptions", _ => true).SetVoidResult();
        handle.SetupVoid("setMentions", _ => true).SetVoidResult();
        handle.SetupVoid("dispose", _ => true).SetVoidResult();
        handle.SetupVoid("flush", _ => true).SetVoidResult();
    }

    private JsonElement OptionsOf(int editor) => JsonSerializer.SerializeToElement(
        _module.Invocations["attachRichTextEditor"].ElementAt(editor).Arguments[2], JsonSerializerOptions.Web);

    [Fact]
    public void ShowPrint_ShouldAddAPrintButtonThatCtrlPAlsoPresses_WhenOn()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Letter")
            .Add(editor => editor.Formats, RichTextFormats.None).Add(editor => editor.Blocks, RichTextBlocks.None)
            .Add(editor => editor.ShowFind, true).Add(editor => editor.ShowSource, true)
            .Add(editor => editor.ShowPrint, true));
        var plain = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.Formats, RichTextFormats.None).Add(editor => editor.Blocks, RichTextBlocks.None));

        // The Print button comes after Find and replace and before HTML source, and the toolbar shows for it alone.
        Assert.Equal(["Undo", "Redo", "Find and replace", "Print", "HTML source"],
            cut.FindAll("[data-part=toolbar] button:is([data-command], [data-part=source-toggle])")
                .Select(button => button.GetAttribute("aria-label")));
        var print = cut.Find("button[data-part=print]");
        Assert.Equal(("print", "Control+P Meta+P", null), (print.GetAttribute("data-command"),
            print.GetAttribute("aria-keyshortcuts"), print.GetAttribute("aria-pressed")));
        // The script prints, and takes Ctrl+P, only when it has a page to print on: here the browser's own.
        Assert.Equal("", OptionsOf(0).GetProperty("print").GetString());
        Assert.Empty(plain.FindAll("[data-part=toolbar]"));
        Assert.Equal(JsonValueKind.Null, OptionsOf(1).GetProperty("print").ValueKind);
    }

    [Fact]
    public void PageSetup_ShouldShowThePageViewAndPrintOnItsPage_WhenGiven()
    {
        var setup = new RichTextPageSetup { Paper = RichTextPaper.A4, Margin = "2cm", Footer = "{page}" };
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Letter")
            .Add(editor => editor.PageSetup, setup).Add(editor => editor.ShowPrint, true));
        var plain = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes"));

        var editor = cut.Find("[data-part=editor]");
        Assert.Contains("tb-rich-text-editor--page", editor.ClassList);
        Assert.Equal(setup.ViewStyle(), editor.GetAttribute("style"));
        Assert.Equal(setup.PageRule(), OptionsOf(0).GetProperty("print").GetString());
        var unpaged = plain.Find("[data-part=editor]");
        Assert.DoesNotContain("tb-rich-text-editor--page", unpaged.ClassList);
        Assert.Null(unpaged.GetAttribute("style"));
    }

    [Fact]
    public void PageSetup_ShouldShowThePageViewWithoutAPrintButton_WhenShowPrintIsOff()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Letter")
            .Add(editor => editor.PageSetup, new RichTextPageSetup()));

        Assert.Contains("tb-rich-text-editor--page", cut.Find("[data-part=editor]").ClassList);
        Assert.Empty(cut.FindAll("button[data-part=print]"));
        Assert.Equal(JsonValueKind.Null, OptionsOf(0).GetProperty("print").ValueKind);
    }

    [Fact]
    public void Print_ShouldBeOff_WhenTheEditorIsDisabledOrShowsItsSource()
    {
        var disabled = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Letter")
            .Add(editor => editor.ShowPrint, true).Add(editor => editor.Disabled, true));
        var source = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.ShowPrint, true).Add(editor => editor.ShowSource, true));
        var readOnly = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Draft")
            .Add(editor => editor.ShowPrint, true).Add(editor => editor.ReadOnly, true));

        source.Find("button[data-part=source-toggle]").Click();

        Assert.True(disabled.Find("button[data-part=print]").HasAttribute("disabled"));
        // Nor does Ctrl+P print from a disabled editor.
        Assert.Equal(JsonValueKind.Null, OptionsOf(0).GetProperty("print").ValueKind);
        Assert.True(source.Find("button[data-part=print]").HasAttribute("disabled"));
        // Printing changes nothing, so a read-only editor prints.
        Assert.False(readOnly.Find("button[data-part=print]").HasAttribute("disabled"));
    }

    [Fact]
    public void Labels_ShouldRenameThePrintButton_WhenGiven()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Letter")
            .Add(editor => editor.ShowPrint, true).Add(editor => editor.Labels, new RichTextEditorLabels
            {
                Print = "Print letter",
            }));

        Assert.Equal("Print letter", cut.Find("button[data-part=print]").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Telemetry_ShouldCountAPrint_WhenTheScriptReportsOne()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Letter")
            .Add(editor => editor.TelemetryName, "trail-letter").Add(editor => editor.ShowPrint, true));

        await cut.Find("[data-part=input]").TriggerEventAsync("ontbrichtextused",
            new RichTextUsedEventArgs { Action = "print" });

        Assert.Equal(["print"],
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.action"]));
    }
}
