using System.Diagnostics.Metrics;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.JSInterop;

namespace Trailblazor.Tests.Components;

public class TbRichTextEditorLayoutTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;
    private readonly BunitJSModuleInterop _handle;

    public TbRichTextEditorLayoutTests()
    {
        this.AddTrailblazor();
        _module = JSInterop.SetupModule("./_content/Trailblazor/rich-text-editor.js");
        _handle = _module.SetupModule("attachRichTextEditor", _ => true);
        _handle.SetupVoid("setValue", _ => true).SetVoidResult();
        _handle.SetupVoid("setOptions", _ => true).SetVoidResult();
        _handle.SetupVoid("setMentions", _ => true).SetVoidResult();
        _handle.SetupVoid("dispose", _ => true).SetVoidResult();
    }

    private string Options =>
        JsonSerializer.Serialize(_module.Invocations["attachRichTextEditor"].Single().Arguments[2],
            JsonSerializerOptions.Web);

    [Fact]
    public void AllowAlignment_ShouldAddFourAlignmentButtonsAfterTheBlockButtons_WhenOn()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.Formats, RichTextFormats.None)
            .Add(editor => editor.Blocks, RichTextBlocks.Quotes | RichTextBlocks.Rules | RichTextBlocks.PageBreaks)
            .Add(editor => editor.AllowAlignment, true).Add(editor => editor.ShowUndo, false));

        var tools = cut.FindAll("[data-part=toolbar] button:is([data-block], [data-alignment], [data-command])")
            .Select(button => (button.GetAttribute("aria-label"), button.GetAttribute("data-alignment")));

        Assert.Equal([("Quote", null), ("Align start", "start"), ("Align center", "center"), ("Align end", "end"),
            ("Justify", "justify"), ("Horizontal line", null), ("Page break", null)], tools);
        // The script keeps each one's pressed state, as it does a block button's.
        Assert.All(cut.FindAll("button[data-alignment]"),
            button => Assert.Equal("false", button.GetAttribute("aria-pressed")));
        Assert.Contains("\"align\":true", Options);
    }

    [Fact]
    public void AllowAlignment_ShouldKeepTheValuesAlignment_WhenOnAndDropIt_WhenOff()
    {
        const string value = "<h2 data-tb-align=\"center\">Title</h2><p style=\"text-align:right\">Body</p>";
        var aligned = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.Value, value).Add(editor => editor.AllowAlignment, true));
        var plain = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.Value, value));

        var shown = _module.Invocations["attachRichTextEditor"].Select(call => call.Arguments[1]).ToList();

        Assert.Equal(["<h2 data-tb-align=\"center\">Title</h2><p data-tb-align=\"end\">Body</p>",
            "<h2>Title</h2><p>Body</p>"], shown);
        Assert.Empty(plain.FindAll("button[data-alignment]"));
        Assert.NotEmpty(aligned.FindAll("button[data-alignment]"));
    }

    [Fact]
    public void Labels_ShouldRenameTheAlignmentAndPageBreakButtons_WhenGiven()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.Blocks, RichTextBlocks.PageBreaks).Add(editor => editor.AllowAlignment, true)
            .Add(editor => editor.Labels, new RichTextEditorLabels
            {
                AlignStart = "Left", AlignCenter = "Middle", AlignEnd = "Right", Justify = "Full",
                PageBreak = "New page",
            }));

        Assert.Equal(["Left", "Middle", "Right", "Full"],
            cut.FindAll("button[data-alignment]").Select(button => button.GetAttribute("aria-label")));
        Assert.Equal("New page", cut.Find("button[data-command=pagebreak]").GetAttribute("aria-label"));
        // Each page break in the text is named by the same label, which the script writes on it.
        Assert.Contains("\"pageBreak\":\"New page\"", Options);
    }

    [Fact]
    public void PageBreaks_ShouldAddAPageBreakButtonWithCtrlEnter_WhenTheBlocksAllowThem()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.Blocks, RichTextBlocks.Rules | RichTextBlocks.PageBreaks)
            .Add(editor => editor.Value, "<p>a</p><hr data-tb-break=\"page\"><p>b</p>"));
        var without = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.Value, "<p>a</p><hr data-tb-break=\"page\"><p>b</p>"));

        var button = cut.Find("button[data-command=pagebreak]");
        var attached = _module.Invocations["attachRichTextEditor"].Select(call => call.Arguments).ToList();

        Assert.Equal(("Page break", "Control+Enter Meta+Enter", null), (button.GetAttribute("aria-label"),
            button.GetAttribute("aria-keyshortcuts"), button.GetAttribute("aria-pressed")));
        Assert.Contains("\"blocks\":\"rule pagebreak\"", JsonSerializer.Serialize(attached[0][2],
            JsonSerializerOptions.Web));
        Assert.Equal("<p>a</p><hr data-tb-break=\"page\"><p>b</p>", attached[0][1]);
        // Page breaks are off by default, like tables, so the default editor drops one.
        Assert.Empty(without.FindAll("button[data-command=pagebreak]"));
        Assert.Equal("<p>a</p><p>b</p>", attached[1][1]);
    }

    [Fact]
    public async Task SlashCommands_ShouldListAPageBreakAfterARule_WhenTheBlocksAllowBoth()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.SlashCommands, true).Add(editor => editor.AllowAlignment, true)
            .Add(editor => editor.Blocks, RichTextBlocks.Rules | RichTextBlocks.PageBreaks | RichTextBlocks.Tables));
        var events = (DotNetObjectReference<MentionInputEvents>)_handle.Invocations["setMentions"].Single()
            .Arguments[1]!;

        await cut.InvokeAsync(() => events.Value.OnQuery("/", "", 1, "paragraph"));

        // The alignment buttons aren't commands that a slash lists.
        Assert.Equal([("rule", "Horizontal line"), ("pagebreak", "Page break"), ("table", "Table")],
            cut.FindAll("[data-part=mention-list] [role=option]")
                .Select(option => (option.GetAttribute("data-mention-id"), option.GetAttribute("aria-label"))));
    }

    [Fact]
    public async Task Telemetry_ShouldCountAligningAndPageBreaks_WhenTheScriptReportsThem()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.TelemetryName, "trail-report").Add(editor => editor.AllowAlignment, true)
            .Add(editor => editor.Blocks, RichTextBlocks.PageBreaks));
        var area = cut.Find("[data-part=input]");

        await area.TriggerEventAsync("ontbrichtextused", new RichTextUsedEventArgs { Action = "align" });
        await area.TriggerEventAsync("ontbrichtextused", new RichTextUsedEventArgs { Action = "page_break" });
        await area.TriggerEventAsync("ontbrichtextused", new RichTextUsedEventArgs { Action = "other" });

        Assert.Equal(["align", "page_break"],
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.action"]));
        // The script reports them only for an editor that telemetry counts.
        Assert.Contains("\"counts\":true", Options);
    }

    [Fact]
    public async Task Driver_ShouldReadEachParagraphsAlignment_WhenAskedByItsText()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.AllowAlignment, true)
            .Add(editor => editor.Value, "<h1 data-tb-align=\"center\">Title</h1><p>Body</p><p>Twice</p><p>Twice</p>"));
        var notes = cut.Tb().RichTextEditor("Notes");

        await notes.EnterAsync("<h1 data-tb-align=\"center\">Title</h1><p data-tb-align=\"justify\">Line<br>two</p>"
            + "<p>Twice</p><p>Twice</p>");

        Assert.Equal(RichTextAlignment.Center, notes.AlignmentOf("Title"));
        Assert.Equal(RichTextAlignment.Justify, notes.AlignmentOf("Line\ntwo"));
        Assert.Throws<InvalidOperationException>(() => notes.AlignmentOf("Missing"));
        Assert.Throws<InvalidOperationException>(() => notes.AlignmentOf("Twice"));
    }

    [Fact]
    public void Telemetry_ShouldNotAskTheScriptToReport_WhenTheEditorHasNoTelemetryName()
    {
        Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.AllowAlignment, true));

        Assert.Contains("\"counts\":false", Options);
    }
}
