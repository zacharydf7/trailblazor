using System.Runtime.CompilerServices;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Trailblazor.Testing;
using Trailblazor.Tests.Primitives;

namespace Trailblazor.Tests.Components;

public class TbAiPromptInlineTests : BunitContext
{
    private const string Summary = "The ridge trail is long and steep.";
    private readonly BunitJSModuleInterop _module;
    private readonly BunitJSModuleInterop _prompt;
    private string? _value = Summary;
    private AiPromptRequest? _asked;

    public TbAiPromptInlineTests()
    {
        this.AddTrailblazor();
        _module = JSInterop.SetupModule("./_content/Trailblazor/ai-prompt.js");
        _prompt = _module.SetupModule("createAiPrompt", _ => true);
        _prompt.SetupVoid("setOpen", _ => true).SetVoidResult();
    }

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    [Fact]
    public async Task Open_ShouldShowThePromptOverTheFieldsBox_WhenTheButtonIsPressed()
    {
        var cut = RenderField(Answer("Done."));
        var trigger = cut.Find("[data-part=trigger]");

        Assert.False(cut.Tb().AiPrompt().IsOpen);
        await cut.Tb().AiPrompt("Rewrite with AI").OpenAsync();

        Assert.True(cut.Tb().AiPrompt().IsOpen);
        Assert.Equal(("Rewrite with AI", "dialog", "true"), (cut.Find("[data-part=trigger]").GetAttribute("aria-label"),
            cut.Find("[data-part=trigger]").GetAttribute("aria-haspopup"),
            cut.Find("[data-part=trigger]").GetAttribute("aria-expanded")));
        var section = cut.Find("section");
        Assert.Equal((section.Id, "dialog", "manual"),
            (trigger.GetAttribute("aria-controls"), section.GetAttribute("role"), section.GetAttribute("popover")));
        // No editor: the script opens it against the field's box.
        Assert.Equal([true, null], _prompt.Invocations["setOpen"][^1].Arguments);
    }

    [Fact]
    public async Task FocusAsync_ShouldOpenThePromptThenFocusItsBox_WhenItIsInline()
    {
        var cut = RenderField(Answer("Done."));
        var prompt = cut.FindComponent<TbAiPrompt>();

        await prompt.InvokeAsync(async () => await prompt.Instance.FocusAsync());

        Assert.True(cut.Tb().AiPrompt().IsOpen);
        Assert.Equal(true, _prompt.Invocations["setOpen"][^1].Arguments[0]);

        await prompt.InvokeAsync(async () => await prompt.Instance.FocusAsync());

        Assert.True(cut.Tb().AiPrompt().IsOpen);
        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public async Task Prompt_ShouldStreamTheSuggestionBesideTheOriginalAndMarkTheChangedWords_WhenGenerated()
    {
        var gate = new TaskCompletionSource();
        var cut = RenderField((request, token) => Held(gate, token));

        await cut.Tb().AiPrompt().OpenAsync();
        var generating = cut.Tb().AiPrompt().PromptAsync("Make it friendly");
        var streaming = (cut.Find("[data-part=text]").InnerHtml, cut.Find("[data-part=output]")
            .GetAttribute("aria-busy"), cut.Find("[data-part=accept]").HasAttribute("disabled"));
        gate.SetResult();
        await generating;

        var prompt = cut.Tb().AiPrompt();
        Assert.Equal(new AiPromptRequest("Make it friendly", Summary), _asked);
        Assert.Equal(("The ridge trail is", "true", true), streaming);
        Assert.Equal(["The ridge trail is short and shady."], prompt.Responses);
        Assert.Equal([AiPromptStatus.Done], prompt.Statuses);
        Assert.Equal(Summary, prompt.Original);
        Assert.Equal(["long", "steep."], cut.FindAll("[data-part=original] del").Select(word => word.TextContent));
        Assert.Equal(["short", "shady."], cut.FindAll("[data-part=text] ins").Select(word => word.TextContent));
        Assert.Equal(["Original", "Suggested"], cut.FindAll(".tb-ai-prompt__caption").Select(caption =>
            caption.TextContent));
        Assert.Equal(["Generating a response", "Response ready"], Announcer.Polite);
    }

    [Fact]
    public async Task Accept_ShouldPutTheSuggestionInTheFieldAndClose_WhenPressed()
    {
        var cut = RenderField(Answer("A short, shady loop."));

        await cut.Tb().AiPrompt().OpenAsync();
        await cut.Tb().AiPrompt().PromptAsync("Shorten it");
        await cut.Tb().AiPrompt().AcceptAsync();

        Assert.Equal("A short, shady loop.", _value);
        Assert.False(cut.Tb().AiPrompt().IsOpen);
        Assert.Equal([false, null], _prompt.Invocations["setOpen"][^1].Arguments);
        JSInterop.VerifyFocusAsyncInvoke().Arguments[0].ShouldBeElementReferenceTo(cut.Find("input"));
    }

    [Fact]
    public async Task Reject_ShouldLeaveTheFieldsTextAndClose_WhenPressed()
    {
        var cut = RenderField(Answer("A short, shady loop."));

        await cut.Tb().AiPrompt().OpenAsync();
        await cut.Tb().AiPrompt().PromptAsync("Shorten it");
        await cut.Tb().AiPrompt().RejectAsync();

        Assert.Equal(Summary, _value);
        Assert.False(cut.Tb().AiPrompt().IsOpen);
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().AiPrompt().AcceptAsync());
        Assert.Equal("This AI prompt has no suggestion to accept.", thrown.Message);
    }

