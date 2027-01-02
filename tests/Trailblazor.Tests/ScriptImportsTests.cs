using System.Text.RegularExpressions;
using Trailblazor.Tests.Docs;

namespace Trailblazor.Tests;

public partial class ScriptImportsTests
{
    private static readonly Uri Initializer = new("https://app.test/_content/Trailblazor/Trailblazor.lib.module.js");

    [Fact]
    public void Initializer_ShouldImportEveryModuleThatAModuleImports_WhenCalled()
    {
        var scripts = Directory.GetFiles(Path.Combine(Repository.Root, "src", "Trailblazor", "wwwroot"), "*.js")
            .Select(file => new Uri($"https://app.test/_content/Trailblazor/{Path.GetFileName(file)}"));

        var loadedAtStartup = ImportsOf(Initializer).ToHashSet();
        var missing = scripts.SelectMany(script => ImportsOf(script).Where(import => !loadedAtStartup.Contains(import))
            .Select(import => $"{script} imports {import}"));

        Assert.Empty(missing);
    }

    // Components and apps reach the first two through services whose calls throw when a script can't be loaded, and a
    // blocking focus scope that goes before the third arrives would keep holding Tab.
    [Theory, InlineData("theme.js"), InlineData("browser.js"), InlineData("blocking-region.js")]
    public void Initializer_ShouldImportTheScript_WhenItMustNotArriveLate(string script) =>
        Assert.Contains(new Uri(Initializer, script), ImportsOf(Initializer));

    // Trimming a published app breaks an anonymous object that a script is given, and no warning says so.
    [Fact]
    public void Components_ShouldGiveScriptsNoAnonymousObjects_WhenAnAppMayBeTrimmed()
    {
        var source = Path.Combine(Repository.Root, "src", "Trailblazor");
        var makers = Directory.EnumerateFiles(source, "*.*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".cs" or ".razor")
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Contains("obj"))
            .Where(file => AnonymousObject().IsMatch(File.ReadAllText(file)))
            .Select(Path.GetFileName);

        Assert.Empty(makers);
    }

    [GeneratedRegex(@"\bnew\s*\{")]
    private static partial Regex AnonymousObject();

    // The loader tries a script again when it can't be loaded; a component that imported one itself would end the
    // circuit. The PDF viewer can't use the loader from its own package, so it has its own retry.
    [Fact]
    public void Components_ShouldImportScriptsThroughTheLoader_WhenTheyNeedOne()
    {
        var source = Path.Combine(Repository.Root, "src");
        var importers = Directory.EnumerateFiles(source, "*.*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".cs" or ".razor")
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Contains("obj"))
            .Where(file => File.ReadAllText(file).Contains("\"import\"", StringComparison.Ordinal))
            .Select(Path.GetFileName).Order(StringComparer.Ordinal);

        Assert.Equal(["JsModuleLoader.cs", "ViewerBackend.cs"], importers);
    }

    // The modules a script imports, as the browser resolves them against the script's served address.
    private static IEnumerable<Uri> ImportsOf(Uri script)
    {
        var parts = script.AbsolutePath.Split('/');
        var file = Path.Combine(Repository.Root, "src", parts[^2], "wwwroot", parts[^1]);
        return StaticImport().Matches(File.ReadAllText(file)).Select(match => new Uri(script, match.Groups[1].Value));
    }

    [GeneratedRegex("""^(?:import|export)\s+(?:[^'"]*?\s+from\s+)?['"]([^'"]+)['"]""", RegexOptions.Multiline)]
    private static partial Regex StaticImport();
}
