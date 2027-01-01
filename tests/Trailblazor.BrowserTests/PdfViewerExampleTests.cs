using Trailblazor.PdfViewer;
using Trailblazor.PdfViewer.Testing.Playwright;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class PdfViewerExampleTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CheckValuesExample_ShouldFollowEachWay_WhenAFieldOrItsValueOnThePageIsChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/pdf-viewer/checking-values");
        var viewer = new TbPdfViewerLocator(page);
        await viewer.WaitForReadyAsync();

        await Field("Supplier").FocusAsync();
        await Expect(viewer.Region("supplier")).ToHaveAttributeAsync("aria-selected", "true");
        await viewer.ClickRegionAsync("total");

        await Expect(Field("Total due")).ToBeFocusedAsync();
        await Expect(viewer.Region("total")).ToHaveAttributeAsync("aria-selected", "true");

        ILocator Field(string label) => page.GetByRole(AriaRole.Textbox, new() { Name = label });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DarkPagesExample_ShouldFollowTheThemeUntilTheUserChooses_WhenTheThemeChanges(string browser)
    {
        var page = await OpenAsync(browser, "/examples/pdf-viewer/dark-pages", new() { ColorScheme = ColorScheme.Light });
        var viewer = new TbPdfViewerLocator(page);
        var choices = page.Tb().ToggleGroup("Page colors");
        await viewer.WaitForReadyAsync();
        await Expect(viewer.Host).ToHaveAttributeAsync("data-page-colors", "dark");

        await choices.ChooseAsync("Follow the theme");
        await Expect(viewer.Host).ToHaveAttributeAsync("data-page-colors", "original");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await Expect(viewer.Host).ToHaveAttributeAsync("data-page-colors", "dark");
        await page.Tb().Button("Dark pages").ClickAsync();

        await Expect(viewer.Host).ToHaveAttributeAsync("data-page-colors", "original");
        Assert.Equal(["Original"], await choices.PressedAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task LayersExample_ShouldShowTheNamesInOneLanguage_WhenTheOtherIsChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/pdf-viewer/layers");
        await new TbPdfViewerLocator(page).WaitForReadyAsync();
        await page.GetByRole(AriaRole.Tab, new() { Name = "Layers" }).ClickAsync();
        var layers = page.Tb().Tree("Layers");
        var (english, spanish) = (page.GetByRole(AriaRole.Radio, new() { Name = "English" }),
            page.GetByRole(AriaRole.Radio, new() { Name = "Español" }));
        await Expect(english).ToBeCheckedAsync();

        await spanish.CheckAsync();
        await Expect(await layers.RowAsync("Español")).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(await layers.RowAsync("English")).ToHaveAttributeAsync("aria-checked", "false");
        await layers.CheckAsync("Names", "English");

        await Expect(english).ToBeCheckedAsync();
        await Expect(await layers.RowAsync("Español")).ToHaveAttributeAsync("aria-checked", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OwnPagesExample_ShouldRedrawItsPanel_WhenThePagesChangeColors(string browser)
    {
        var page = await OpenAsync(browser, "/examples/pdf-viewer/own-page-panel",
            new() { ColorScheme = ColorScheme.Light });
        var viewer = new TbPdfViewerLocator(page);
        await viewer.WaitForReadyAsync();
        await ExpectCornerAsync("255 255 255");

        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await ExpectCornerAsync("28 28 30");
        await page.AddStyleTagAsync(new() { Content = "tb-pdf-viewer { --tb-pdf-dark-paper: rgb(20, 33, 61) }" });
        await ExpectCornerAsync("20 33 61");
        await page.Tb().Checkbox("Dark pages in dark mode").UncheckAsync();

        await ExpectCornerAsync("255 255 255");

        // The top-left pixel of the first page's thumbnail, which is bare paper.
        Task ExpectCornerAsync(string color) => page.WaitForFunctionAsync("""
            color => {
                const image = document.querySelector("[role=group][aria-label=Pages] img");
                if (!image?.complete || image.naturalWidth === 0) {
                    return false;
                }
                const canvas = document.createElement("canvas");
                canvas.width = canvas.height = 1;
                const context = canvas.getContext("2d");
                context.drawImage(image, 0, 0);
                return [...context.getImageData(0, 0, 1, 1).data].slice(0, 3).join(" ") === color;
            }
            """, color);
    }

    // The fake viewer answers at once, so only a browser shows whether the form renders while the script is asked.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CommentsExample_ShouldAskForTheCommentAndKeepThePart_WhenOneIsDrawn(string browser)
    {
        var page = await OpenAsync(browser, "/examples/pdf-viewer/comments");
        var viewer = new TbPdfViewerLocator(page);
        await viewer.WaitForReadyAsync();
        var start = page.Tb().Button("Comment on a part");
        await start.ClickAsync();
        await viewer.WaitForToolAsync(PdfTool.DrawRectangle);

        await viewer.DrawAsync(new PageRect(66, 250, 300, 40));
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Comment" })).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Name the forecast's web site");
        await page.GetByRole(AriaRole.Button, new() { Name = "Post" }).ClickAsync();

        await Expect(viewer.Selected).ToHaveAccessibleNameAsync("You: Name the forecast's web site");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Comment on a part" })).ToBeFocusedAsync();
    }
}
