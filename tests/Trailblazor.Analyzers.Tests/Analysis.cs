using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Trailblazor.Analyzers.Tests;

// Compiles a page's render code, written the way Razor generates it from markup, and runs the analyzer on it.
internal static class Analysis
{
    internal static readonly MetadataReference[] References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    // knownAttributes is the trailblazor_known_attributes setting an app gives in .editorconfig, and trims says
    // whether the project's trim analysis is on.
    public static async Task<ImmutableArray<Diagnostic>> RunAsync(string render, string members = "",
        string attributes = "", string? knownAttributes = null, bool trims = false)
    {
        var source = $$"""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Components;
            using Microsoft.AspNetCore.Components.Rendering;
            using Microsoft.AspNetCore.Components.Web;
            using Trailblazor;

            {{attributes}}
            public class Page : ComponentBase
            {
                protected override void BuildRenderTree(RenderTreeBuilder __builder)
                {
            {{render}}
                }

            {{members}}
            }
            """;
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: NullableContextOptions.Enable);
        var tree = CSharpSyntaxTree.ParseText(source, path: "Page.razor.g.cs");
        var compilation = CSharpCompilation.Create("Page", [tree], References, options);
        Assert.Empty(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        var settings = new AnalyzerOptions([], new Settings(knownAttributes, trims));
        return await compilation.WithAnalyzers([new ComponentAnalyzer()], settings)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }

    public static async Task<IEnumerable<string>> IdsAsync(string render, string members = "",
        string attributes = "", bool trims = false) =>
        (await RunAsync(render, members, attributes, trims: trims)).Select(diagnostic => diagnostic.Id);

    // The page's code is set up the way an .editorconfig section for every file would set it.
    private sealed class Settings(string? knownAttributes, bool trims) : AnalyzerConfigOptionsProvider
    {
        private readonly Values _values = new(knownAttributes);

        public override AnalyzerConfigOptions GlobalOptions { get; } = new Values(null, trims);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _values;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _values;
    }

    private sealed class Values(string? knownAttributes, bool trims = false) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
        {
            value = key switch
            {
                "trailblazor_known_attributes" => knownAttributes,
                "build_property.EnableTrimAnalyzer" when trims => "true",
                _ => null,
            };
            return value is not null;
        }
    }
}
