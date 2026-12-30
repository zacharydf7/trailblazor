using System.Text.RegularExpressions;
using Trailblazor.Docs.Examples;
using Trailblazor.Tests.Docs;

namespace Trailblazor.Tests.Contract;

// Every trailblazor.action, trailblazor.input and trailblazor.outcome the components report is one the telemetry guide
// lists, and the guide lists none they don't report. The sources are read for the literals handed to the telemetry
// helpers, to a method of the component's folder that takes an action or an outcome, to an action, input or outcome
// tag, and to a local or constant that holds one.
public partial class TelemetryVocabularyTests
{
    // Methods that take an action that isn't a telemetry action, and why.
    private static readonly Dictionary<string, string> NotTelemetry = new()
    {
        ["ZoomAsync"] = "a chart's zoom steps, such as in and back, which it counts as zoom",
        ["OnZoom"] = "a chart's zoom steps as its script reports them",
        ["CallFailed"] = "the log's warning for a failed call, which names an unnamed control (unnamed)",
    };

    // Outcomes not in the past tense, and why.
    private static readonly Dictionary<string, string> PresentOutcomes = new()
    {
        ["valid"] = "a form submit's outcome is named as OnValidSubmit is",
        ["invalid"] = "a form submit's outcome is named as OnInvalidSubmit is",
    };

    internal static readonly string Source = Path.Combine(Repository.Root, "src");

    // The core and side packages; the testing packages read the values rather than report them.
    private static readonly IEnumerable<string> Packages = Directory.EnumerateDirectories(Source)
        .Where(folder => Directory.EnumerateFiles(folder, "*.csproj").Any()
            && !Path.GetFileName(folder).Contains(".Testing", StringComparison.Ordinal));

    [Fact]
    public void Sources_ShouldReportOnlyTheDocumentedValues_WhenScanned()
    {
        var documented = Documented().Select(value => value.Value).ToHashSet();

        var reported = Reported.Value;

        Assert.Empty(reported.Where(value => !documented.Contains(value.Key))
            .Select(value => $"{value.Key} ({string.Join(", ", value.Value)})").Order());
        Assert.Empty(documented.Where(value => !reported.ContainsKey(value)).Order());
    }

    [Fact]
    public void Vocabulary_ShouldListEachValueOnceInSnakeCase_WhenRead()
    {
        var all = Documented().ToList();

        Assert.Equal(all.Count, all.Select(value => value.Value).Distinct().Count());
        Assert.All(all, value => Assert.Matches("^[a-z]+(_[a-z]+)*$", value.Value));
        // An action is in the present tense. An outcome holds a past participle, such as closed in closed_by_escape or
        // taken in action_taken, apart from the outcomes listed.
        Assert.DoesNotContain(TelemetryCatalog.Actions, value => value.Value.EndsWith("ed", StringComparison.Ordinal));
        var outcomes = TelemetryCatalog.Outcomes.Select(value => value.Value).ToList();
        Assert.DoesNotContain(outcomes, value => !PresentOutcomes.ContainsKey(value)
            && !value.Split('_').Any(word => word.EndsWith("ed", StringComparison.Ordinal)
                || word.EndsWith("en", StringComparison.Ordinal)));
        Assert.All(PresentOutcomes.Keys, value => Assert.Contains(value, outcomes));
    }

    [Fact]
    public void Scan_ShouldFindTheValuesHandedToTheHelpers_WhenGivenAComponentsCode()
    {
        var found = new Dictionary<string, SortedSet<string>>();

        Scan("""
            Telemetry.Used(TelemetryName, open ? "expand" : "collapse");
            reporter.Telemetry.StartCall(Name, "load");
            ChangedAsync("add_group");
            Telemetry.Used(TelemetryName, $"not {counted}");
            Modules.InvokeAsync("ignored");
            """, "A.cs", ["ChangedAsync"], found);

        Assert.Equal(["add_group", "collapse", "expand", "load"], found.Keys.Order());
    }

    private static IEnumerable<TelemetryValue> Documented() =>
        TelemetryCatalog.Actions.Concat(TelemetryCatalog.Inputs).Concat(TelemetryCatalog.Outcomes);