    [Fact]
    public async Task Stop_ShouldEndTheSuggestionAndSaySo_WhenEscapeIsPressedWhileItStreams()
    {
        var gate = new TaskCompletionSource();
        var cut = RenderField((request, token) => Held(gate, token));

        await cut.Tb().AiPrompt().OpenAsync();
        var generating = cut.Tb().AiPrompt().PromptAsync("Make it friendly");
        await cut.Tb().AiPrompt().StopAsync();
        await generating;

        Assert.Equal([AiPromptStatus.Stopped], cut.Tb().AiPrompt().Statuses);
        Assert.Equal(["Generating a response", "Response stopped"], Announcer.Polite);
        Assert.True(cut.Tb().AiPrompt().IsOpen);
        // What arrived before the stop can still be accepted.
        await cut.Tb().AiPrompt().AcceptAsync();
        Assert.Equal("The ridge trail is", _value);
    }

    [Fact]
    public async Task Prompt_ShouldSaySoAndOfferNoAccept_WhenReviseThrowsBeforeAnyText()
    {
        var cut = RenderField((request, token) => throw new InvalidOperationException("The model is busy."));

        await cut.Tb().AiPrompt().OpenAsync();
        await cut.Tb().AiPrompt().PromptAsync("Make it friendly");

        Assert.Equal([AiPromptStatus.Failed], cut.Tb().AiPrompt().Statuses);
        Assert.Equal("Couldn't generate a response. Try again.", cut.Find("[data-part=error]").TextContent);
        Assert.Equal(["Generating a response", "Couldn't generate a response. Try again."], Announcer.Polite);
        Assert.True(cut.Find("[data-part=accept]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Prompt_ShouldShowOneSuggestionAtATime_WhenPromptedAgain()
    {
        var cut = RenderField((request, token) => Answer($"About {request.Prompt}")(request, token));

        await cut.Tb().AiPrompt().OpenAsync();
        await cut.Tb().AiPrompt().PromptAsync("the ridge");
        await cut.Tb().AiPrompt().PromptAsync("the river");

        Assert.Equal(["About the river"], cut.Tb().AiPrompt().Responses);
    }

    [Fact]
    public async Task Close_ShouldStopTheSuggestionAndCloseThePrompt_WhenTheScriptClosesIt()
    {
        var gate = new TaskCompletionSource();
        var cut = RenderField((request, token) => Held(gate, token));
        var events = (DotNetObjectReference<AiPromptEvents>)_module.Invocations["createAiPrompt"].Single()
            .Arguments[1]!;

        await cut.Tb().AiPrompt().OpenAsync();
        var generating = cut.Tb().AiPrompt().PromptAsync("Make it friendly");
        await cut.InvokeAsync(events.Value.OnClose);
        await generating;

        Assert.False(cut.Tb().AiPrompt().IsOpen);
        Assert.Equal(Summary, _value);
        Assert.Equal(["Generating a response", "Response stopped"], Announcer.Polite);
    }

    [Fact]
    public async Task Suggestion_ShouldFillTheBox_WhenAQuickActionIsChosen()
    {
        var cut = RenderField(Answer("Done."),
            prompt => prompt.Add(inline => inline.Suggestions, ["Shorten it", "Make it friendly"]));

        await cut.Tb().AiPrompt().OpenAsync();
        await cut.Tb().AiPrompt().ChooseSuggestionAsync("Shorten it");

        Assert.Equal("Shorten it", cut.Find("textarea[data-part=input]").GetAttribute("value"));
    }

    [Fact]
    public async Task Open_ShouldStartWithAnEmptyBoxAndNoSuggestion_WhenOpenedAgain()
    {
        var cut = RenderField(Answer("A short, shady loop."));

        await cut.Tb().AiPrompt().OpenAsync();
        await cut.Tb().AiPrompt().PromptAsync("Shorten it");
        cut.Find("textarea[data-part=input]").Input("Unsent");
        await cut.Tb().AiPrompt().RejectAsync();
        await cut.Tb().AiPrompt().OpenAsync();

        Assert.Empty(cut.Tb().AiPrompt().Responses);
        Assert.Equal("", cut.Find("textarea[data-part=input]").GetAttribute("value"));
    }

    [Fact]
    public async Task Prompt_ShouldThrow_WhenTheInlinePromptIsClosed()
    {
        var cut = RenderField(Answer("Done."));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().AiPrompt().PromptAsync("Shorten it"));

        Assert.Equal("This AI prompt is closed; open it with OpenAsync first.", thrown.Message);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Open_ShouldBeOff_WhenTheFieldIsDisabledOrReadOnly(bool disabled, bool readOnly)
    {
        var cut = RenderField(Answer("Done."), field: field => field.Add(text => text.Disabled, disabled)
            .Add(text => text.ReadOnly, readOnly));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().AiPrompt().OpenAsync());

        Assert.True(cut.Find("[data-part=trigger]").HasAttribute("disabled"));
        Assert.Equal("This AI prompt's button is off: the prompt, or the field it's in, is disabled or read-only, or "
            + "the editor it's in shows its preview or HTML source.", thrown.Message);
    }

    [Fact]
    public async Task Accept_ShouldBeOffAndLeaveTheText_WhenTheFieldTurnsReadOnlyWhileThePromptIsOpen()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderField(Answer("A short, shady loop."),
            prompt => prompt.Add(inline => inline.TelemetryName, "summary-rewrite"));

        await cut.Tb().AiPrompt().OpenAsync();
        await cut.Tb().AiPrompt().PromptAsync("Shorten it");
        cut.Render(field => field.Add(text => text.ReadOnly, true));
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().AiPrompt().AcceptAsync());

        Assert.True(cut.Find("[data-part=accept]").HasAttribute("disabled"));
        Assert.Equal("Accept is off: the suggestion has no text yet, the prompt is disabled or generating, or its "
            + "field is disabled or read-only.", thrown.Message);
        Assert.Equal(Summary, _value);
        Assert.Empty(telemetry.Used("summary-rewrite", "accept"));
    }

