using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Trailblazor.Analyzers;

// What one .razor file gives the catalog. A source generator can't see the classes Razor's own generator writes, so for
// a page that takes a name from an expression this writes a class with the page's namespace, usings and constants, and
// the compiler then works out the names as it would in the app.
internal sealed class PageConstants
{
    private const string Field = "__telemetryName";

    private static readonly Regex Directive =
        new(@"^[ \t]*@(using|namespace)[ \t]+(?!\()([^\r\n;]+)", RegexOptions.Multiline);

    private readonly string _folder;
    private readonly string _component;
    private readonly ILookup<string, string> _directives;
    private readonly ImmutableArray<string> _constants;
    private readonly ImmutableArray<(string Name, string Component)> _names;

    public PageConstants(string path, string markup)
    {
        path = path.Replace('\\', '/');
        _folder = path.Substring(0, path.LastIndexOf('/') + 1);
        _component = path.Substring(_folder.Length).Split('.')[0];
        markup = TelemetryCatalogGenerator.Comments.Replace(markup, " ");
        _constants = TelemetryCatalogGenerator.Constants(markup);
        _directives = Directive.Matches(TelemetryCatalogGenerator.WithoutCodeBlocks(markup)).Cast<Match>()
            .ToLookup(match => match.Groups[1].Value, match => match.Groups[2].Value.Trim());
        var names = TelemetryCatalogGenerator.Find(markup);
        Literals = [.. names.Where(entry => entry.Name[0] != '@')];
        _names = [.. names.Where(entry => entry.Name[0] == '@')];
    }

    /// <summary>The names the markup gives as text, with the component each is on.</summary>
    public ImmutableArray<(string Name, string Component)> Literals { get; }

    /// <summary>Whether the markup takes a name from an expression.</summary>
    public bool HasExpressions => !_names.IsEmpty;

    public bool IsImports => _component == "_Imports";

    /// <summary>The class the names in expressions are read from, given all of the app's <c>_Imports</c>.</summary>
    public (PageConstants Page, SyntaxTree Tree) Parse(ImmutableArray<PageConstants> imports,
        CSharpParseOptions options, AnalyzerConfigOptions project, CancellationToken cancel)
    {
        project.TryGetValue("build_property.RootNamespace", out var rootNamespace);
        project.TryGetValue("build_property.ProjectDir", out var projectFolder);
        var above = imports.Where(file => _folder.StartsWith(file._folder, StringComparison.OrdinalIgnoreCase))
            .OrderBy(file => file._folder.Length).ToList();
        var source = Class(above, rootNamespace ?? "", (projectFolder ?? "").Replace('\\', '/'));
        return (this, CSharpSyntaxTree.ParseText(source, options, cancellationToken: cancel));
    }

    /// <summary>The names that a constant gives, with the component each is on.</summary>
    public static IEnumerable<(string Name, string Component)> Read(
        ImmutableArray<(PageConstants Page, SyntaxTree Tree)> classes, Compilation compilation,
        CancellationToken cancel)
    {
        compilation = compilation.AddSyntaxTrees(classes.Select(item => item.Tree));
        foreach (var (page, tree) in classes)
        {
            var model = compilation.GetSemanticModel(tree);
            var fields = tree.GetRoot(cancel).DescendantNodes().OfType<VariableDeclaratorSyntax>()
                .ToLookup(field => field.Identifier.Text);
            for (var at = 0; at < page._names.Length; at++)
            {
                if (fields[Field + at].FirstOrDefault()?.Initializer?.Value is { } expression
                    && model.GetConstantValue(expression, cancel).Value is string name
                    && !string.IsNullOrWhiteSpace(name))
                {
                    yield return (name, page._names[at].Component);
                }
            }
        }
    }

    private string Class(IReadOnlyList<PageConstants> imports, string rootNamespace, string projectFolder)
    {
        var source = new StringBuilder();
        if (NamespaceOf(imports, rootNamespace, projectFolder) is { Length: > 0 } name)
        {
            source.Append("namespace ").Append(name).Append(";\n");
        }

        foreach (var used in imports.Append(this).SelectMany(file => file._directives["using"]))
        {
            source.Append("using ").Append(used).Append(";\n");
        }

        source.Append("partial class ").Append(Identifier(_component)).Append("\n{\n");
        foreach (var constant in _constants)
        {
            source.Append("internal ").Append(constant).Append('\n');
        }

        for (var at = 0; at < _names.Length; at++)
        {
            source.Append("object ").Append(Field).Append(at).Append(" = ").Append(_names[at].Name.Substring(1))
                .Append(";\n");
        }

        return source.Append('}').ToString();
    }

    // As Razor does: the nearest @namespace, or the project's own, and then the folders below it.
    private string NamespaceOf(IReadOnlyList<PageConstants> imports, string rootNamespace, string projectFolder)
    {
        if (_directives["namespace"].FirstOrDefault() is { } own)
        {
            return own;
        }

        var import = imports.LastOrDefault(file => file._directives["namespace"].Any());
        var start = import?._directives["namespace"].First() ?? rootNamespace;
        var folder = import?._folder ?? projectFolder;
        var below = _folder.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
            ? _folder.Substring(folder.Length) : "";
        return string.Join(".", below.Split('/').Select(Identifier).Prepend(start).Where(part => part.Length > 0));
    }

    private static string Identifier(string name) => Regex.Replace(name, @"\W|^(?=\d)", "_");
}
