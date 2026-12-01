using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor.Tests;

public class TbResourceLocalizerTests : BunitContext
{
    public TbResourceLocalizerTests()
    {
        Services.AddTrailblazorLocalization();
        this.AddTrailblazor(options => options.Strings[TbStrings.AlertClose] = "Zumachen");
    }

    private ITbLocalizer Localizer => Services.GetRequiredService<ITbLocalizer>();

    [Theory]
    [InlineData("de-DE", "Nächste Seite")]
    [InlineData("de-AT", "Nächste Seite")]
    [InlineData("fr-CA", "Page suivante")]
    [InlineData("es-MX", "Página siguiente")]
    [InlineData("nl-BE", "Volgende pagina")]
    [InlineData("pl-PL", "Następna strona")]
    [InlineData("it-IT", "Pagina successiva")]
    [InlineData("pt-BR", "Próxima página")]
    [InlineData("pt-PT", "Próxima página")]
    [InlineData("ja-JP", "次のページ")]
    [InlineData("zh-CN", "下一页")]
    [InlineData("zh-SG", "下一页")]
    public void Indexer_ShouldGiveTheLanguagesText_WhenTheUICultureHasATranslation(string culture, string text)
    {
        UseCulture(culture);

        Assert.Equal(text, Localizer[TbStrings.PaginationNext]);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("ko-KR")]
    [InlineData("zh-TW")]
    [InlineData("")]
    public void Indexer_ShouldGiveEnglish_WhenTheUICultureHasNoTranslation(string culture)
    {
        UseCulture(culture);

        Assert.Equal(("Next page", "{0} files chosen."),
            (Localizer[TbStrings.PaginationNext], Localizer[TbStrings.FileUploadChosen]));
    }

    [Fact]
    public void Indexer_ShouldGiveTheAppsOverride_WhenTheAppSetsOne()
    {
        UseCulture("de-DE");

        Assert.Equal(("Zumachen", "Ausblenden"), (Localizer[TbStrings.AlertClose], Localizer[TbStrings.BannerClose]));
    }

    [Fact]
    public void Plural_ShouldTakeTheFormOfTheCountsCategory_WhenTheTranslationHasOne()
    {
        UseCulture("fr-FR");

        Assert.Equal(["{0} fichier choisi.", "1 fichier choisi.", "{0} fichiers choisis.", "{0} de fichiers choisis."],
            new[] { 0, 1, 2, 1_000_000 }.Select(count => Localizer.Plural(TbStrings.FileUploadChosen, count)));
    }

    [Fact]
    public void Plural_ShouldGiveTheKeysOwnText_WhenTheTranslationHasNoFormForTheCategory()
    {
        UseCulture("de-DE");

        Assert.Equal(["{0} Dateien ausgewählt.", "1 Datei ausgewählt.", "{0} Dateien ausgewählt."],
            new[] { 0, 1, 1_000_000 }.Select(count => Localizer.Plural(TbStrings.FileUploadChosen, count)));
    }

    [Fact]
    public void Plural_ShouldTakePolishsFewAndManyForms_WhenTheUICultureIsPolish()
    {
        UseCulture("pl-PL");

        var chosen = new[] { 1, 2, 5, 22, 25 }.Select(count => Localizer.Plural(TbStrings.FileUploadChosen, count));
        Assert.Equal(["Wybrano 1 plik.", "Wybrano {0} pliki.", "Wybrano {0} plików.", "Wybrano {0} pliki.",
            "Wybrano {0} plików."], chosen);
        Assert.Equal(["{0} element", "{0} elementy", "{0} elementów"],
            new[] { 1, 3, 12 }.Select(count => Localizer.Plural(TbStrings.TreeViewItemCount, count)));
    }

    [Fact]
    public void Plural_ShouldTakeItaliansManyAndOneForms_WhenTheUICultureIsItalian()
    {
        UseCulture("it-IT");

        Assert.Equal(["{0} file selezionati.", "1 file selezionato.", "{0} file selezionati.",
            "{0} di file selezionati."],
            new[] { 0, 1, 2, 1_000_000 }.Select(count => Localizer.Plural(TbStrings.FileUploadChosen, count)));
        Assert.Equal(["{0} elemento", "{0} elementi"],
            new[] { 1, 2 }.Select(count => Localizer.Plural(TbStrings.TreeViewItemCount, count)));
    }

