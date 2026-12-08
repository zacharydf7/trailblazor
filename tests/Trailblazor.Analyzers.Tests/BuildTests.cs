using System.IO.Compression;
using System.Text.RegularExpressions;

namespace Trailblazor.Analyzers.Tests;

public partial class BuildTests
{
    [Fact]
    public async Task RazorBuild_ShouldReportEachRuleOnItsMarkupLine_WhenAPageMakesTheMistakes()
    {
        var fixture = Path.Combine(Dotnet.RepositoryRoot, "tests", "Trailblazor.Analyzers.Tests", "Fixture",
            "Fixture.csproj");

        // Only the fixture is compiled; the library and analyzer it references are already built.
        var output = await Dotnet.RunAsync("build", fixture, "-p:BuildProjectReferences=false");

        var reported = Reported().Matches(output).Select(match => match.Value).Distinct().Order();
        // Sorted as strings, so lines 10 to 24 come first.
        Assert.Equal(["Mistakes.razor(10,27): error TB008", "Mistakes.razor(11,39): error TB009",
            "Mistakes.razor(12,22): error TB004", "Mistakes.razor(13,2): error TB004",
            "Mistakes.razor(14,14): error TB010", "Mistakes.razor(16,29): error TB013",
            "Mistakes.razor(17,11): error TB014", "Mistakes.razor(18,9): error TB015",
            "Mistakes.razor(19,11): error TB016", "Mistakes.razor(20,2): error TB017",
            "Mistakes.razor(21,2): error TB018", "Mistakes.razor(23,11): error TB020",
            "Mistakes.razor(24,19): error TB020",
            "Mistakes.razor(3,30): error TB001", "Mistakes.razor(4,20): error TB004",
            "Mistakes.razor(5,27): error TB003", "Mistakes.razor(6,11): error TB002",
            "Mistakes.razor(7,22): error TB005", "Mistakes.razor(8,17): error TB006",
            "Mistakes.razor(9,56): error TB007"], reported);
    }

    [Theory]
    [InlineData(true, "-p:RunAnalyzersDuringBuild=false")]
    [InlineData(true, "-p:RunAnalyzers=false")]
    [InlineData(false, "-p:RunAnalyzersDuringBuild=false", "-p:RunAnalyzers=true")]
    [InlineData(false, "-p:RunAnalyzers=false", "-p:TrailblazorWarnAboutAnalyzersOff=false")]
    public async Task RazorBuild_ShouldWarnThatTheAnalyzerIsOff_WhenAnalyzersAreOff(bool warns, params string[] settings)
    {
        var project = Path.Combine(Dotnet.RepositoryRoot, "tests", "Trailblazor.Analyzers.Tests", "AnalyzersOff",
            "AnalyzersOff.csproj");

        var output = await Dotnet.RunAsync(["build", project, "-p:BuildProjectReferences=false", .. settings]);

        Assert.Contains("Build succeeded", output, StringComparison.Ordinal);
        Assert.Equal(warns, output.Contains("AnalyzersOff.csproj : warning TB100", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Package_ShouldCarryTheAnalyzer_WhenTrailblazorIsPacked()
    {
        var folder = Directory.CreateTempSubdirectory("trailblazor-pack-");
        try
        {
            var library = Path.Combine(Dotnet.RepositoryRoot, "src", "Trailblazor", "Trailblazor.csproj");
            await Dotnet.RunAsync("pack", library, "--no-build", "--output", folder.FullName);

            using var package = ZipFile.OpenRead(Assert.Single(Directory.GetFiles(folder.FullName, "*.nupkg")));
            var entries = package.Entries.Select(entry => entry.FullName).ToList();
            Assert.Contains("analyzers/dotnet/cs/Trailblazor.Analyzers.dll", entries);
            Assert.Contains("buildTransitive/Trailblazor.targets", entries);
            Assert.Contains("staticwebassets/tokens/tokens.json", entries);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Package_ShouldBeAToolThatWritesAnIconClass_WhenTheGeneratorIsPacked()
    {
        var folder = Directory.CreateTempSubdirectory("trailblazor-icons-tool-");
        try
        {
            var generator = Path.Combine(Dotnet.RepositoryRoot, "tools", "Trailblazor.Icons.Generator",
                "Trailblazor.Icons.Generator.csproj");
            await Dotnet.RunAsync("pack", generator, "--no-build", "--output", folder.FullName);
            var package = Path.Combine(folder.FullName, "package");
            ZipFile.ExtractToDirectory(Assert.Single(Directory.GetFiles(folder.FullName, "*.nupkg")), package);
            var tool = Path.Combine(package, "tools", "net10.0", "any");
            Assert.Contains("<Command Name=\"trailblazor-icons\" EntryPoint=\"Trailblazor.Icons.Generator.dll\"",
                File.ReadAllText(Path.Combine(tool, "DotnetToolSettings.xml")), StringComparison.Ordinal);

            var icons = Directory.CreateDirectory(Path.Combine(folder.FullName, "icons")).FullName;
            File.WriteAllText(Path.Combine(icons, "arrow-right.svg"), "<svg><path d=\"M5 12h14\"/></svg>");
            var output = Path.Combine(folder.FullName, "AppIcons.cs");
            await Dotnet.ExecAsync(Path.Combine(tool, "Trailblazor.Icons.Generator.dll"), "svg", icons, output,
                "--class", "AppIcons", "--namespace", "App");

            Assert.Contains("    public static Icon ArrowRight => new(\"<path d=\\\"M5 12h14\\\" />\", \"0 0 24 24\");",
                File.ReadAllText(output), StringComparison.Ordinal);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [GeneratedRegex(@"Mistakes\.razor\(\d+,\d+\): \w+ TB\d+")]
    private static partial Regex Reported();
}