    [Fact]
    public async Task Telemetry_ShouldCountOpenGenerateAcceptAndReject_WhenItHasATelemetryName()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderField(Answer("A short, shady loop."),
            prompt => prompt.Add(inline => inline.TelemetryName, "summary-rewrite"));

        await cut.Tb().AiPrompt().OpenAsync();
        await cut.Tb().AiPrompt().PromptAsync("Shorten it");
        await cut.Tb().AiPrompt().AcceptAsync();
        await cut.Tb().AiPrompt().OpenAsync();
        await cut.Tb().AiPrompt().PromptAsync("Shorten it");
        await cut.Tb().AiPrompt().RejectAsync();

        Assert.Equal(["open", "generate", "accept", "open", "generate", "reject"],
            telemetry.Used("summary-rewrite").Select(use => use.Action));
        Assert.Equal(2, telemetry.Loads("summary-rewrite", "generate").Count);
    }

    [Fact]
    public void Render_ShouldThrow_WhenAnInlinePromptHasNoReviseOrNoField()
    {
        var noRevise = Assert.Throws<InvalidOperationException>(() => Render<TbTextField<string>>(field =>
            field.Add(text => text.Label, "Summary").Add<TbAiPrompt>(text => text.End, prompt =>
                prompt.Add(inline => inline.Label, "Rewrite with AI").Add(inline => inline.Inline, true))));
        var noField = Assert.Throws<InvalidOperationException>(() => Render<TbAiPrompt>(prompt =>
            prompt.Add(inline => inline.Label, "Rewrite with AI").Add(inline => inline.Inline, true)
                .Add(inline => inline.Revise, Answer("Done."))));

        Assert.Equal(("An inline TbAiPrompt needs a Revise function.",
            "An inline TbAiPrompt goes in the End of a TbTextField, a TbRichTextEditor or a TbMarkdownEditor."),
            (noRevise.Message, noField.Message));
    }

    [Fact]
    public async Task Accept_ShouldReplaceTheEditorsSelection_WhenThePromptIsInARichTextEditor()
    {
        var editor = JSInterop.SetupModule("./_content/Trailblazor/rich-text-editor.js")
            .SetupModule("attachRichTextEditor", _ => true);
        editor.Setup<IJSStreamReference>("holdSelection", _ => true)
            .SetResult(new BlobReference("\uFEFFlong and steep"u8.ToArray()));
        editor.SetupVoid("replaceHeld", _ => true).SetVoidResult();
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(text => text.Label, "Trail report")
            .Add<TbAiPrompt>(text => text.End, inline => inline.Add(rewrite => rewrite.Label, "Rewrite with AI")
                .Add(rewrite => rewrite.Inline, true).Add(rewrite => rewrite.Revise, (request, token) =>
                {
                    _asked = request;
                    return Stream(["short and shady"], token);
                })));

        await cut.Tb().AiPrompt().OpenAsync();
        await cut.Tb().AiPrompt().PromptAsync("Make it friendly");
        await cut.Tb().AiPrompt().AcceptAsync();

        Assert.Equal(new AiPromptRequest("Make it friendly", "long and steep"), _asked);
        Assert.Equal(["short and shady"], editor.Invocations["replaceHeld"].Select(call => call.Arguments[0]));
        // The script opens it against the editor's selection.
        Assert.IsAssignableFrom<IJSObjectReference>(_prompt.Invocations["setOpen"][0].Arguments[1]);
        Assert.False(cut.Tb().AiPrompt().IsOpen);
    }

    [Fact]
    public async Task Accept_ShouldReplaceTheWholeMarkdown_WhenThePromptIsInAMarkdownEditor()
    {
        JSInterop.SetupModule("./_content/Trailblazor/markdown-editor.js").SetupModule("createMarkdownEditor", _ => true);
        var cut = Render<TbMarkdownEditor>(parameters => parameters.Add(text => text.Label, "Trail notes")
            .Add(text => text.Value, Summary).Add(text => text.ValueChanged, value => _value = value)
            .Add<TbAiPrompt>(text => text.End, inline => inline.Add(rewrite => rewrite.Label, "Rewrite with AI")
                .Add(rewrite => rewrite.Inline, true).Add(rewrite => rewrite.Revise, Answer("**Short** and shady."))));

        await cut.Tb().AiPrompt().OpenAsync();
        await cut.Tb().AiPrompt().PromptAsync("Shorten it");
        var original = cut.Tb().AiPrompt().Original;
        await cut.Tb().AiPrompt().AcceptAsync();
        await cut.Tb().MarkdownEditor("Trail notes").ShowPreviewAsync();

        Assert.Equal((Summary, "**Short** and shady."), (original, _value));
        // The text is hidden behind the preview, so there is nothing to rewrite.
        Assert.True(cut.Find(".tb-ai-prompt__trigger").HasAttribute("disabled"));
    }

    [Fact]
    public async Task All_ShouldListTheFieldButNotItsPromptsBox_WhenTheFieldHasAnInlinePrompt()
    {
        var cut = RenderField(Answer("Done."));

        await cut.Tb().AiPrompt().OpenAsync();

        Assert.Equal(["Summary"], cut.Tb().All<TbTextFieldDriver>().Select(field => field.Label));
    }

    [Fact]
    public async Task Open_ShouldThrow_WhenThePromptIsNotInline()
    {
        var cut = Render<TbAiPrompt>(prompt => prompt.Add(panel => panel.Label, "Ask about this trail")
            .Add(panel => panel.Generate, (text, token) => Stream(["Done."], token)));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().AiPrompt().OpenAsync());

        Assert.Equal("This AI prompt isn't inline; only an inline prompt opens.", thrown.Message);
    }

    private IRenderedComponent<TbTextField<string>> RenderField(
        Func<AiPromptRequest, CancellationToken, IAsyncEnumerable<string>> revise,
        Action<ComponentParameterCollectionBuilder<TbAiPrompt>>? prompt = null,
        Action<ComponentParameterCollectionBuilder<TbTextField<string>>>? field = null) =>
        Render<TbTextField<string>>(parameters =>
        {
            parameters.Add(text => text.Label, "Summary").Add(text => text.Value, _value)
                .Add(text => text.ValueChanged, (string value) => _value = value)
                .Add<TbAiPrompt>(text => text.End, inline =>
                {
                    inline.Add(rewrite => rewrite.Label, "Rewrite with AI").Add(rewrite => rewrite.Inline, true)
                        .Add(rewrite => rewrite.Revise, (request, token) =>
                        {
                            _asked = request;
                            return revise(request, token);
                        });
                    prompt?.Invoke(inline);
                });
            field?.Invoke(parameters);
        });

    private static Func<AiPromptRequest, CancellationToken, IAsyncEnumerable<string>> Answer(params string[] chunks) =>
        (request, token) => Stream(chunks, token);

    private static async IAsyncEnumerable<string> Stream(string[] chunks,
        [EnumeratorCancellation] CancellationToken token = default)
    {
        foreach (var chunk in chunks)
        {
            await Task.Yield();
            token.ThrowIfCancellationRequested();
            yield return chunk;
        }
    }

    // Streams part of a suggestion, then waits on the gate, as a slow model does.
    private static async IAsyncEnumerable<string> Held(TaskCompletionSource gate,
        [EnumeratorCancellation] CancellationToken token = default)
    {
        yield return "The ridge trail is";
        await gate.Task.WaitAsync(token);
        yield return " short and shady.";
    }
}
