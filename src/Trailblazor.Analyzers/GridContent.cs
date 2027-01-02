using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Trailblazor.Analyzers;

// Reads what markup writes inside a data grid, to tell whether any of it may act from the keyboard.
internal static class GridContent
{
    // The grid's columns, and components that only show something or whose content is checked as well. Any other
    // component may hold a button.
    internal static readonly string[] DisplayOnly =
    [
        "Trailblazor.TbColumn`2", "Trailblazor.TbTemplateColumn`1", "Trailblazor.TbColumnGroup`1",
        "Trailblazor.TbAvatar", "Trailblazor.TbBadge", "Trailblazor.TbHighlight", "Trailblazor.TbIcon",
        "Trailblazor.TbImage", "Trailblazor.TbProgress", "Trailblazor.TbRatingDisplay", "Trailblazor.TbStack",
        "Trailblazor.TbText", "Trailblazor.TbTimestamp", "Trailblazor.TbTooltip",
    ];

    private static readonly string[] Controls = ["a", "button", "input", "select", "textarea", "summary"];

    private static readonly Regex ControlTag =
        new($@"<(({string.Join("|", Controls)})\b|[a-z][a-z0-9]*-)", RegexOptions.IgnoreCase);

    // Shown in place of the rows, so nothing in them acts on a row.
    private static readonly string[] WithoutRows = ["EmptyContent", "LoadingContent", "FailedContent"];

    // Whether the grid surely holds no button, link or field: it is all written in markup, as columns that can't be
    // edited, text and components from DisplayOnly.
    public static bool HoldsNoControl(ComponentUsage grid, INamedTypeSymbol[] displayOnly,
        ImmutableDictionary<string, AdditionalText> razorFiles, CancellationToken cancel) =>
        grid.Parameters.Where(parameter => !WithoutRows.Contains(parameter.Key))
            .Select(parameter => ComponentAnalyzer.Unwrap(parameter.Value.Value))
            .Where(value => IsContent(value?.Type))
            .All(content => content!.DescendantsAndSelf().All(part => IsPlain(part, displayOnly, razorFiles, cancel)));

    private static bool IsPlain(IOperation part, INamedTypeSymbol[] displayOnly,
        ImmutableDictionary<string, AdditionalText> razorFiles, CancellationToken cancel) => part switch
    {
        IInvocationOperation { TargetMethod.ContainingType.Name: "TypeInference" } call =>
            ComponentNesting.OpenIn(call) is not { } open || IsPlainComponent(open, displayOnly, razorFiles, cancel),
        IInvocationOperation { TargetMethod.Name: "OpenComponent" } open =>
            IsPlainComponent(open, displayOnly, razorFiles, cancel),
        // A custom element, whose name has a hyphen, may be a button.
        IInvocationOperation { TargetMethod.Name: "OpenElement" } open =>
            open.Arguments[1].Value.ConstantValue.Value is string tag && !tag.Contains('-') && !Controls.Contains(tag),
        IInvocationOperation { TargetMethod.Name: "AddMarkupContent" } markup =>
            markup.Arguments[1].Value.ConstantValue.Value is string html && !ControlTag.IsMatch(html),
        IInvocationOperation { TargetMethod.Name: "AddAttribute" or "AddComponentParameter" } attribute =>
            attribute.Arguments[1].Value.ConstantValue.Value is not "tabindex",
        // Splatted attributes may hold a tabindex.
        IInvocationOperation { TargetMethod.Name: "AddMultipleAttributes" } => false,
        // Text, rather than a RenderFragment or a MarkupString.
        IInvocationOperation { TargetMethod.Name: "AddContent" } content => content.TargetMethod.Parameters[1].Type
            .SpecialType is SpecialType.System_String or SpecialType.System_Object,
        // Content from a method, and a method that writes to the page itself.
        IInvocationOperation call => !IsContent(call.Type)
            && !call.Arguments.Any(argument => argument.Value.Type?.Name == "RenderTreeBuilder"),
        IDelegateCreationOperation { Target: not IAnonymousFunctionOperation } method => !IsContent(method.Type),
        // Content from a field, a property or a variable.
        IMemberReferenceOperation or ILocalReferenceOperation or IParameterReferenceOperation => !IsContent(part.Type),
        _ => true,
    };

    private static bool IsPlainComponent(IInvocationOperation open, INamedTypeSymbol[] displayOnly,
        ImmutableDictionary<string, AdditionalText> razorFiles, CancellationToken cancel) =>
        ComponentUsage.Read(open, razorFiles, cancel) is { HasSplattedAttributes: false } usage
        && displayOnly.Contains(usage.Component.OriginalDefinition, SymbolEqualityComparer.Default)
        && !ComponentAnalyzer.IsOn(usage, "Editable");

    private static bool IsContent(ITypeSymbol? type) => type is { Name: "RenderFragment" }
        && type.ContainingNamespace.ToDisplayString() == "Microsoft.AspNetCore.Components";
}