    [Fact]
    public void Plural_ShouldTakePortuguesesOneFormForZeroAndManyForm_WhenTheUICultureIsPortuguese()
    {
        UseCulture("pt-BR");

        Assert.Equal(["{0} arquivo escolhido.", "1 arquivo escolhido.", "{0} arquivos escolhidos.",
            "{0} de arquivos escolhidos."],
            new[] { 0, 1, 2, 1_000_000 }.Select(count => Localizer.Plural(TbStrings.FileUploadChosen, count)));
        Assert.Equal(["{0} item", "{0} item", "{0} itens"],
            new[] { 0, 1, 2 }.Select(count => Localizer.Plural(TbStrings.TreeViewItemCount, count)));
    }

    // Japanese and Chinese have no #one forms, so a key without a one-form reads its own text for 1 too.
    [Theory]
    [InlineData("ja-JP", "1個のファイルを選択しました。", "{0}個のファイルを選択しました。", "{0}件の項目")]
    [InlineData("zh-CN", "已选择 1 个文件。", "已选择 {0} 个文件。", "{0} 项")]
    public void Plural_ShouldGiveTheOneFormForOneAndTheKeysTextOtherwise_WhenTheLanguageHasOneForm(string culture,
        string one, string chosen, string items)
    {
        UseCulture(culture);

        Assert.Equal([chosen, one, chosen, chosen],
            new[] { 0, 1, 2, 1_000_000 }.Select(count => Localizer.Plural(TbStrings.FileUploadChosen, count)));
        Assert.Equal([items, items],
            new[] { 1, 2 }.Select(count => Localizer.Plural(TbStrings.TreeViewItemCount, count)));
    }

    [Fact]
    public void Plural_ShouldGiveTheAppsForm_WhenTheAppOverridesOne()
    {
        using var context = new BunitContext();
        context.Services.AddTrailblazorLocalization();
        context.AddTrailblazor(options => options.Strings[$"{TbStrings.FileUploadChosen}#one"] = "{0} fichier.");
        UseCulture("fr-FR");

        Assert.Equal("{0} fichier.",
            context.Services.GetRequiredService<ITbLocalizer>().Plural(TbStrings.FileUploadChosen, 0));
    }

    [Fact]
    public void Plural_ShouldGiveTheAppsTextOverTheTranslatedForm_WhenTheAppOverridesTheKey()
    {
        using var context = new BunitContext();
        context.Services.AddTrailblazorLocalization();
        context.AddTrailblazor(options => options.Strings[TbStrings.FileUploadChosen] = "{0} documents choisis.");
        UseCulture("fr-FR");

        var localizer = context.Services.GetRequiredService<ITbLocalizer>();
        Assert.Equal(["{0} documents choisis.", "{0} documents choisis."],
            new[] { 0, 1_000_000 }.Select(count => localizer.Plural(TbStrings.FileUploadChosen, count)));
    }

    [Fact]
    public void AddTrailblazorLocalization_ShouldReplaceTheDefaultLocalizer_WhenCalledAfterAddTrailblazor()
    {
        using var context = new BunitContext();
        context.AddTrailblazor();
        context.Services.AddTrailblazorLocalization();

        Assert.IsType<TbResourceLocalizer>(context.Services.GetRequiredService<ITbLocalizer>());
    }

    [Fact]
    public void Components_ShouldSpeakGerman_WhenTheUICultureIsGerman()
    {
        UseCulture("de-DE");

        var pagination = Render<TbPagination>(parameters => parameters.Add(p => p.PageCount, 5).Add(p => p.Page, 2));
        var upload = Render<TbFileUpload>(parameters => parameters.Add(u => u.Label, "Belege")
            .Add(u => u.Multiple, true));
        var picker = Render<TbDatePicker<DateOnly>>(parameters => parameters.Add(p => p.Label, "Beginn"));
        upload.FindComponent<InputFile>().UploadFiles(
            InputFileContent.CreateFromBinary(new byte[10], "a.pdf", contentType: "application/pdf"),
            InputFileContent.CreateFromBinary(new byte[10], "b.pdf", contentType: "application/pdf"));

        Assert.Equal(("Vorherige Seite", "Nächste Seite"), (pagination.Find("[data-part=previous]").GetAttribute(
            "aria-label"), pagination.Find("[data-part=next]").GetAttribute("aria-label")));
        Assert.Equal("Legen Sie Dateien hier ab oder klicken Sie, um sie auszuwählen.",
            upload.Find(".tb-file-upload__prompt").TextContent.Trim());
        Assert.Contains("2 Dateien ausgewählt.", Services.GetRequiredService<FakeAnnouncer>().Polite);
        Assert.Equal(("TT.MM.JJJJ", "Datum auswählen"),
            (picker.Find("input[data-part=input]").GetAttribute("placeholder"),
                picker.Find("[data-part=trigger]").GetAttribute("aria-label")));
    }

    // CultureInfo's current cultures flow with the test's async context, so each test sets its own.
    private static void UseCulture(string name)
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
    }
}
