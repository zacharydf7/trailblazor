using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Trailblazor.Analyzers;

/// <summary>Lists each <c>TelemetryName</c> on a component in the app's markup that is text or a constant as a
/// <c>TelemetryCatalogEntry</c> attribute, so the app can report controls it has but never showed.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class TelemetryCatalogGenerator : IIncrementalGenerator
{
    private const string AttributeType = "Trailblazor.TelemetryCatalogEntryAttribute";

    // Commented-out markup isn't in the app.
    internal static readonly Regex Comments = new(@"@\*.*?\*@|<!--.*?-->", RegexOptions.Singleline);

    // "@@" writes an "@" in the text.
    private static readonly Regex Expression = new("^@[^@]");

    private static readonly Regex CodeBlock = new(@"@(code|functions)\s*\{");

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var pages = context.AdditionalTextsProvider.Where(file => Path.GetExtension(file.Path) == ".razor")
            .Select((file, cancel) => new PageConstants(file.Path, file.GetText(cancel)?.ToString() ?? ""));
        var literals = pages.SelectMany((page, _) => page.Literals).Collect();
        // The classes are written before the compilation joins in, so an edit to C# only looks the constants up again.
        var classes = pages.Where(page => page.HasExpressions)
            .Combine(pages.Where(page => page.IsImports).Collect())
            .Combine(context.ParseOptionsProvider).Combine(context.AnalyzerConfigOptionsProvider)
            .Select((source, cancel) =>
            {
                var (((page, imports), options), project) = source;
                return page.Parse(imports, (CSharpParseOptions)options, project.GlobalOptions, cancel);
            }).Collect();
        var constants = classes.Combine(context.CompilationProvider)
            .SelectMany((source, cancel) => PageConstants.Read(source.Left, source.Right, cancel)).Collect();
        var hasAttribute = context.CompilationProvider
            .Select((compilation, _) => compilation.GetTypeByMetadataName(AttributeType) is not null);
        context.RegisterSourceOutput(literals.Combine(constants).Combine(hasAttribute), (output, found) =>
        {
            var (names, available) = found;
            var list = names.Left.AddRange(names.Right);
            if (available && list.Length > 0)
            {
                output.AddSource("TelemetryCatalog.g.cs", Write(list));
            }
        });
    }

    // Each name with its component: text as it stands, or an expression with its '@'. A quoted value can hold a '>', as
    // a lambda's arrow does, so the scan skips quoted text.
    internal static ImmutableArray<(string Name, string Component)> Find(string markup)
    {
        markup = WithoutCodeBlocks(Comments.Replace(markup, " "));
        var found = ImmutableArray.CreateBuilder<(string, string)>();
        for (var at = markup.IndexOf('<'); at >= 0; at = markup.IndexOf('<', at + 1))
        {
            if (at + 1 >= markup.Length || !char.IsUpper(markup[at + 1]))
            {
                continue;
            }

            var nameEnd = at + 1;
            while (nameEnd < markup.Length && (char.IsLetterOrDigit(markup[nameEnd]) || markup[nameEnd] is '_' or '.'))
            {
                nameEnd++;
            }

            // A tag can name its namespace, as in Trailblazor.TbButton; the component is the type's own name.
            var tag = markup.Substring(at + 1, nameEnd - at - 1);
            var component = tag.Substring(tag.LastIndexOf('.') + 1);
            foreach (var (attribute, value) in Attributes(markup, nameEnd))
            {
                if (attribute == "TelemetryName" && !string.IsNullOrWhiteSpace(value)
                    && (value.IndexOf('@') < 0 || Expression.IsMatch(value)))
                {
                    found.Add((value, component));
                }
            }
        }

        return found.ToImmutable();
    }

    private static IEnumerable<(string Attribute, string Value)> Attributes(string markup, int at)
    {
        while (at < markup.Length && markup[at] != '>')
        {
            if (char.IsWhiteSpace(markup[at]) || markup[at] == '/')
            {
                at++;
                continue;
            }

            var start = at;
            while (at < markup.Length && !char.IsWhiteSpace(markup[at]) && markup[at] != '=' && markup[at] != '>')
            {
                at++;
            }

            var attribute = markup.Substring(start, at - start);
            if (at < markup.Length && markup[at] == '=' && at + 1 < markup.Length
                && markup[at + 1] is '"' or '\'')
            {
                // @("a" + "b") can hold the quote that ends the value.
                var quote = markup[at + 1];
                var expression = at + 3 < markup.Length && markup[at + 2] == '@' && markup[at + 3] == '(';
                var end = markup.IndexOf(quote, expression ? ClosingBracket(markup, at + 3) : at + 2);
                if (end < 0)
                {
                    yield break;
                }

                yield return (attribute, markup.Substring(at + 2, end - at - 2));
                at = end + 1;
            }
            else if (at < markup.Length && markup[at] == '=')
            {
                // An unquoted value ends at a space or the tag's end, but @(() => Save()) runs to its parenthesis.
                var valueStart = ++at;
                if (at + 1 < markup.Length && markup[at] == '@' && markup[at + 1] == '(')
                {
                    at = ClosingBracket(markup, at + 1);
                }

                while (at < markup.Length && !char.IsWhiteSpace(markup[at]) && markup[at] != '>'
                       && !(markup[at] == '/' && at + 1 < markup.Length && markup[at + 1] == '>'))
                {
                    at++;
                }

                yield return (attribute, markup.Substring(valueStart, at - valueStart));
            }
        }
    }

    // A code block is C#, not markup, though its strings and templates can look like markup.
    internal static string WithoutCodeBlocks(string markup)
    {
        var text = new StringBuilder(markup);
        foreach (var (start, end) in CodeBlocks(markup))
        {
            for (var at = start; at < end; at++)
            {
                text[at] = text[at] == '\n' ? '\n' : ' ';
            }
        }

        return text.ToString();
    }

    // The constants the page's class declares, as C#. The markup can't name one inside a method.
    internal static ImmutableArray<string> Constants(string markup)
    {
        var found = ImmutableArray.CreateBuilder<string>();
        foreach (var (start, end) in CodeBlocks(markup))
        {
            var (depth, constant) = (0, -1);
            foreach (var token in SyntaxFactory.ParseTokens(markup, start, start)
                .TakeWhile(token => token.SpanStart < end))
            {
                depth += token.IsKind(SyntaxKind.OpenBraceToken) ? 1
                    : token.IsKind(SyntaxKind.CloseBraceToken) ? -1 : 0;
                if (depth == 1 && token.IsKind(SyntaxKind.ConstKeyword))
                {
                    constant = token.SpanStart;
                }
                else if (constant >= 0 && token.IsKind(SyntaxKind.SemicolonToken))
                {
                    found.Add(markup.Substring(constant, token.Span.End - constant));
                    constant = -1;
                }
            }
        }

        return found.ToImmutable();
    }

    private static IEnumerable<(int Start, int End)> CodeBlocks(string markup)
    {
        var after = 0;
        foreach (Match block in CodeBlock.Matches(markup))
        {
            if (block.Index >= after)
            {
                after = ClosingBracket(markup, block.Index + block.Length - 1);
                yield return (block.Index, after);
            }
        }
    }

    // Finds where the bracket at open closes, reading C# tokens so one inside a string or comment doesn't count.
    private static int ClosingBracket(string markup, int open)
    {
        var (opening, closing) = markup[open] == '('
            ? (SyntaxKind.OpenParenToken, SyntaxKind.CloseParenToken)
            : (SyntaxKind.OpenBraceToken, SyntaxKind.CloseBraceToken);
        var depth = 0;
        foreach (var token in SyntaxFactory.ParseTokens(markup, open, open))
        {
            if (token.IsKind(opening))
            {
                depth++;
            }
            else if (token.IsKind(closing) && --depth == 0)
            {
                return token.Span.End;
            }
        }

        return markup.Length;
    }

    private static string Write(ImmutableArray<(string Name, string Component)> entries)
    {
        var source = new StringBuilder("// <auto-generated/>\n");
        var sorted = entries.Distinct().OrderBy(entry => entry.Name, System.StringComparer.Ordinal);
        foreach (var (name, component) in sorted)
        {
            source.Append("[assembly: global::").Append(AttributeType).Append('(')
                .Append(SymbolDisplay.FormatLiteral(name, quote: true)).Append(", ")
                .Append(SymbolDisplay.FormatLiteral(component, quote: true)).Append(")]\n");
        }

        return source.ToString();
    }
}
