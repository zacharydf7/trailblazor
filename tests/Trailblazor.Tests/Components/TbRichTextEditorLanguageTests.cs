using System.Text.Json;
using Bunit;

namespace Trailblazor.Tests.Components;

public class TbRichTextEditorLanguageTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;

    public TbRichTextEditorLanguageTests()
    {
        this.AddTrailblazor();
        _module = JSInterop.SetupModule("./_content/Trailblazor/rich-text-editor.js");
        var handle = _module.SetupModule("attachRichTextEditor", _ => true);
        handle.SetupVoid("setValue", _ => true).SetVoidResult();
        handle.SetupVoid("setOptions", _ => true).SetVoidResult();
        handle.SetupVoid("setMentions", _ => true).SetVoidResult();
        handle.SetupVoid("insertCommand", _ => true).SetVoidResult();
        handle.SetupVoid("dispose", _ => true).SetVoidResult();
    }

    private const string Spoken = "<h2 lang=\"AR\">عنوان</h2><p><span lang=\"fr\">Bonjour</span></p>"
        + "<p>Body <span lang=\"DE\">Text</span></p><ul lang=\"es\"><li>Uno</li></ul>";

    [Fact]
    public void AllowLanguage_ShouldKeepTheValuesLanguages_WhenOn()
    {
        var spoken = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.Value, Spoken).Add(editor => editor.AllowLanguage, true));

        var attached = _module.Invocations["attachRichTextEditor"].Single().Arguments;

        Assert.Equal("<h2 lang=\"ar\">عنوان</h2><p lang=\"fr\">Bonjour</p><p>Body <span lang=\"de\">Text</span></p>"
            + "<ul><li lang=\"es\">Uno</li></ul>", attached[1]);
        Assert.Contains("\"language\":true", JsonSerializer.Serialize(attached[2]));
        // Languages are only kept, so the toolbar gets no button for them.
        Assert.Equal(Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes"))
            .FindAll("[data-part=toolbar] button").Count, spoken.FindAll("[data-part=toolbar] button").Count);
    }

    [Fact]
    public void AllowLanguage_ShouldDropTheValuesLanguages_WhenOff()
    {
        Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.Value, Spoken));

        var attached = _module.Invocations["attachRichTextEditor"].Single().Arguments;

        Assert.Equal("<h2>عنوان</h2><p>Bonjour</p><p>Body Text</p><ul><li>Uno</li></ul>", attached[1]);
        Assert.Contains("\"language\":false", JsonSerializer.Serialize(attached[2]));
    }

    [Fact]
    public async Task Driver_ShouldReadEachParagraphsLanguage_WhenAskedByItsText()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.AllowLanguage, true).Add(editor => editor.Value, "<p>Twice</p><p>Twice</p>"));
        var notes = cut.Tb().RichTextEditor("Notes");

        await notes.EnterAsync("<h1 lang=\"fr\">Lettre</h1><p lang=\"ar-sa\">سطر<br>ثان</p><p>Body</p>"
            + "<p>Twice</p><p>Twice</p>");

        Assert.Equal("fr", notes.LanguageOf("Lettre"));
        Assert.Equal("ar-SA", notes.LanguageOf("سطر\nثان"));
        Assert.Null(notes.LanguageOf("Body"));
        Assert.Throws<InvalidOperationException>(() => notes.LanguageOf("Missing"));
        Assert.Throws<InvalidOperationException>(() => notes.LanguageOf("Twice"));
    }

    [Fact]
    public async Task Driver_ShouldReadARunsLanguage_WhenAskedByItsParagraphAndItsText()
    {
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.AllowLanguage, true));
        var notes = cut.Tb().RichTextEditor("Notes");

        await notes.EnterAsync("<p lang=\"en\">The name <span lang=\"ar\">محمد</span> is <b>Arabic</b> and "
            + "<b>Arabic</b></p><ul><li lang=\"fr\">Un <i>deux</i></li></ul>");

        Assert.Equal("ar", notes.LanguageOf("The name محمد is Arabic and Arabic", "محمد"));
        // A run without a language of its own is read in its paragraph's.
        Assert.Equal("en", notes.LanguageOf("The name محمد is Arabic and Arabic", "The name "));
        Assert.Equal("fr", notes.LanguageOf("Un deux", "deux"));
        Assert.Throws<InvalidOperationException>(() => notes.LanguageOf("Un deux", "Missing"));
        Assert.Throws<InvalidOperationException>(() => notes.LanguageOf("The name محمد is Arabic and Arabic",
            "Arabic"));
    }

    [Fact]
    public async Task SlashCommandAsync_ShouldPutInTextWithALanguageAsTheScriptDoes_WhenItRunsAnAppsCommand()
    {
        string? notes = null;
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Notes")
            .Add(editor => editor.SlashCommands, true).Add(editor => editor.AllowLanguage, true)
            .Add(editor => editor.Commands, [new("Address") { Html = "<p lang=\"ar\">عنوان</p>" }])
            .Add(editor => editor.ValueChanged, (string html) => notes = html));
        var editor = cut.Tb().RichTextEditor("Notes");

        // The text keeps its language in place of the line, and as its own when it joins typed text.
        await editor.SlashCommandAsync("/add", "Address");
        Assert.Equal("<p lang=\"ar\">عنوان</p>", notes);
        await editor.SlashCommandAsync("To /add", "Address");
        Assert.Equal("<p>To <span lang=\"ar\">عنوان</span></p>", notes);
    }
}
