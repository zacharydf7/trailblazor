using System.Text.RegularExpressions;
using Trailblazor.Tests.Docs;

namespace Trailblazor.Tests.Contract;

// token-names.js tells the browser which --tb- names are Trailblazor's, so it can name an app's misspelled one (#1063).
public partial class TokenNamesTests
{
    private static readonly string[] Kinds = [".css", ".razor", ".cs", ".js", ".ts"];

    private static readonly string List =
        Path.Combine(Repository.Root, "src", "Trailblazor", "wwwroot", "token-names.js");

    [Fact]
    public void TokenNames_ShouldBeEveryNameThePackagesUse_WhenRead()
    {
        var listed = Name().Matches(File.ReadAllText(List)).Select(match => match.Value).ToHashSet();
        var used = Sources().SelectMany(File.ReadLines)
            // Comments name tokens as examples, misspelled ones too, so only code counts.
            .Where(line => !line.TrimStart().StartsWith("//") && !line.TrimStart().StartsWith('*')
                && !line.TrimStart().StartsWith("/*") && !line.TrimStart().StartsWith("@*"))
            // A name built in code, such as --tb-space- with a step after it, is listed whole where the CSS sets it.
            .SelectMany(line => Name().Matches(line)).Select(match => match.Value).Where(name => !name.EndsWith('-'))
            .ToHashSet();

        Assert.Empty(used.Except(listed).Select(name => $"missing {name}")
            .Concat(listed.Except(used).Select(name => $"unused {name}")).Order());
    }

    private static IEnumerable<string> Sources() =>
        Directory.EnumerateFiles(Path.Combine(Repository.Root, "src"), "*.*", SearchOption.AllDirectories)
            .Where(file => Kinds.Contains(Path.GetExtension(file)) && file != List
                && !Path.GetRelativePath(Repository.Root, file).Split(Path.DirectorySeparatorChar)
                    .Any(part => part is "bin" or "obj" or "node_modules" or "test"));

    [GeneratedRegex("--tb-[a-z0-9-]+")]
    private static partial Regex Name();
}
