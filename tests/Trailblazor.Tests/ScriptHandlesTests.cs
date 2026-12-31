using System.Text.RegularExpressions;
using Trailblazor.Tests.Docs;

namespace Trailblazor.Tests;

public partial class ScriptHandlesTests
{
    // The folder picker's handle has nothing to stop, and a new circuit's interaction timing replaces the old one's.
    private const string FolderPicker = "pickFolder";
    private const string InteractionTiming = "interaction-timing.js";

    // A circuit that is gone can't dispose of what its components got from a script, so handles.js must know of it.
    [Fact]
    public void Scripts_ShouldKeepEveryHandleTheyGiveDotNet_WhenCalled()
    {
        var source = Path.Combine(Repository.Root, "src", "Trailblazor");
        var names = Directory.GetFiles(source, "*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".cs" or ".razor")
            .SelectMany(file => HandleCall().Matches(File.ReadAllText(file)))
            .Select(match => match.Groups[1].Value).Except(["import", FolderPicker]).ToList();
        var functions = Directory.GetFiles(Path.Combine(source, "wwwroot"), "*.js")
            .Where(file => Path.GetFileName(file) != InteractionTiming)
            .SelectMany(file => ExportedFunction().Matches(File.ReadAllText(file).ReplaceLineEndings("\n")))
            .ToLookup(match => match.Groups[1].Value, match => match.Value);

        Assert.Contains("openDialog", names);
        Assert.All(names, name =>
        {
            Assert.NotEmpty(functions[name]);
            Assert.All(functions[name], function => Assert.Matches(@"\bkeep(Page)?Handle\(", function));
        });
    }

    // A call that takes a handle from a script, on its own or in the tabs' answer, and the browser service's own method
    // for one.
    [GeneratedRegex("""(?:InvokeAsync<(?:IJSObjectReference|TabsAttachment)\??>|\bObserveAsync)\(\s*"(\w+)""")]
    private static partial Regex HandleCall();

    [GeneratedRegex(@"^export (?:async )?function (\w+)\(.*?^\}", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex ExportedFunction();
}
