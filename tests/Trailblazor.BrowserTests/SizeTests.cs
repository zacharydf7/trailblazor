namespace Trailblazor.BrowserTests;

public class SizeTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // An example's sizes section names each control "<Size> <name>". The part measured is the first in each, with its
    // small, medium and large heights in comfortable density and then in compact.
    private static readonly (string Example, AriaRole Role, string Name, string Part, string[] Comfortable,
        string[] Compact)[] Parts =
    [
        ("tabs", AriaRole.Tablist, "tabs", "[role=tab]", ["32px", "40px", "48px"], ["26px", "32px", "40px"]),
        ("listbox", AriaRole.Listbox, "start time", "[role=option]", ["36px", "40px", "48px"], ["32px", "36px", "44px"]),
        ("toolbar", AriaRole.Toolbar, "map tools", "button", ["32px", "40px", "48px"], ["26px", "32px", "40px"]),
        ("menubar", AriaRole.Menubar, "planner", "[role=menuitem]", ["32px", "40px", "48px"],
            ["26px", "32px", "40px"]),
    ];

    private static readonly string[] Sizes = ["Small", "Medium", "Large"];

    public static TheoryData<string, string> PartsInEveryBrowser => new(
        from browser in AllBrowsers.Names from part in Parts select (browser, part.Example));

    [Theory, MemberData(nameof(PartsInEveryBrowser))]
    public async Task Size_ShouldStepThePartsHeightWithDensity_WhenSmallMediumOrLarge(string browser, string example)
    {
        var (_, role, name, selector, comfortable, compact) = Parts.Single(part => part.Example == example);
        var page = await OpenAsync(browser, $"/examples/{example}");
        var parts = Sizes.Select(size => page.GetByRole(role, new() { Name = $"{size} {name}", Exact = true })
            .Locator(selector).First).ToArray();

        await ExpectHeightsAsync(parts, comfortable);
        await page.EvaluateAsync("() => document.documentElement.dataset.tbDensity = 'compact'");
        await ExpectHeightsAsync(parts, compact);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Slider_ShouldScaleTheTrackButKeepA24PixelTarget_WhenSmallMediumOrLarge(string browser)
    {
        var page = await OpenAsync(browser, "/examples/slider");
        var sliders = Sizes
            .Select(size => page.GetByRole(AriaRole.Slider, new() { Name = $"{size} volume", Exact = true })).ToArray();
        var tracks = sliders.Select(slider => page.Locator(".tb-slider").Filter(new() { Has = slider })
            .Locator("[data-part=track]")).ToArray();

        await ExpectHeightsAsync(sliders, ["24px", "24px", "24px"]);
        await ExpectHeightsAsync(tracks, ["3px", "4px", "6px"]);
    }

    // A thumb is a pseudo-element with no box to measure, so the test colors it and the track and finds their middles
    // in a picture.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Slider_ShouldCenterItsThumbOnTheTrack_WhenSmallMediumOrLarge(string browser)
    {
        var example = await OpenAsync(browser, "/examples/slider");
        foreach (var size in Sizes)
        {
            await ExpectCenteredAsync(example, $"{size} volume", vertical: false);
        }

        await ExpectCenteredAsync(await OpenAsync(browser, "/vertical-slider"), "Murmur", vertical: true);

        static async Task ExpectCenteredAsync(IPage page, string name, bool vertical)
        {
            var control = page.Locator(".tb-slider__control").Filter(new()
            {
                Has = page.GetByRole(AriaRole.Slider, new() { Name = name, Exact = true }),
            });
            await control.EvaluateAsync("""
                control => {
                    control.style.setProperty('--tb-border-strong', '#0f0');
                    control.style.setProperty('--tb-color-surface', '#00f');
                }
                """);
            var picture = Convert.ToBase64String(await control.ScreenshotAsync());

            var middles = await page.EvaluateAsync<double[]>("""
                async ([picture, vertical]) => {
                    const bytes = Uint8Array.from(atob(picture), letter => letter.charCodeAt(0));
                    const image = await createImageBitmap(new Blob([bytes], { type: 'image/png' }));
                    const canvas = document.createElement('canvas');
                    [canvas.width, canvas.height] = [image.width, image.height];
                    const context = canvas.getContext('2d');
                    context.drawImage(image, 0, 0);
                    const { data } = context.getImageData(0, 0, image.width, image.height);
                    const middle = (shown, other) => {
                        const lines = [];
                        for (let at = 0; at < data.length; at += 4) {
                            if (data[at + shown] > 240 && data[at] < 20 && data[at + other] < 20) {
                                const pixel = at / 4;
                                lines.push(vertical ? pixel % image.width : Math.floor(pixel / image.width));
                            }
                        }
                        return (Math.min(...lines) + Math.max(...lines) + 1) / 2;
                    };
                    return [middle(1, 2), middle(2, 1)];
                }
                """, new object[] { picture, vertical });
            Assert.True(Math.Abs(middles[1] - middles[0]) < 0.75,
                $"{name}: the thumb's middle is at {middles[1]}, and the track's at {middles[0]}.");
        }
    }

    // A menu's items show only while it is open, so each menu is opened in turn. What is measured in each: an
    // item's height, its text, its icon, its check, its submenu's chevron and its description.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldStepItsItemsWithDensityAndKeepTheirPartsInLine_WhenItemSizeIsSet(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        string[] text = ["12px", "14px", "16px"], icon = ["16px", "16px", "20px"], detail = ["11px", "12px", "14px"];

        await ExpectItemsAsync(["28px", "32px", "40px"]);
        await page.EvaluateAsync("() => document.documentElement.dataset.tbDensity = 'compact'");
        await ExpectItemsAsync(["24px", "28px", "36px"]);

        async Task ExpectItemsAsync(string[] heights)
        {
            for (var at = 0; at < Sizes.Length; at++)
            {
                var trigger = page.GetByRole(AriaRole.Button, new() { Name = $"{Sizes[at]} items", Exact = true });
                await trigger.ClickAsync();
                var menu = page.GetByRole(AriaRole.Menu, new() { Name = $"{Sizes[at]} items", Exact = true });
                var first = menu.GetByRole(AriaRole.Menuitem, new() { Name = "Add a marker" });
                var check = menu.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "Contour lines" });

                await Expect(check).ToHaveCSSAsync("height", heights[at]);
                await Expect(first).ToHaveCSSAsync("font-size", text[at]);
                foreach (var drawn in new[] { first.Locator("[data-part=icon]"), check.Locator(".tb-icon"),
                    menu.Locator("[data-part=chevron]") })
                {
                    await Expect(drawn).ToHaveCSSAsync("width", icon[at]);
                    await Expect(drawn).ToHaveCSSAsync("height", icon[at]);
                }

                await Expect(menu.Locator("[data-part=description]")).ToHaveCSSAsync("font-size", detail[at]);
                await page.Keyboard.PressAsync("Escape");
                await Expect(menu).ToBeHiddenAsync();
            }
        }
    }

    private static async Task ExpectHeightsAsync(ILocator[] parts, string[] heights)
    {
        for (var i = 0; i < parts.Length; i++)
        {
            await Expect(parts[i]).ToHaveCSSAsync("height", heights[i]);
        }
    }
}
