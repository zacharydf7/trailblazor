using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbTagInput</c>, found by its label or a locator.</summary>
public sealed class TbTagInputLocator(ILocator scope, ILocator input) : TbFieldLocator
{
    private protected override ILocator Control => Input;

    /// <summary>The input that tags are typed into.</summary>
    public ILocator Input => input.And(scope.Locator("input"));

    /// <summary>The tags, in order, for assertions such as
    /// <c>Expect(tags.Tags).ToHaveTextAsync(["Shade", "Water"])</c>.</summary>
    public ILocator Tags => Field.Locator("[data-part=tag]");

    /// <summary>The tags the field shows, in order.</summary>
    public async Task<IReadOnlyList<string>> TagsAsync()
    {
        await FoundAsync();
        return [.. (await Tags.Locator(".tb-chip__label").AllTextContentsAsync()).Select(text => text.Trim())];
    }

    private ILocator Field => Input.Locator("xpath=ancestor::*[@data-part='control'][1]");

    /// <summary>Once the field's keys work, types this text and presses Enter, which adds it as a tag, then waits until
    /// the app has added it or turned it down.</summary>
    public async Task AddAsync(string text)
    {
        await FoundAsync();
        // A prerendered field is replaced once the page is interactive, and would lose the text.
        await Assertions.Expect(Input).ToHaveAttributeAsync("data-ready", "");
        await Commit.WaitAsync(Input, async () =>
        {
            await Input.FillAsync(text);
            await Input.PressAsync("Enter");
            return !string.IsNullOrWhiteSpace(text);
        });
    }

    /// <summary>Removes this tag with its remove button and waits until the app has taken it out.</summary>
    public Task RemoveAsync(string tag) => OnceFoundAsync(() => Commit.WaitAsync(Input, async () =>
    {
        await Tags.Filter(new() { HasTextRegex = new Regex($@"^\s*{Regex.Escape(tag)}\s*$") })
            .Locator("[data-part=remove]").ClickAsync();
        return true;
    }));
}
