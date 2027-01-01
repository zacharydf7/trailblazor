using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;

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
        // Sorted as strings, so lines 10 to 25 come first.
        Assert.Equal(["Mistakes.razor(10,27): error TB008", "Mistakes.razor(11,39): error TB009",
            "Mistakes.razor(12,22): error TB004", "Mistakes.razor(13,2): error TB004",
            "Mistakes.razor(14,14): error TB010", "Mistakes.razor(16,29): error TB013",
            "Mistakes.razor(17,11): error TB014", "Mistakes.razor(18,9): error TB015",
            "Mistakes.razor(19,11): error TB016", "Mistakes.razor(20,2): error TB017",
            "Mistakes.razor(21,2): error TB018", "Mistakes.razor(23,11): error TB020",
            "Mistakes.razor(24,19): error TB020", "Mistakes.razor(25,11): error TB021",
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
            // Loose copies of the assets, which an app would serve as its own files.
            Assert.DoesNotContain(entries, entry => entry.StartsWith("content", StringComparison.Ordinal));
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

    [Fact]
    public async Task Packages_ShouldEachCarryAReadmeTitledWithThePackage_WhenTheSolutionIsPacked()
    {
        var folder = Directory.CreateTempSubdirectory("trailblazor-readmes-");
        try
        {
            var output = await Dotnet.RunAsync("pack", Path.Combine(Dotnet.RepositoryRoot, "Trailblazor.slnx"),
                "--no-build", "--output", folder.FullName);

            Assert.False(output.Contains(": error ", StringComparison.Ordinal), output);
            var packed = Directory.GetFiles(folder.FullName, "*.nupkg").Select(ReadmeOf).ToList();
            Assert.Equal(Packages.Order(), packed.Select(package => package.Id).Order());
            Assert.All(packed, package => Assert.Equal(("README.md", $"# {package.Id}"),
                (package.Readme, package.Title)));
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        static (string Id, string? Readme, string Title) ReadmeOf(string path)
        {
            using var package = ZipFile.OpenRead(path);
            var nuspec = XDocument.Load(package.Entries.Single(entry => entry.FullName.EndsWith(".nuspec")).Open());
            var metadata = nuspec.Root!.Elements().Single(element => element.Name.LocalName == "metadata");
            string? Value(string name) => metadata.Elements().SingleOrDefault(element => element.Name.LocalName == name)
                ?.Value;
            using var readme = new StreamReader(package.GetEntry("README.md")?.Open() ?? Stream.Null);
            return (Value("id")!, Value("readme"), readme.ReadLine() ?? "");
        }
    }

    // In Development, an asset whose recorded time differs from its file's is taken for an edited one and sent in full.
    [Theory]
    [InlineData("Trailblazor")]
    [InlineData("Trailblazor.PdfViewer")]
    public async Task Package_ShouldRecordEachAssetsTimeAsItsZipEntryKeepsIt_WhenPacked(string project)
    {
        var folder = Directory.CreateTempSubdirectory("trailblazor-asset-times-");
        try
        {
            var path = Path.Combine(Dotnet.RepositoryRoot, "src", project, $"{project}.csproj");
            await Dotnet.RunAsync("pack", path, "--no-build", "--output", folder.FullName);

            using var package = ZipFile.OpenRead(Assert.Single(Directory.GetFiles(folder.FullName, "*.nupkg")));
            var props = XDocument.Load(package.GetEntry("build/Microsoft.AspNetCore.StaticWebAssets.props")!.Open());
            var assets = props.Descendants().Where(element => element.Name.LocalName == "StaticWebAsset").ToList();
            Assert.NotEmpty(assets);
            // NuGet writes a zip entry's UTC time with no zone and .NET reads it as local, so raw fields are compared.
            Assert.All(assets, asset =>
            {
                var entry = package.GetEntry(EntryOf(asset.Attribute("Include")!.Value))!;
                var recorded = DateTime.Parse(asset.Elements().Single(element => element.Name.LocalName ==
                    "LastWriteTime").Value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
                Assert.Equal((entry.FullName, recorded), (entry.FullName, entry.LastWriteTime.DateTime));
            });
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        static string EntryOf(string include) =>
            "staticwebassets/" + AssetPath().Match(include).Groups[1].Value.Replace('\\', '/');
    }

    private static readonly string[] Packages = ["Trailblazor", "Trailblazor.Icons.Generator",
        "Trailblazor.Icons.Material", "Trailblazor.Icons.Tabler", "Trailblazor.PdfViewer",
        "Trailblazor.PdfViewer.Server", "Trailblazor.PdfViewer.Testing", "Trailblazor.PdfViewer.Testing.Playwright",
        "Trailblazor.Templates", "Trailblazor.Testing", "Trailblazor.Testing.Playwright", "Trailblazor.Testing.Server"];

    [GeneratedRegex(@"staticwebassets\\(.+?)'\)\)$")]
    private static partial Regex AssetPath();

    [GeneratedRegex(@"Mistakes\.razor\(\d+,\d+\): \w+ TB\d+")]
    private static partial Regex Reported();
}
