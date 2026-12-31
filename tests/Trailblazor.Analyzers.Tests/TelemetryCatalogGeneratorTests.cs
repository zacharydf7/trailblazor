using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Trailblazor.Analyzers.Tests;

public class TelemetryCatalogGeneratorTests
{
    private sealed class RazorFile(string path, string text) : AdditionalText
    {
        public override string Path => path;

        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(text);
    }

    [Fact]
    public void Find_ShouldListEachNameWithItsComponent_WhenGivenMarkup()
    {
        const string markup = """"
            <TbButton OnClick="() => count++" TelemetryName="export-csv">Export</TbButton>
            <TbSelect TValue="string"
                      TelemetryName='trail-size' Label="Size" />
            <TbSwitch TelemetryName="@name" />
            <TbSwitch TelemetryName="@("a" + "b")" />
            <TbSwitch TelemetryName="@@escaped" />
            <TbSwitch TelemetryName="part-@name" />
            <TbChip TelemetryName="" />
            <button TelemetryName="plain-button" />
            <TbCheckbox Disabled=@busy @bind-Value=agreed TelemetryName="terms" />
            <AppButton TelemetryName="edit-name">Edit</AppButton>
            <TbChip TelemetryName=unquoted-chip/>
            @* <TbButton TelemetryName="razor-comment" /> *@
            <!-- <TbButton TelemetryName="html-comment" /> -->
            <TbButton OnClick=@(() => Save("a)b")) TelemetryName="after-expression" />
            <TbChip TelemetryName=" " />
            <Trailblazor.TbChip TelemetryName="qualified" />
            @code {
                // Don't count a sample's name.
                /* It's a block comment { */
                private void Check(bool open)
                {
                    if (open) { }
                }

                private RenderFragment Template => @<TbButton TelemetryName="in-template" />;
                private const string Raw = """<TbButton TelemetryName="raw-string" />""";
                private const string Sample = "@code { {";
                private string _regular = "<TbChip TelemetryName=\"regular-string\" />";
                private string _verbatim = @"<TbChip TelemetryName=""verbatim-string"" />";
                private char _quote = '"';
            }
            <TbSwitch TelemetryName="after-code" />
            """";

        var found = TelemetryCatalogGenerator.Find(markup);

        Assert.Equal([("export-csv", "TbButton"), ("trail-size", "TbSelect"), ("@name", "TbSwitch"),
            ("@(\"a\" + \"b\")", "TbSwitch"), ("terms", "TbCheckbox"), ("edit-name", "AppButton"),
            ("unquoted-chip", "TbChip"), ("after-expression", "TbButton"), ("qualified", "TbChip"),
            ("after-code", "TbSwitch")], found);
    }

