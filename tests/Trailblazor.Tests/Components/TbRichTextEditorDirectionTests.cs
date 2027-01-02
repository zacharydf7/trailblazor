using System.Diagnostics.Metrics;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.JSInterop;

namespace Trailblazor.Tests.Components;

public class TbRichTextEditorDirectionTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;
    private readonly BunitJSModuleInterop _handle;

    public TbRichTextEditorDirectionTests()
    {
        this.AddTrailblazor();
        _module = JSInterop.SetupModule("./_content/Trailblazor/rich-text-editor.js");
        _handle = _module.SetupModule("attachRichTextEditor", _ => true);
        _handle.SetupVoid("setValue", _ => true).SetVoidResult();
        _handle.SetupVoid("setOptions", _ => true).SetVoidResult();
        _handle.SetupVoid("setMentions", _ => true).SetVoidResult();
        _handle.SetupVoid("insertCommand", _ => true).SetVoidResult();
        _handle.SetupVoid("dispose", _ => true).SetVoidResult();
    }

    private string Options =>
        JsonSerializer.Serialize(_module.Invocations["attachRichTextEditor"].Single().Arguments[2],
            JsonSerializerOptions.Web);

    [Fact]
    public void AllowDirection_ShouldAddTwoDirectionButtonsAfterTheAlignmentButtons_WhenOn()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.Formats, RichTextFormats.None)
            .Add(editor => editor.Blocks, RichTextBlocks.Quotes | RichTextBlocks.Rules)
            .Add(editor => editor.AllowAlignment, true).Add(editor => editor.AllowDirection, true)
            .Add(editor => editor.ShowUndo, false));

        var tools = cut.FindAll("[data-part=toolbar] button:is([data-block], [data-alignment], [data-direction], "
                + "[data-command])")
            .Select(button => (button.GetAttribute("aria-label"), button.GetAttribute("data-direction")));

        Assert.Equal([("Quote", null), ("Align start", null), ("Align center", null), ("Align end", null),
            ("Justify", null), ("Left-to-right", "ltr"), ("Right-to-left", "rtl"), ("Horizontal line", null)], tools);
        // The script keeps each one's pressed state, as it does an alignment button's.
        Assert.All(cut.FindAll("button[data-direction]"),
            button => Assert.Equal("false", button.GetAttribute("aria-pressed")));
        Assert.Contains("\"direction\":true", Options);
    }

    [Fact]
    public void AllowDirection_ShouldKeepTheValuesDirection_WhenOnAndDropIt_WhenOff()
    {
        const string value = "<h2 dir=\"rtl\">عنوان</h2><p style=\"direction:ltr\">Body</p>";
        var directed = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.Value, value).Add(editor => editor.AllowDirection, true));
        var plain = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.Value, value));

        var attached = _module.Invocations["attachRichTextEditor"].Select(call => call.Arguments).ToList();

        Assert.Equal(["<h2 dir=\"rtl\">عنوان</h2><p dir=\"ltr\">Body</p>", "<h2>عنوان</h2><p>Body</p>"],
            attached.Select(arguments => arguments[1]));
        Assert.Contains("\"direction\":false", JsonSerializer.Serialize(attached[1][2], JsonSerializerOptions.Web));
        Assert.Empty(plain.FindAll("button[data-direction]"));
        Assert.NotEmpty(directed.FindAll("button[data-direction]"));
    }

    [Fact]
    public void Labels_ShouldRenameTheDirectionButtons_WhenGiven()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.AllowDirection, true)
            .Add(editor => editor.Labels, new RichTextEditorLabels { LeftToRight = "LTR", RightToLeft = "RTL" }));

        Assert.Equal(["LTR", "RTL"],
            cut.FindAll("button[data-direction]").Select(button => button.GetAttribute("aria-label")));
    }

    [Fact]
    public async Task SlashCommands_ShouldNotListTheDirectionButtons_WhenAllowDirectionIsOn()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.SlashCommands, true).Add(editor => editor.AllowDirection, true)
            .Add(editor => editor.Blocks, RichTextBlocks.Rules));
        var events = (DotNetObjectReference<MentionInputEvents>)_handle.Invocations["setMentions"].Single()
            .Arguments[1]!;

        await cut.InvokeAsync(() => events.Value.OnQuery("/", "", 1, "paragraph"));

        Assert.Equal(["rule"], cut.FindAll("[data-part=mention-list] [role=option]")
            .Select(option => option.GetAttribute("data-mention-id")));
    }

    [Fact]
    public async Task Telemetry_ShouldCountSettingADirection_WhenTheScriptReportsIt()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.TelemetryName, "letter").Add(editor => editor.AllowDirection, true));

        await cut.Find("[data-part=input]").TriggerEventAsync("ontbrichtextused",
            new RichTextUsedEventArgs { Action = "direction" });

        Assert.Equal(["direction"],
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.action"]));
    }

    [Fact]
    public async Task Driver_ShouldReadEachParagraphsDirection_WhenAskedByItsText()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.AllowDirection, true).Add(editor => editor.Value, "<p>Twice</p><p>Twice</p>"));
        var notes = cut.Tb().RichTextEditor("Notes");

        await notes.EnterAsync("<h1 dir=\"ltr\">Letter</h1><p dir=\"rtl\">سطر<br>ثان</p><p>Body</p>"
            + "<p>Twice</p><p>Twice</p>");

        Assert.Equal(RichTextDirection.LeftToRight, notes.DirectionOf("Letter"));
        Assert.Equal(RichTextDirection.RightToLeft, notes.DirectionOf("سطر\nثان"));
        Assert.Equal(RichTextDirection.Auto, notes.DirectionOf("Body"));
        Assert.Throws<InvalidOperationException>(() => notes.DirectionOf("Missing"));
        Assert.Throws<InvalidOperationException>(() => notes.DirectionOf("Twice"));
    }

    [Fact]
    public async Task SlashCommandAsync_ShouldPutInTextWithADirectionAsTheScriptDoes_WhenItRunsAnAppsCommand()
    {
        string? notes = null;
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.SlashCommands, true).Add(editor => editor.AllowDirection, true)
            .Add(editor => editor.Commands, [new("Address") { Html = "<p dir=\"rtl\">عنوان</p>" }])
            .Add(editor => editor.ValueChanged, (string html) => notes = html));
        var editor = cut.Tb().RichTextEditor("Notes");

        // The text keeps its direction in place of the line, and takes the line's when it joins typed text.
        await editor.SlashCommandAsync("/add", "Address");
        Assert.Equal("<p dir=\"rtl\">عنوان</p>", notes);
        await editor.SlashCommandAsync("To /add", "Address");
        Assert.Equal("<p>To عنوان</p>", notes);
    }
}
