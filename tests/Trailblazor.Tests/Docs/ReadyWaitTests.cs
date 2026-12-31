using System.Reflection;
using System.Text.RegularExpressions;
using Trailblazor.Docs.Examples;

namespace Trailblazor.Tests.Docs;

// A click or key sent before the page is interactive does nothing, so a tip or sample that acts with Playwright's own
// methods first shows a wait: one of page.Tb()'s, which wait by themselves, or data-ready by hand.
public partial class ReadyWaitTests
{
    private const string Acts = "(Click|DblClick|Tap|Press|PressSequentially|Type|Fill|Clear|Check|Uncheck|SetChecked"
        + "|Focus|Hover|DragTo|SelectOption|SetInputFiles|Down|Wheel)Async";

    // On a locator found in the same statement, on one a variable holds, or on the page's keyboard or mouse.
    [GeneratedRegex(@"\b(GetBy\w+|Locator|Keyboard|Mouse|Touchscreen)\b[^;]*?\." + Acts + @"\("
        + @"|\bvar (?<held>\w+) = page\.(GetBy|Locator).*?\b\k<held>\." + Acts + @"\(", RegexOptions.Singleline)]
    private static partial Regex Act { get; }

    [GeneratedRegex(@"page\.Tb\(\)(?!\.Announcements)|data-ready")]
    private static partial Regex Wait { get; }

    private static bool ActsTooSoon(string text) =>
        Act.Match(text) is { Success: true } act && !Wait.IsMatch(text[..(act.Index + act.Length)]);

    public static TheoryData<string> Examples => new(ExampleCatalog.All.Select(example => example.Name));

    public static TheoryData<string, string> Samples => new(
        from page in typeof(Trailblazor.Docs.Pages.Guides.Testing).Assembly.GetTypes()
        from sample in page.GetFields(BindingFlags.NonPublic | BindingFlags.Static)
        where sample.IsLiteral && sample.FieldType == typeof(string)
            && Act.IsMatch((string)sample.GetRawConstantValue()!)
        select (page.Name, sample.Name));

    [Theory, MemberData(nameof(Examples))]
    public void TestingSection_ShouldShowAWaitBeforeItActs_WhenItUsesPlaywrightsOwnMethods(string name)
    {
        var example = ExampleCatalog.Find(name)!;

        Assert.DoesNotContain([.. example.TestingTips, example.Target?.Steps ?? ""], ActsTooSoon);
    }

    [Theory, MemberData(nameof(Samples))]
    public void GuideSample_ShouldShowAWaitBeforeItActs_WhenItUsesPlaywrightsOwnMethods(string page, string sample)
    {
        var type = typeof(Trailblazor.Docs.Pages.Guides.Testing).Assembly.GetTypes().Single(type => type.Name == page);
        var text = type.GetField(sample, BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue();

        Assert.False(ActsTooSoon((string)text!), (string)text!);
    }

    [Theory]
    [InlineData("await page.GetByLabel(\"Name\").FillAsync(\"Ada\");", true)]
    [InlineData("await Expect(row).ToBeVisibleAsync(); await page.Keyboard.PressAsync(\"Enter\");", true)]
    [InlineData("var name = page.GetByLabel(\"Name\"); await name.FillAsync(\"Ada\");", true)]
    [InlineData("await page.Tb().InteractiveAsync(); await page.GetByLabel(\"Name\").FillAsync(\"Ada\");", false)]
    [InlineData("var name = page.GetByLabel(\"Name\"); await page.Tb().ReadyAsync(name); "
        + "await name.FillAsync(\"Ada\");", false)]
    [InlineData("await page.Tb().Button(\"Save\").ClickAsync();", false)]
    public void ActsTooSoon_ShouldTellAnActFromAHelper_WhenGivenASample(string text, bool expected) =>
        Assert.Equal(expected, ActsTooSoon(text));
}
