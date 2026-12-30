using System.Globalization;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class SignaturePadTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    private static ILocator Output(IPage page, string name) =>
        page.GetByRole(AriaRole.Status, new() { Name = name, Exact = true });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TypedName_ShouldSitInAFieldBox_WhenShown(string browser)
    {
        var page = await OpenAsync(browser, "/signature-pad", new() { ForcedColors = ForcedColors.Active });

        await page.Tb().SignaturePad("Signature").TypeNameAsync("Ada Lovelace");

        var box = page.Locator("[data-part=typed-name] input").Locator("..");
        foreach (var side in new[] { "top", "right", "bottom", "left" })
        {
            await Expect(box).ToHaveCSSAsync($"border-{side}-style", "solid");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Draw_ShouldAddAStrokeAndUndoTakesItBack_WhenDrawnWithTheMouse(string browser)
    {
        var page = await OpenAsync(browser, "/signature-pad");
        var pad = page.Tb().SignaturePad("Signature");

        await pad.DrawAsync((50, 50), (150, 120), (300, 80));

        await Expect(Output(page, "Signed")).ToHaveTextAsync("1 strokes");
        await Expect(page.Locator("[data-part=surface]")).ToHaveAttributeAsync("aria-label", "Signature, signed");
        await pad.UndoAsync();
        await Expect(Output(page, "Signed")).ToHaveTextAsync("nothing");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task UndoAndClear_ShouldKeepFocus_WhenPressingThemLeavesNothingDrawn(string browser)
    {
        var page = await OpenAsync(browser, "/signature-pad");
        var pad = page.Tb().SignaturePad("Signature");
        foreach (var name in new[] { "Undo", "Clear" })
        {
            await pad.DrawAsync((50, 50), (150, 120));
            await Expect(Output(page, "Signed")).ToHaveTextAsync("1 strokes");
            var button = page.GetByRole(AriaRole.Button, new() { Name = name });
            await button.FocusAsync();

            await page.Keyboard.PressAsync("Enter");

            await Expect(Output(page, "Signed")).ToHaveTextAsync("nothing");
            await Expect(button).ToBeDisabledAsync();
            await Expect(button).ToBeFocusedAsync();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Draw_ShouldUseThePadsPen_WhenGivenAColorAndWidth(string browser)
    {
        var page = await OpenAsync(browser, "/examples/signature-pad/pen");

        await page.Tb().SignaturePad("Permit holder's signature").DrawAsync((50, 50), (150, 120));

        var stroke = page.Locator("[data-part=surface] svg:not([data-part=draft]) path").First;
        await Expect(stroke).ToHaveCSSAsync("stroke-width", "4px");
        await Expect(stroke).ToHaveCSSAsync("stroke", "rgb(31, 58, 147)");
        // The stroke still being drawn shows in the draft layer, which takes the same pen.
        var draft = page.Locator("[data-part=draft]");
        await Expect(draft).ToHaveCSSAsync("stroke-width", "4px");
        await Expect(draft).ToHaveCSSAsync("stroke", "rgb(31, 58, 147)");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Draw_ShouldKeepPointsInTheSignaturesSpace_WhenThePadIsShownSmaller(string browser)
    {
        var page = await OpenAsync(browser, "/signature-pad");
        Assert.InRange((await page.Locator("[data-part=surface]").BoundingBoxAsync())!.Width, 290, 310);

        await page.Tb().SignaturePad("Signature").DrawAsync((50, 50), (150, 120));

        await Expect(Output(page, "First point")).Not.ToHaveTextAsync("");
        var point = (await Output(page, "First point").TextContentAsync())!.Split(',')
            .Select(part => double.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        Assert.InRange(point[0], 48, 52);
        Assert.InRange(point[1], 48, 52);
    }

    private static async Task<double[]> FirstPointAsync(ILocator surface)
    {
        var path = surface.Locator(":scope > svg:not([data-part=draft]) > path").First;
        var start = (await path.GetAttributeAsync("d"))!.Split(' ', 'L')[..2];
        return [double.Parse(start[0].TrimStart('M'), CultureInfo.InvariantCulture),
            double.Parse(start[1], CultureInfo.InvariantCulture)];
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Draw_ShouldMapThePointerIntoTheHigherSpace_WhenGivenASpaceHeight(string browser)
    {
        var page = await OpenAsync(browser, "/examples/signature-pad/space");
        var surface = page.Locator("[data-part=surface]");
        var box = (await surface.BoundingBoxAsync())!;
        Assert.InRange(box.Width / box.Height, 1.95, 2.05);

        await page.Tb().SignaturePad("Received by").DrawAsync((300, 250), (400, 280));

        var point = await FirstPointAsync(surface);
        Assert.InRange(point[0], 297, 303);
        Assert.InRange(point[1], 247, 253);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FullScreen_ShouldDrawInADialogAsBigAsTheWindow_WhenPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/signature-pad/full-screen");
        var pad = page.Tb().SignaturePad("Sign for the parcel");
        var inline = (await page.Locator("[data-part=surface]").BoundingBoxAsync())!;
        var button = page.GetByRole(AriaRole.Button, new() { Name = "Full screen" });

        await button.ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Sign for the parcel" });
        await Expect(dialog).ToBeVisibleAsync();
        var surface = dialog.Locator("[data-part=surface]");
        var box = (await surface.BoundingBoxAsync())!;
        await pad.DrawAsync((50, 50), (300, 150));

        Assert.True(box.Width > inline.Width * 1.5, $"{box.Width} against {inline.Width}");
        Assert.InRange(box.Width / box.Height, 2.95, 3.05);
        var point = await FirstPointAsync(surface);
        Assert.InRange(point[0], 48, 52);
        Assert.InRange(point[1], 48, 52);
        await page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator("[data-part=surface] > svg:not([data-part=draft]) > path")).ToHaveCountAsync(1);
        await Expect(button).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FullScreen_ShouldOpenOnAButtonThatWorks_WhenSomethingIsDrawnAndWhenNothingIs(string browser)
    {
        var page = await OpenAsync(browser, "/examples/signature-pad/full-screen");
        var pad = page.Tb().SignaturePad("Sign for the parcel");
        var dialog = page.GetByRole(AriaRole.Dialog);
        var fullScreen = page.GetByRole(AriaRole.Button, new() { Name = "Full screen" });

        await fullScreen.ClickAsync();
        await Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Done" })).ToBeFocusedAsync();
        await pad.DrawAsync((50, 50), (300, 150));
        await page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await fullScreen.ClickAsync();

        await Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Undo" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task UndoAsync_ShouldUndoOnThePad_WhenTheFullScreenDialogHasClosed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/signature-pad/full-screen");
        var pad = page.Tb().SignaturePad("Sign for the parcel");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GetByRole(AriaRole.Button, new() { Name = "Full screen" }).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await pad.DrawAsync((50, 50), (300, 150));

        await page.GetByRole(AriaRole.Button, new() { Name = "Done" }).ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await pad.UndoAsync();

        Assert.False(await pad.IsSignedAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TypeName_ShouldSignFromTheKeyboard_WhenTheToggleIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/signature-pad");
        await page.Locator("[data-part=type-name]").FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("[data-part=type-name]")).ToHaveAttributeAsync("aria-pressed", "true");
        await page.GetByLabel("Your full name").FillAsync("Ada Lovelace");
        await page.Keyboard.PressAsync("Tab");

        await Expect(Output(page, "Signed")).ToHaveTextAsync("typed Ada Lovelace");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToPngAsync_ShouldMakeAPng_WhenSigned(string browser)
    {
        var page = await OpenAsync(browser, "/signature-pad");
        await page.Tb().SignaturePad("Signature").DrawAsync((50, 50), (150, 120));

        await page.GetByRole(AriaRole.Button, new() { Name = "Make image" }).ClickAsync();

        await Expect(Output(page, "Image")).ToHaveTextAsync("89504E47");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToPngAsync_ShouldReachTheServer_WhenThePngIsLargerThanAMessage(string browser)
    {
        var page = await OpenAsync(browser, "/blob-stream?mode=server");

        await page.GetByRole(AriaRole.Button, new() { Name = "Make image" }).ClickAsync();

        await Expect(Output(page, "Image")).ToHaveTextAsync("89504E47, over 32 KB");
    }
}
