namespace Trailblazor.BrowserTests;

public class FieldSizeTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static readonly string[] Sizes = ["Small", "Medium", "Large"];

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Box_ShouldKeepATextFieldsHeight_WhenItHoldsNoChipsOrOneRow(string browser)
    {
        foreach (var density in new[] { "comfortable", "compact" })
        {
            var page = await OpenAsync(browser, $"/field-sizes?density={density}");
            foreach (var size in Sizes)
            {
                var expected = await HeightAsync(page, $"Text {size}");
                foreach (var field in new[] { "No tags", "One tag", "No chips", "One chip", "Select", "Tree" })
                {
                    Assert.Equal((density, field, size, expected),
                        (density, field, size, await HeightAsync(page, $"{field} {size}")));
                }
            }
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task HelperText_ShouldMatchATextFields_WhenTheFieldHasARootOfItsOwn(string browser)
    {
        var page = await OpenAsync(browser, "/field-sizes");
        var expected = await TextStyleAsync(page, "Text Medium");

        foreach (var field in new[] { "Rating", "Slider", "Recurrence", "Transfer list", "Signature" })
        {
            Assert.Equal((field, expected), (field, await TextStyleAsync(page, field)));
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Slider_ShouldSizeItsHelperTextAsItsLabel_WhenSmallOrLargeWithInfo(string browser)
    {
        var page = await OpenAsync(browser, "/field-sizes");

        foreach (var (size, expected) in new[] { ("small", "12px"), ("large", "16px") })
        {
            var sizes = await page.Locator($".tb-slider--{size} :is([data-part=label], [data-part=helper])")
                .EvaluateAllAsync<string[]>("parts => parts.map(part => getComputedStyle(part).fontSize)");
            Assert.Equal([expected, expected], sizes);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TreeSelect_ShouldLookLikeASelect_WhenTheyHaveTheSameSize(string browser)
    {
        var page = await OpenAsync(browser, "/field-sizes");

        foreach (var size in Sizes)
        {
            var (select, tree) = (await LookAsync(page, $"Select {size}"), await LookAsync(page, $"Tree {size}"));
            Assert.Equal((size, select.Font, select.Chevron), (size, tree.Font, tree.Chevron));
            Assert.Equal(select.Start, tree.Start, tolerance: 0.5);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popup_ShouldOpenUnderTheFieldsBoxLevelWithItsStart_WhenOpened(string browser)
    {
        foreach (var direction in new[] { "ltr", "rtl" })
        {
            var page = await OpenAsync(browser, $"/field-sizes?dir={direction}");
            foreach (var field in new[] { "Select Medium", "Tree Medium", "Trees", "Day", "Moment" })
            {
                var control = Control(page, field);
                await control.ScrollIntoViewIfNeededAsync();
                await control.Locator("[role=combobox], [data-part=trigger]").First.ClickAsync();
                var popup = page.Locator("[popover]:popover-open");
                await Expect(popup).ToHaveCountAsync(1);
                // The script places the popup in the frame after it opens.
                await popup.EvaluateAsync("() => new Promise(next => requestAnimationFrame(() => requestAnimationFrame(next)))");

                var (box, panel) = ((await control.BoundingBoxAsync())!, (await popup.BoundingBoxAsync())!);
                var gap = panel.Y > box.Y ? panel.Y - (box.Y + box.Height) : box.Y - (panel.Y + panel.Height);
                Assert.True(Math.Abs(gap - 4) < 1, $"{field}, {direction}: {gap}px from its box");
                Assert.Equal(direction == "ltr" ? box.X : box.X + box.Width,
                    direction == "ltr" ? panel.X : panel.X + panel.Width, tolerance: 1f);
                await page.Keyboard.PressAsync("Escape");
                await Expect(popup).ToHaveCountAsync(0);
            }
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TextArea_ShouldReachItsBoxsEndWithItsTextStillInset_WhenNothingIsAfterIt(string browser)
    {
        foreach (var direction in new[] { "ltr", "rtl" })
        {
            var page = await OpenAsync(browser, $"/field-sizes?dir={direction}");
            foreach (var (size, inset) in new[] { ("Small", 8), ("Medium", 12), ("Large", 16) })
            {
                // From the text area's end to the box's, and the end padding the text area holds instead of the box.
                var ends = await Control(page, $"Area {size}").EvaluateAsync<double[]>("""
                    box => {
                        const area = box.querySelector('textarea');
                        const [outer, inner] = [box, area].map(element => element.getBoundingClientRect());
                        const apart = getComputedStyle(box).direction === 'rtl' ? inner.left - outer.left
                            : outer.right - inner.right;
                        return [apart, parseFloat(getComputedStyle(area).paddingInlineEnd)];
                    }
                    """);

                // The box's border is all that is left between them.
                Assert.True(Math.Abs(ends[0] - 1) < 0.5, $"{size}, {direction}: {ends[0]}px from the box's end");
                Assert.Equal(inset, ends[1]);
            }
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RadioDot_ShouldBeWholePixelsFromEachSideOfItsCircle_WhenAnySize(string browser)
    {
        var page = await OpenAsync(browser, "/field-sizes");

        foreach (var size in Sizes)
        {
            var side = await page.GetByRole(AriaRole.Radiogroup, new() { Name = $"Radios {size}" }).GetByRole(AriaRole.Radio)
                .EvaluateAsync<double>(
                    "radio => (radio.clientWidth - parseFloat(getComputedStyle(radio, '::before').width)) / 2");
            Assert.True(side > 0 && side == Math.Floor(side), $"{size}: {side}px on each side");
        }
    }

    // The root's own label part, since a nested field, such as a transfer list's search, has a label too.
    private static ILocator Field(IPage page, string label) => page.Locator(":has(> [data-part=label])")
        .Filter(new() { Has = page.Locator("[data-part=label]").GetByText(label, new() { Exact = true }) }).Last;

    private static ILocator Control(IPage page, string label) => Field(page, label).Locator("> [data-part=control]");

    private static async Task<float> HeightAsync(IPage page, string label) =>
        (await Control(page, label).BoundingBoxAsync())!.Height;

    private static async Task<string> TextStyleAsync(IPage page, string label) => await Field(page, label)
        .EvaluateAsync<string>("""
            field => ['label', 'helper'].map(part => {
                const { fontSize, fontWeight } = getComputedStyle(field.querySelector(`:scope > [data-part=${part}]`));
                return `${part} ${fontSize} ${fontWeight}`;
            }).join(', ')
            """);

    private static Task<Look> LookAsync(IPage page, string label) => Control(page, label).EvaluateAsync<Look>("""
        control => {
            const value = control.querySelector('.tb-select__value');
            const chevron = [...control.querySelectorAll('.tb-icon')].at(-1);
            const { fontSize, lineHeight } = getComputedStyle(value);
            return { font: `${fontSize} ${lineHeight}`, chevron: getComputedStyle(chevron).color,
                start: value.getBoundingClientRect().left - control.getBoundingClientRect().left };
        }
        """);

    private sealed class Look
    {
        public string Font { get; set; } = "";
        public string Chevron { get; set; } = "";
        public double Start { get; set; }
    }
}