    [Fact]
    public void Generator_ShouldWriteOneCatalogEntryPerName_WhenTheAppReferencesTrailblazor()
    {
        var compilation = CSharpCompilation.Create("App", [], Analysis.References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var files = ImmutableArray.Create<AdditionalText>(
            new RazorFile("Pages/Trails.razor", """<TbButton TelemetryName="export-csv" />"""),
            new RazorFile("Pages/Again.razor", """<TbButton TelemetryName="export-csv" />"""),
            new RazorFile("notes.txt", """<TbButton TelemetryName="not-markup" />"""));

        var driver = CSharpGeneratorDriver.Create([new TelemetryCatalogGenerator().AsSourceGenerator()],
            files).RunGeneratorsAndUpdateCompilation(compilation, out var updated, out var diagnostics,
            TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
        var source = Assert.Single(driver.GetRunResult().GeneratedTrees).ToString();
        Assert.Single(source.Split('\n'), line =>
            line == """[assembly: global::Trailblazor.TelemetryCatalogEntryAttribute("export-csv", "TbButton")]""");
        Assert.DoesNotContain("not-markup", source);
        Assert.Empty(updated.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
    }

    [Theory]
    [InlineData("@Names.Export")]
    [InlineData("@(Names.Export)")]
    [InlineData("@App.Shared.Names.Export")]
    [InlineData("@($\"export-{Kind}\")")]
    [InlineData("@Own")]
    [InlineData("@InCodeBehind")]
    [InlineData("@FromAnImportedType")]
    public void Generator_ShouldListTheName_WhenTheMarkupTakesItFromAConstant(string value)
    {
        const string code = """
            namespace App.Shared { public static class Names { public const string Export = "export-csv"; } }
            namespace App.Imported
            {
                public static class More { public const string FromAnImportedType = "export-csv"; }
            }
            namespace App.Pages
            {
                public partial class Trail_Page { private const string InCodeBehind = "export-csv"; }
            }
            """;
        var source = Generate(code,
            new RazorFile(@"C:\App\_Imports.razor", "@using App.Shared\n@using static App.Imported.More"),
            new RazorFile(@"C:\App\Pages\Trail-Page.razor", $$"""
                @page "/trail"

                <TbButton TelemetryName="{{value}}">Export</TbButton>

                @code {
                    private const string Own = "export-csv", Kind = "csv";

                    private RenderFragment Template => @<TbButton />;

                    private void Save() { const string Own = "other"; }
                }
                """));

        Assert.Contains("""("export-csv", "TbButton")""", source);
    }

    [Theory]
    [InlineData("@namespace Trails")]
    [InlineData("")]
    public void Generator_ShouldFindTheCodeBehind_WhenTheNamespaceIsSetInImports(string own)
    {
        var name = own.Length > 0 ? "Trails" : "Imported.Lists";
        var source = Generate($$"""
            namespace {{name}} { public partial class Trail { private const string Export = "export-csv"; } }
            """,
            new RazorFile("C:/App/_Imports.razor", "@namespace Outer"),
            new RazorFile("C:/App/Pages/_Imports.razor", "@namespace Imported"),
            new RazorFile("C:/App/Pages/Lists/Trail.razor", $"{own}\n<TbButton TelemetryName=\"@Export\" />"));

        Assert.Contains("""("export-csv", "TbButton")""", source);
    }

    [Theory]
    [InlineData("@_name")]
    [InlineData("@(_csv ? \"export-csv\" : \"export-pdf\")")]
    [InlineData("@Missing.Name")]
    [InlineData("@Count")]
    [InlineData("@Empty")]
    [InlineData("@(")]
    public void Generator_ShouldLeaveTheNameOut_WhenItIsNotAConstantText(string value)
    {
        var source = Generate("", new RazorFile("C:/App/Trail.razor", $$"""
            <TbChip TelemetryName="sale" />
            <TbButton TelemetryName="{{value}}">Export</TbButton>
            @code {
                private string _name = "export-csv";
                private bool _csv;
                private const int Count = 3;
                private const string Empty = "";
            }
            """));

        Assert.Contains("""("sale", "TbChip")""", source);
        Assert.DoesNotContain("TbButton", source);
    }

    // Runs the generator on an app in C:\App whose root namespace is App.
    private static string Generate(string code, params ReadOnlySpan<AdditionalText> files)
    {
        var parsing = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13);
        var compilation = CSharpCompilation.Create("App",
            [CSharpSyntaxTree.ParseText(code, parsing, cancellationToken: TestContext.Current.CancellationToken)],
            Analysis.References, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var driver = CSharpGeneratorDriver.Create([new TelemetryCatalogGenerator().AsSourceGenerator()], [.. files],
                parsing, new Project())
            .RunGenerators(compilation, TestContext.Current.CancellationToken);
        var result = driver.GetRunResult();
        Assert.Null(result.Results.Single().Exception);
        return string.Concat(result.GeneratedTrees);
    }

    private sealed class Project : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Properties();

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;

        private sealed class Properties : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
            {
                value = key switch
                {
                    "build_property.RootNamespace" => "App",
                    "build_property.ProjectDir" => @"C:\App\",
                    _ => null,
                };
                return value is not null;
            }
        }
    }
}
