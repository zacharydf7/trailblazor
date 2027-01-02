using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Docs.Examples;

namespace Trailblazor.Tests.Docs;

public class ConformanceReportTests : DocsTest
{
    // WCAG 2.2's Level A and AA criteria. 4.1.1 is obsolete in it, and the numbers missing between these are Level AAA.
    private static readonly string[] LevelA =
    [
        "1.1.1 Non-text Content", "1.2.1 Audio-only and Video-only (Prerecorded)", "1.2.2 Captions (Prerecorded)",
        "1.2.3 Audio Description or Media Alternative (Prerecorded)", "1.3.1 Info and Relationships",
        "1.3.2 Meaningful Sequence", "1.3.3 Sensory Characteristics", "1.4.1 Use of Color", "1.4.2 Audio Control",
        "2.1.1 Keyboard", "2.1.2 No Keyboard Trap", "2.1.4 Character Key Shortcuts", "2.2.1 Timing Adjustable",
        "2.2.2 Pause, Stop, Hide", "2.3.1 Three Flashes or Below Threshold", "2.4.1 Bypass Blocks", "2.4.2 Page Titled",
        "2.4.3 Focus Order", "2.4.4 Link Purpose (In Context)", "2.5.1 Pointer Gestures", "2.5.2 Pointer Cancellation",
        "2.5.3 Label in Name", "2.5.4 Motion Actuation", "3.1.1 Language of Page", "3.2.1 On Focus", "3.2.2 On Input",
        "3.2.6 Consistent Help", "3.3.1 Error Identification", "3.3.2 Labels or Instructions", "3.3.7 Redundant Entry",
        "4.1.2 Name, Role, Value",
    ];

    private static readonly string[] LevelAA =
    [
        "1.2.4 Captions (Live)", "1.2.5 Audio Description (Prerecorded)", "1.3.4 Orientation",
        "1.3.5 Identify Input Purpose", "1.4.3 Contrast (Minimum)", "1.4.4 Resize Text", "1.4.5 Images of Text",
        "1.4.10 Reflow", "1.4.11 Non-text Contrast", "1.4.12 Text Spacing", "1.4.13 Content on Hover or Focus",
        "2.4.5 Multiple Ways", "2.4.6 Headings and Labels", "2.4.7 Focus Visible",
        "2.4.11 Focus Not Obscured (Minimum)", "2.5.7 Dragging Movements", "2.5.8 Target Size (Minimum)",
        "3.1.2 Language of Parts", "3.2.3 Consistent Navigation", "3.2.4 Consistent Identification",
        "3.3.3 Error Suggestion", "3.3.4 Error Prevention (Legal, Financial, Data)",
        "3.3.8 Accessible Authentication (Minimum)", "4.1.3 Status Messages",
    ];

    [Fact]
    public void ConformanceReport_ShouldShowEveryCriterionOfEachLevel_WhenOpened()
    {
        var cut = PageAt("guides/conformance");

        Assert.Equal(LevelA, Criteria(cut, "Level A criteria"));
        Assert.Equal(LevelAA, Criteria(cut, "Level AA criteria"));
    }

    [Fact]
    public void ConformanceReport_ShouldShowTheResultItsChecksAndTheMissingScreenReader_WhenOpened()
    {
        var cut = PageAt("guides/conformance");

        var rows = cut.FindAll("tbody tr");
        var name = rows.Single(row => row.Children[0].TextContent.Trim() == "4.1.2 Name, Role, Value");
        Assert.Equal(["Supports", "Axe, Tests, Screen reader: not yet"], Texts(name.Children).Skip(1).Take(2));
        Assert.Equal("wcag-4-1-2", name.Id);
        Assert.Equal("https://www.w3.org/TR/WCAG22/#name-role-value", name.QuerySelector("th a")!.GetAttribute("href"));
        var motion = rows.Single(row => row.Children[0].TextContent.Trim() == "2.5.4 Motion Actuation");
        Assert.Equal(["Not applicable", "n/a"], Texts(motion.Children).Skip(1).Take(2));
    }

    [Fact]
    public void Catalog_ShouldSayWhatEachResultRestsOnAndKeepRemarksShort_WhenBuilt()
    {
        Assert.All(ConformanceCatalog.All, result =>
        {
            Assert.Equal(result.Conformance == Conformance.NotApplicable, result.Checks.Count == 0);
            Assert.InRange(Regex.Count(result.Remarks, @"\S+"), 1, 80);
        });
    }

    private static IEnumerable<string> Criteria(IRenderedComponent<IComponent> cut, string table) =>
        Texts(cut.FindAll($"[aria-label='{table}'] tbody th"));
}