    // Each value, with the files that report it, by their paths under src.
    internal static readonly Lazy<Dictionary<string, SortedSet<string>>> Reported = new(ReportedValues);

    private static Dictionary<string, SortedSet<string>> ReportedValues()
    {
        var found = new Dictionary<string, SortedSet<string>>();
        var separator = Path.DirectorySeparatorChar;
        foreach (var folder in Packages.SelectMany(package =>
                Directory.EnumerateDirectories(package, "*", SearchOption.AllDirectories).Prepend(package))
            .Where(folder => !folder.Contains($"{separator}obj", StringComparison.Ordinal)
                && !folder.Contains($"{separator}bin", StringComparison.Ordinal)))
        {
            var files = Directory.EnumerateFiles(folder, "*.cs").Concat(Directory.EnumerateFiles(folder, "*.razor"))
                .ToDictionary(file => file, File.ReadAllText);
            var forwarders = files.Values.SelectMany(text => Forwarder().Matches(text))
                .Select(match => match.Groups["name"].Value).Where(name => !NotTelemetry.ContainsKey(name))
                .ToHashSet();
            foreach (var (file, text) in files)
            {
                Scan(text, Path.GetRelativePath(Source, file), forwarders, found);
            }
        }

        return found;
    }

    private static void Scan(string text, string file, HashSet<string> forwarders,
        Dictionary<string, SortedSet<string>> found)
    {
        void AddLiterals(string code)
        {
            foreach (var value in Literals(code))
            {
                if (!found.TryGetValue(value, out var files))
                {
                    found[value] = files = [];
                }

                files.Add(file);
            }
        }

        foreach (Match call in Call().Matches(text))
        {
            if (call.Groups["receiver"].Success || forwarders.Contains(call.Groups["name"].Value))
            {
                AddLiterals(Arguments(text, call.Index + call.Length));
            }
        }

        foreach (Match declaration in Forwarder().Matches(text))
        {
            AddLiterals(declaration.Groups["parameters"].Value);
        }

        foreach (Match held in Held().Matches(text))
        {
            AddLiterals(held.Groups["value"].Value);
        }
    }

    // The plain string literals in some code, leaving out interpolated and verbatim ones.
    private static IEnumerable<string> Literals(string code)
    {
        for (var at = 0; at < code.Length; at++)
        {
            if (code[at] != '"')
            {
                continue;
            }

            var end = at + 1;
            while (end < code.Length && (code[end] != '"' || code[end - 1] == '\\'))
            {
                end++;
            }

            if (at == 0 || code[at - 1] is not ('$' or '@'))
            {
                yield return code[(at + 1)..Math.Min(end, code.Length)];
            }

            at = end;
        }
    }

    // The text between a call's parentheses, from just after the opening one.
    private static string Arguments(string text, int start)
    {
        var depth = 1;
        var inString = false;
        for (var at = start; at < text.Length; at++)
        {
            var c = text[at];
            if (inString)
            {
                inString = c != '"' || text[at - 1] == '\\';
            }
            else if (c == '"')
            {
                inString = true;
            }
            else if (c == '(')
            {
                depth++;
            }
            else if (c == ')' && --depth == 0)
            {
                return text[start..at];
            }
        }

        return text[start..];
    }

    // A call to a telemetry helper, through a receiver such as Telemetry, telemetry or a TelemetryCall named call, or
    // to any other method by name.
    [GeneratedRegex(@"(?<receiver>\b(?:\w+\.)*(?:[Tt]elemetry|call)\??\.)?\b(?<name>[A-Z]\w*)\(")]
    private static partial Regex Call();

    // A method that takes an action or an outcome, which its callers hand on to the telemetry helpers.
    [GeneratedRegex(@"\b(?<name>[A-Z]\w*)(?:<\w+>)?\((?<parameters>[^()]*\bstring\??\s+(?:action|outcome)\b[^()]*)\)")]
    private static partial Regex Forwarder();

    // A local or constant that holds an action or an outcome, or a tag given one.
    [GeneratedRegex(@"(?:\b(?:var|string\??)\s+(?:action|outcome)\s*=|\bprivate\s+const\s+string\s+\w+Action\s*=" +
        @"|\((?:Action|Input|Outcome)Tag,)(?<value>[^;]*)")]
    private static partial Regex Held();
}
