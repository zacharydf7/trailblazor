using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Trailblazor.Analyzers;

/// <summary>Reports Trailblazor controls and fields with no accessible name, dialogs with no title, inputs given a
/// Value without ValueChanged, attributes that look like a misnamed type parameter, components written outside the
/// one they belong in, items whose value isn't their list's type, sliders of something other than a number, tree
/// views and data grids whose parameters don't go together, string parameters given text that looks like code, hotkey
/// keys that can't be used as written, forms given OnSubmit beside OnValidSubmit or OnInvalidSubmit, a TelemetryName
/// built from data, parameters set under their names from before a rename, attributes that are neither a parameter
/// nor HTML, and a PrerenderKey without PrerenderJson in a trimmed app. It also suggests a filterable select for an
/// autocomplete that opens a known list on focus, and a way to click a data grid's rows or show a tooltip from the
/// keyboard.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ComponentAnalyzer : DiagnosticAnalyzer
{
    // Each component that needs a name, with the parameters (or attributes it passes to its named element) that can
    // give it one.
    internal static readonly (string Type, string[] Names)[] Named =
    [
        ("Trailblazor.TbIconButton", ["AriaLabel"]),
        ("Trailblazor.TbChipGroup", ["AriaLabel"]),
        ("Trailblazor.TbToolbar", ["AriaLabel"]),
        ("Trailblazor.TbRibbon", ["AriaLabel"]),
        ("Trailblazor.TbRibbonTab", ["Title"]),
        ("Trailblazor.TbRibbonGroup", ["Label"]),
        ("Trailblazor.TbRibbonButton", ["Label"]),
        ("Trailblazor.TbToggleGroupBase`1", ["Label", "AriaLabel"]),
        ("Trailblazor.TbProgress", ["Label", "AriaLabel"]),
        ("Trailblazor.TbTab", ["Text", "TextContent"]),
        ("Trailblazor.TbTreeView`2", ["AriaLabel", "aria-labelledby"]),
        ("Trailblazor.TbSubMenu", ["Label"]),
        ("Trailblazor.TbOptionGroup", ["Label"]),
        ("Trailblazor.TbSortable`1", ["Label"]),
        ("Trailblazor.TbInsertDivider", ["Label"]),
        ("Trailblazor.TbCarousel", ["AriaLabel"]),
        ("Trailblazor.TbVirtualList`1", ["AriaLabel"]),
        ("Trailblazor.TbFab", ["Label"]),
        ("Trailblazor.TbSpeedDial", ["Label"]),
        ("Trailblazor.TbStep", ["Title"]),
        ("Trailblazor.TbAvatar", ["Name"]),
    ];

    // Named by Label, or by AriaLabel when an Icon replaces the text, unless the app's own Trigger replaces their
    // button.
    internal static readonly string[] Labeled =
        ["Trailblazor.TbToolbarButton", "Trailblazor.TbMenu", "Trailblazor.TbPopover", "Trailblazor.TbPopconfirm"];

    // A menu's, popover's or popconfirm's trigger shows its Icon beside a Label, so the label still names it.
    private static readonly string[] IconBesideLabel =
        ["Trailblazor.TbMenu", "Trailblazor.TbPopover", "Trailblazor.TbPopconfirm"];

    // An id lets a TbLabel elsewhere name the field's native input. Other attributes written on a field go on its
    // wrapper, not its input, so they don't name it.
    private static readonly string[] FieldNames = ["Label", "AriaLabel", "InputAttributes", "id"];

    // Fields named another way: a checkbox by its content, and a group by attributes on its fieldset. A label's for
    // can't name a select's or list box's div, or a range's wrapper, so an id doesn't name those.
    internal static readonly (string Type, string[] Names)[] OtherFields =
    [
        ("Trailblazor.TbCheckbox`1", [.. FieldNames, "ChildContent"]),
        ("Trailblazor.TbRadioGroup`1", ["Label", "AriaLabel", "aria-label", "aria-labelledby"]),
        ("Trailblazor.TbCheckboxGroup`1", ["Label", "AriaLabel", "aria-label", "aria-labelledby"]),
        ("Trailblazor.TbSelectBase`1", ["Label", "AriaLabel", "InputAttributes"]),
        ("Trailblazor.TbListBoxBase`1", ["Label", "AriaLabel", "InputAttributes"]),
        ("Trailblazor.TbRangeSlider`1", ["Label", "AriaLabel", "InputAttributes"]),
        ("Trailblazor.TbMultiSlider`1", ["Label", "AriaLabel", "InputAttributes"]),
        ("Trailblazor.TbDateRangePicker`1", ["Label", "AriaLabel", "InputAttributes"]),
        ("Trailblazor.TbCalendar`1", ["Label", "AriaLabel", "InputAttributes"]),
    ];

    // Components that work only inside another, paired with each host that can hold them; the warning names each.
    internal static readonly (string Child, string Host)[] Hosted =
    [
        ("Trailblazor.TbRadio`1", "Trailblazor.TbRadioGroup`1"),
        ("Trailblazor.TbCheckboxItem`1", "Trailblazor.TbCheckboxGroup`1"),
        ("Trailblazor.TbOption`1", "Trailblazor.TbSelectBase`1"),
        ("Trailblazor.TbOption`1", "Trailblazor.TbListBoxBase`1"),
        ("Trailblazor.TbToggleItem`1", "Trailblazor.TbToggleGroupBase`1"),
        ("Trailblazor.TbTab", "Trailblazor.TbTabs"),
        ("Trailblazor.TbRibbonTab", "Trailblazor.TbRibbon"),
        ("Trailblazor.TbSplitterPane", "Trailblazor.TbSplitter"),
        ("Trailblazor.TbDockPanel", "Trailblazor.TbDockManager"),
        ("Trailblazor.TbTableOfContentsItem", "Trailblazor.TbTableOfContents"),
        ("Trailblazor.TbTreeItem`1", "Trailblazor.TbTreeView`2"),
        ("Trailblazor.TbMenuRadioItem`1", "Trailblazor.TbMenuRadioGroup`1"),
        ("Trailblazor.TbDialogTitle", "Trailblazor.TbDialog"),
        ("Trailblazor.TbDialogTitle", "Trailblazor.TbDrawer"),
        ("Trailblazor.TbDialogDescription", "Trailblazor.TbDialog"),
        ("Trailblazor.TbDialogDescription", "Trailblazor.TbDrawer"),
        ("Trailblazor.TbBreadcrumb", "Trailblazor.TbBreadcrumbs"),
        ("Trailblazor.TbCarouselSlide", "Trailblazor.TbCarousel"),
        ("Trailblazor.TbNavLink", "Trailblazor.TbNavMenu"),
        ("Trailblazor.TbNavGroup", "Trailblazor.TbNavMenu"),
        ("Trailblazor.TbStep", "Trailblazor.TbStepper"),
    ];

    // Items whose value must be their list's type, paired with each list that can hold them. Each list's only type
    // parameter is the type of its items.
    internal static readonly (string Item, string List)[] Listed =
    [
        ("Trailblazor.TbOption`1", "Trailblazor.TbSelectBase`1"),
        ("Trailblazor.TbOption`1", "Trailblazor.TbListBoxBase`1"),
        ("Trailblazor.TbToggleItem`1", "Trailblazor.TbToggleGroupBase`1"),
        ("Trailblazor.TbRadio`1", "Trailblazor.TbRadioGroup`1"),
        ("Trailblazor.TbCheckboxItem`1", "Trailblazor.TbCheckboxGroup`1"),
        ("Trailblazor.TbMenuRadioItem`1", "Trailblazor.TbMenuRadioGroup`1"),
    ];

    // The trees that keep what is open, selected and checked by each item's key.
    private static readonly string[] KeyedTrees =
        ["Trailblazor.TbTreeView`2", "Trailblazor.TbTreeSelect`2", "Trailblazor.TbMultiTreeSelect`2"];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Rules.NoAccessibleName, Rules.NoDialogTitle, Rules.ValueWithoutValueChanged, Rules.NoFieldLabel,
        Rules.TypeParameterAsAttribute, Rules.OutsideItsParent, Rules.ItemTypeMismatch, Rules.SliderNotANumber,
        Rules.TreeSetup, Rules.CodeAsText, Rules.KnownListAutocomplete, Rules.ReferenceKeys, Rules.GridSetup,
        Rules.HotkeyKeys, Rules.SubmitHandlers, Rules.TelemetryNameFromData,
        Rules.RenamedParameter, Rules.UnknownAttribute, Rules.PrerenderByReflection, Rules.QuotesEndEarly,
        Rules.KeysKeptByTheBrowser, Rules.ClashingKeys, Rules.PointerOnlyRows, Rules.PointerOnlyTooltip);

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        // Razor turns markup into generated code, so that is where most components are written.
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze
            | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var compilation = start.Compilation;
            var fieldBase = compilation.GetTypeByMetadataName("Trailblazor.TbFieldBase`1");
            if (fieldBase is null)
            {
                return;
            }

            var types = new KnownTypes(Resolve(compilation, Named), fieldBase, Resolve(compilation, OtherFields),
                compilation.GetTypeByMetadataName("Trailblazor.TbDialog"),
                compilation.GetTypeByMetadataName("Trailblazor.IDialogService"), Pairs(compilation, Hosted),
                Pairs(compilation, Listed), [.. new[] { "Trailblazor.TbSlider`1", "Trailblazor.TbRangeSlider`1",
                    "Trailblazor.TbMultiSlider`1" }
                    .Select(compilation.GetTypeByMetadataName).OfType<INamedTypeSymbol>()],
                compilation.GetTypeByMetadataName("Trailblazor.TbTreeView`2"),
                [.. Labeled.Select(compilation.GetTypeByMetadataName).OfType<INamedTypeSymbol>()],
                compilation.GetTypeByMetadataName("Trailblazor.TbAutocomplete`1"),
                [.. KeyedTrees.Select(compilation.GetTypeByMetadataName).OfType<INamedTypeSymbol>()],
                compilation.GetTypeByMetadataName("Trailblazor.TbDataGrid`1"),
                [.. MarkupContent.DisplayOnly.Select(compilation.GetTypeByMetadataName).OfType<INamedTypeSymbol>()],
                compilation.GetTypeByMetadataName("Trailblazor.TbHotkey"),
                compilation.GetTypeByMetadataName("Trailblazor.TbForm"),
                compilation.GetTypeByMetadataName("Trailblazor.TbScheduler`1"),
                compilation.GetTypeByMetadataName("Trailblazor.TbTooltip"), Renamed(compilation));
            // Razor passes each .razor file to analyzers too, which is where a component's tag is found.
            var razorFiles = start.Options.AdditionalFiles
                .Where(file => file.Path.EndsWith(".razor", StringComparison.OrdinalIgnoreCase))
                .ToImmutableDictionary(file => file.Path, StringComparer.OrdinalIgnoreCase);
            // The SDK passes this to analyzers when trimming, ahead-of-time compilation or IsTrimmable turns it on.
            var trims = start.Options.AnalyzerConfigOptionsProvider.GlobalOptions
                .TryGetValue("build_property.EnableTrimAnalyzer", out var trimAnalysis)
                && string.Equals(trimAnalysis, "true", StringComparison.OrdinalIgnoreCase);
            start.RegisterOperationAction(operation => Analyze(operation, types, razorFiles, trims),
                OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, KnownTypes types,
        ImmutableDictionary<string, AdditionalText> razorFiles, bool trims)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (SymbolEqualityComparer.Default.Equals(invocation.TargetMethod.ContainingType, types.DialogService))
        {
            foreach (var argument in invocation.Arguments.Where(argument => argument.Parameter?.Name == "title"
                && IsBlank(argument.Value) && !TakesDefaultTitle(invocation, argument)))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rules.NoDialogTitle, argument.Syntax.GetLocation()));
            }

            return;
        }

        if (invocation.TargetMethod is { Name: "OpenElement", ContainingType.Name: "RenderTreeBuilder" })
        {
            CheckElementAttributes(context, invocation);
            return;
        }

        if (ComponentUsage.Read(invocation, razorFiles, context.CancellationToken) is not { } usage)
        {
            return;
        }

        var component = usage.Component;
        // A decorative avatar is hidden from screen readers, so it needs no name.
        foreach (var (_, names) in types.Named.Where(entry => InheritsFrom(component, entry.Type)
            && !IsOn(usage, "Decorative")))
        {
            var shown = names.Where(name => char.IsUpper(name[0])).ToList();
            CheckName(context, usage, names, Rules.NoAccessibleName, component.Name, shown.Count > 2
                ? $"{string.Join(", ", shown.Take(shown.Count - 1))} or {shown.Last()}" : string.Join(" or ", shown));
        }

        if (types.Labeled.Any(type => InheritsFrom(component, type)) && !usage.Has("Trigger"))
        {
            CheckLabelOrIcon(context, usage);
        }

        if (SymbolEqualityComparer.Default.Equals(component, types.Dialog))
        {
            CheckName(context, usage, ["Title"], Rules.NoDialogTitle);
        }

        if (InheritsFrom(component, types.FieldBase))
        {
            var names = types.OtherFields.FirstOrDefault(entry => InheritsFrom(component, entry.Type)).Names
                ?? FieldNames;
            CheckName(context, usage, names, Rules.NoFieldLabel, component.Name);
        }

        CheckTypeParameterNames(context, usage);
        CheckParent(context, invocation, usage, types.Hosted);
        CheckItemType(context, invocation, usage, types.Listed);
        CheckSliderType(context, invocation, usage, types.Sliders);
        CheckTreeSetup(context, invocation, usage, types.TreeView);
        CheckCodeAsText(context, invocation, usage);
        CheckKnownList(context, usage, types.Autocomplete);
        CheckReferenceKeys(context, invocation, usage, types);
        CheckGridSetup(context, usage, types.DataGrid);
        CheckRowClick(context, usage, types, razorFiles);
        CheckTooltipTrigger(context, usage, types, razorFiles);
        CheckHotkeyKeys(context, usage, types.Hotkey);
        CheckSubmitHandlers(context, usage, types.Form);
        CheckTelemetryName(context, usage);
        CheckRenamed(context, usage, types.Renamed);
        CheckUnknownAttributes(context, usage, types.Renamed, razorFiles);
        if (trims)
        {
            CheckPrerenderJson(context, usage, types);
        }

        if (IsTrailblazors(component) && Property(component, "Value") is not null
            && Property(component, "ValueChanged") is not null && usage.Has("Value") && !usage.Has("ValueChanged")
            && !usage.HasSplattedAttributes && !IsOn(usage, "ReadOnly") && !IsOn(usage, "Disabled"))
        {
            var fix = Property(component, "ReadOnly") is null ? "Use @bind-Value or handle ValueChanged"
                : "Use @bind-Value, handle ValueChanged, or set ReadOnly";
            context.ReportDiagnostic(Diagnostic.Create(Rules.ValueWithoutValueChanged,
                usage.Parameters["Value"].Location, component.Name, fix));
        }
    }

    // Repeats the component's own check: with an Icon it needs an AriaLabel, and without one a Label; a menu or
    // popover may set a Label beside its Icon instead. When the Icon may be null at run time, either name will do.
    private static void CheckLabelOrIcon(OperationAnalysisContext context, ComponentUsage usage)
    {
        // A popover opened beside an anchor needs no trigger, and then its Title or PanelLabelledBy names its panel.
        if ((usage.Has("Anchor") || usage.Has("AnchorPoint")) && !usage.Has("Label") && !usage.Has("Icon"))
        {
            CheckName(context, usage, ["Title", "PanelLabelledBy"], Rules.NoAccessibleName, usage.Component.Name,
                "Title or PanelLabelledBy");
            return;
        }

        var besideLabel = usage.Has("Label") && IconBesideLabel.Contains(usage.Component.ToDisplayString());
        string[] names = !usage.Has("Icon") || besideLabel ? ["Label"]
            : IsSurelyAnIcon(usage.Parameters["Icon"].Value) ? ["AriaLabel"] : ["Label", "AriaLabel"];
        var shown = Property(usage.Component, "Trigger") is null || names.Length > 1 ? names : [.. names, "Trigger"];
        CheckName(context, usage, names, Rules.NoAccessibleName, usage.Component.Name, string.Join(" or ", shown));
    }

    // The namespaces are listed, since a package that isn't Trailblazor's can have a name that starts with its own.
    private static bool IsTrailblazors(INamedTypeSymbol component) =>
        component.ContainingNamespace.ToDisplayString() is "Trailblazor" or "Trailblazor.PdfViewer";

    // An Icon? read from a model or a field may be null; one written in the markup is surely set.
    private static bool IsSurelyAnIcon(IOperation? value) => IsSurelySet(value) && Unwrap(value)?.Type
        is not INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };

    // An attribute named like a type parameter, such as T or TItem, on a generic Trailblazor component whose own type
    // parameter has another name.
    private static void CheckTypeParameterNames(OperationAnalysisContext context, ComponentUsage usage)
    {
        var component = usage.Component;
        var typeParameters = component.OriginalDefinition.TypeParameters;
        if (!IsTrailblazors(component) || typeParameters.Length == 0)
        {
            return;
        }

        foreach (var parameter in usage.Parameters)
        {
            var name = parameter.Key;
            if (IsTypeParameterName(name) && typeParameters.All(type => type.Name != name)
                && Property(component, name) is null)
            {
                var value = Unwrap(parameter.Value.Value)?.ConstantValue.Value as string ?? "...";
                var fix = string.Join(" or ", typeParameters.Select(type => $"{type.Name}=\"{value}\""));
                // Razor maps no unmatched attribute's name back to the page, so this points at the component.
                context.ReportDiagnostic(Diagnostic.Create(Rules.TypeParameterAsAttribute, usage.Location,
                    component.Name, name, fix));
            }
        }
    }

    // Warns when a page writes a component with no host around it. A non-Trailblazor component around it may render
    // it inside a host, and a non-page component may itself be rendered inside one, so neither is checked.
    private static void CheckParent(OperationAnalysisContext context, IInvocationOperation open, ComponentUsage usage,
        (INamedTypeSymbol Child, INamedTypeSymbol Host)[] hosted)
    {
        var hosts = hosted.Where(entry =>
            SymbolEqualityComparer.Default.Equals(usage.Component.OriginalDefinition, entry.Child))
            .Select(entry => entry.Host).ToList();
        if (hosts.Count == 0 || ComponentNesting.Enclosing(open) is not { } enclosing
            || enclosing.Any(owner => hosts.Any(host => InheritsFrom(owner, host))
                || !IsTrailblazors(owner))
            || !ComponentNesting.IsInPage(open))
        {
            return;
        }

        // The warning names a select, not the TbSelectBase that each kind of select shares.
        var names = hosts.Select(host => host.Name.EndsWith("Base", StringComparison.Ordinal)
            ? host.Name.Substring(0, host.Name.Length - "Base".Length) : host.Name);
        context.ReportDiagnostic(Diagnostic.Create(Rules.OutsideItsParent, usage.Location, usage.Component.Name,
            string.Join(" or ", names)));
    }

    // An item whose value can't be its list's type. The nearest list around it is the one it joins,
    // unless a component from outside Trailblazor comes first, which may put it in another.
    private static void CheckItemType(OperationAnalysisContext context, IInvocationOperation open,
        ComponentUsage usage, (INamedTypeSymbol Item, INamedTypeSymbol List)[] listed)
    {
        var lists = listed.Where(entry =>
            SymbolEqualityComparer.Default.Equals(usage.Component.OriginalDefinition, entry.Item))
            .Select(entry => entry.List).ToList();
        if (lists.Count == 0 || ComponentNesting.Enclosing(open) is not { } enclosing)
        {
            return;
        }

        foreach (var owner in enclosing.TakeWhile(owner =>
            IsTrailblazors(owner)))
        {
            if (lists.Any(list => InheritsFrom(owner, list)))
            {
                var item = NonNullable(ComponentNesting.Resolved(usage.Component, open).TypeArguments[0]);
                var held = NonNullable(owner.TypeArguments[0]);
                usage.Parameters.TryGetValue("Value", out var value);
                if (!Fits(context.Compilation, item, held)
                    && !(IsNumber(item) && IsNumber(held) && HoldsExactly(held, value.Value)))
                {
                    context.ReportDiagnostic(Diagnostic.Create(Rules.ItemTypeMismatch, usage.Location,
                        usage.Component.Name, Shown(item), owner.Name, Shown(held)));
                }

                return;
            }
        }
    }

    private static void CheckSliderType(OperationAnalysisContext context, IInvocationOperation open,
        ComponentUsage usage, INamedTypeSymbol[] sliders)
    {
        // An app's own slider may take other type parameters, so only the library's sliders are checked.
        if (!sliders.Contains(usage.Component.OriginalDefinition, SymbolEqualityComparer.Default))
        {
            return;
        }

        var type = NonNullable(ComponentNesting.Resolved(usage.Component, open).TypeArguments[0]);
        if (type is not ITypeParameterSymbol and not IErrorTypeSymbol && !IsNumber(type))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.SliderNotANumber, usage.Location, usage.Component.Name,
                Shown(type)));
        }
    }

    // A call such as GetColor(), a member path such as _model.Name, or a field such as _title.
    private static readonly Regex CodeShape =
        new(@"^(?<first>[A-Za-z_]\w*)(?<path>(\.[A-Za-z_]\w*)*)(?<call>\(.*\))?$", RegexOptions.CultureInvariant);

    // Markup text given to a string parameter that's almost certainly meant as code, such as Value="GetColor()":
    // shaped like code, and naming a value or a method the page can see. Razor maps a value written in C#, such as
    // @("GetColor()"), back to the .razor file but leaves markup text unmapped, so a C# string literal isn't reported.
    private static void CheckCodeAsText(OperationAnalysisContext context, IInvocationOperation open,
        ComponentUsage usage)
    {
        if (!IsTrailblazors(usage.Component))
        {
            return;
        }

        var component = ComponentNesting.Resolved(usage.Component, open);
        foreach (var parameter in usage.Parameters)
        {
            if (Property(component, parameter.Key)?.Type.SpecialType == SpecialType.System_String
                && Unwrap(parameter.Value.Value) is { ConstantValue: { HasValue: true, Value: string text } } value
                && !value.Syntax.GetLocation().GetMappedLineSpan().HasMappedPath
                && CodeShape.Match(text) is { Success: true } shape
                && (shape.Groups["path"].Length > 0 || shape.Groups["call"].Success || text[0] == '_')
                && Binds(value, text))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rules.CodeAsText, parameter.Value.Location,
                    usage.Component.Name, parameter.Key, text));
            }
        }
    }

    // Whether the text, read as C# where the page wrote it, names a value or a method. A file name such as Program.cs
    // or App.razor starts with a type the page sees but names nothing, and "Size(cm)" doesn't call the Size enum.
    private static bool Binds(IOperation value, string text)
    {
        var bound = value.SemanticModel!.GetSpeculativeSymbolInfo(value.Syntax.SpanStart,
            SyntaxFactory.ParseExpression(text), SpeculativeBindingOption.BindAsExpression);
        var symbols = bound.Symbol is { } symbol ? [symbol] : bound.CandidateSymbols;
        return symbols.Any(found =>
            found is IMethodSymbol or IFieldSymbol or IPropertySymbol or ILocalSymbol or IParameterSymbol);
    }

    // Repeats the checks the tree view makes as it renders, in the same order, for the parameters set in markup.
    private static void CheckTreeSetup(OperationAnalysisContext context, IInvocationOperation open,
        ComponentUsage usage, INamedTypeSymbol? treeView)
    {
        if (!SymbolEqualityComparer.Default.Equals(usage.Component.OriginalDefinition, treeView))
        {
            return;
        }

        bool Set(string name) => IsGiven(usage, name);
        if (Set("ChildContent") && (Set("Items") || Set("ChildrenSelector") || Set("ParentKeySelector")
            || Set("LoadChildren")))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.TreeSetup, usage.Location,
                "takes Items or TbTreeItems, not both"));
            return;
        }

        if (Set("ParentKeySelector") && (Set("ChildrenSelector") || Set("LoadChildren")))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.TreeSetup, usage.Parameters["ParentKeySelector"].Location,
                "takes a ParentKeySelector or a ChildrenSelector and LoadChildren, not both"));
            return;
        }

        if (Set("ChildContent") && IsOn(usage, "Virtualize"))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.TreeSetup, usage.Parameters["Virtualize"].Location,
                "virtualizes only Items, since TbTreeItems draw their rows where they are written"));
            return;
        }

        // Splatted attributes may hold the KeySelector.
        if (!usage.Has("KeySelector") && !usage.HasSplattedAttributes
            && !AreOwnKeys(context.Compilation, ComponentNesting.Resolved(usage.Component, open)))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.TreeSetup, usage.Location,
                "needs a KeySelector when its items aren't their own keys"));
        }
    }

    // Repeats the checks the data grid makes as it renders, in the same order, for the parameters set in markup. A grid
    // with splatted attributes may get its Height from them.
    private static void CheckGridSetup(OperationAnalysisContext context, ComponentUsage usage,
        INamedTypeSymbol? dataGrid)
    {
        if (!SymbolEqualityComparer.Default.Equals(usage.Component.OriginalDefinition, dataGrid))
        {
            return;
        }

        bool Set(string name) => IsGiven(usage, name);
        var virtualizes = IsOn(usage, "Virtualize");
        var tree = Set("ChildrenSelector") ? "ChildrenSelector" : Set("LoadChildren") ? "LoadChildren" : null;
        var (parameter, problem) =
            Set("Items") && Set("DataProvider") ? ("DataProvider", "takes Items or a DataProvider, not both")
            : Set("Items") && Set("AllMatching")
                ? ("AllMatching", "with Items can't use AllMatching; set SelectAllPages to select every matching row " +
                    "into SelectedItems")
            : Set("DataProvider") && IsOn(usage, "SelectAllPages")
                ? ("SelectAllPages", "with a DataProvider can't use SelectAllPages, since its rows aren't all " +
                    "loaded; bind AllMatching")
            : Set("DataProvider") && Set("ExpandedGroupLevels")
                ? ("ExpandedGroupLevels", "with a DataProvider can't use ExpandedGroupLevels, since each group's " +
                    "rows load as it opens")
            : Set("ChildrenSelector") && Set("LoadChildren")
                ? ("LoadChildren", "takes a ChildrenSelector or LoadChildren, not both")
            : tree is not null && (Set("Groups") || Set("OnMove"))
                ? (tree, $"with a {tree} can't group its rows or move them")
            : Set("ChildrenSelector") && Set("DataProvider")
                ? ("ChildrenSelector", "with a ChildrenSelector takes its rows from Items; with a DataProvider, load " +
                    "each row's children with LoadChildren")
            : tree is not null && !Set("DataProvider") && Set("PageSize")
                ? (tree, $"with a {tree} can't split Items into pages; set Virtualize to show many rows, or take the " +
                    "top rows from a DataProvider")
            : (virtualizes || IsOn(usage, "VirtualizeColumns")) && Set("StackBelow")
                && Unwrap(usage.Parameters["StackBelow"].Value)?.ConstantValue is not { HasValue: true, Value: 0 }
                ? ("StackBelow", "that virtualizes its rows or columns can't stack its rows")
            : virtualizes && Set("DetailTemplate")
                ? ("DetailTemplate", "that virtualizes its rows can't have a DetailTemplate; open each row's " +
                    "details in a TbDrawer, as the data grid page's \"Details of virtual rows\" example does")
            : virtualizes && (Set("PageSize") || !usage.Has("Height") && !IsOn(usage, "Fill")
                && !usage.HasSplattedAttributes)
                ? ("Virtualize", "that virtualizes its rows needs a Height or Fill, and no PageSize")
            : (null, null);
        if (problem is not null)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.GridSetup, usage.Parameters[parameter!].Location,
                problem));
        }
    }

    // ChildrenSelector and LoadChildren turn on cell navigation, a DetailTemplate puts a button in each row, and
    // RowAttributes may make the rows take focus.
    private static readonly string[] OtherWaysToClickARow =
        ["ChildrenSelector", "LoadChildren", "DetailTemplate", "RowAttributes"];

    // Enter clicks a row only with cell navigation, which CellSelection, a tree's rows and an editable column turn on
    // too. Splatted attributes may hold any of these parameters.
    private static void CheckRowClick(OperationAnalysisContext context, ComponentUsage usage, KnownTypes types,
        ImmutableDictionary<string, AdditionalText> razorFiles)
    {
        if (SymbolEqualityComparer.Default.Equals(usage.Component.OriginalDefinition, types.DataGrid)
            && IsGiven(usage, "OnRowClick") && !IsOn(usage, "CellNavigation") && !IsOn(usage, "CellSelection")
            && !OtherWaysToClickARow.Any(usage.Has) && !usage.HasSplattedAttributes
            && MarkupContent.HoldsNoControl(usage, types.DisplayOnly, razorFiles, context.CancellationToken))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.PointerOnlyRows,
                usage.Parameters["OnRowClick"].Location, usage.Component.Name));
        }
    }

    // With Open, the app shows the tooltip itself. Splatted attributes may hold Open, Focusable or
    // a tabindex.
    private static void CheckTooltipTrigger(OperationAnalysisContext context, ComponentUsage usage, KnownTypes types,
        ImmutableDictionary<string, AdditionalText> razorFiles)
    {
        if (SymbolEqualityComparer.Default.Equals(usage.Component, types.Tooltip) && usage.Has("ChildContent")
            && !IsOn(usage, "Focusable") && !usage.Has("tabindex") && !usage.Has("Open")
            && !usage.HasSplattedAttributes
            && MarkupContent.HoldsNoControl(usage, types.DisplayOnly, razorFiles, context.CancellationToken))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.PointerOnlyTooltip, usage.Location,
                usage.Component.Name));
        }
    }

    // A key or metadata that may be null as the page runs counts as written. Splatted attributes may hold
    // PrerenderJson.
    private static void CheckPrerenderJson(OperationAnalysisContext context, ComponentUsage usage, KnownTypes types)
    {
        bool Written(string name) => usage.Parameters.TryGetValue(name, out var parameter)
            && Unwrap(parameter.Value)?.ConstantValue is not { HasValue: true, Value: null };
        var component = usage.Component.OriginalDefinition;
        if ((SymbolEqualityComparer.Default.Equals(component, types.DataGrid)
                || SymbolEqualityComparer.Default.Equals(component, types.TreeView)
                || SymbolEqualityComparer.Default.Equals(component, types.Scheduler))
            && Written("PrerenderKey") && !Written("PrerenderJson") && !usage.HasSplattedAttributes)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.PrerenderByReflection,
                usage.Parameters["PrerenderKey"].Location, usage.Component.Name));
        }
    }

    // Repeats the hotkey's own check of keys written as text, and then looks for keys that aren't the page's to use.
    // Splatted attributes may hold AllowCharacterKey.
    private static void CheckHotkeyKeys(OperationAnalysisContext context, ComponentUsage usage,
        INamedTypeSymbol? hotkey)
    {
        if (!SymbolEqualityComparer.Default.Equals(usage.Component, hotkey)
            || !usage.Parameters.TryGetValue("Keys", out var keys)
            || Unwrap(keys.Value)?.ConstantValue is not { HasValue: true, Value: string text })
        {
            return;
        }

        var problem = !HotkeyKeys.IsReadable(text) ? "can't be read: end each alternate with one key, after any of " +
                "Mod, Ctrl, Alt, Shift and Meta, as in \"Mod+S\", and separate alternates with spaces"
            : HotkeyKeys.IsCharacterKey(text) && !IsOn(usage, "AllowCharacterKey") && !usage.HasSplattedAttributes
                ? "are a key people type, with no Mod, Ctrl, Alt or Meta. Set AllowCharacterKey, and let people turn " +
                    "the hotkey off."
            : null;
        if (problem is not null)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.HotkeyKeys, keys.Location, text, problem));
            return;
        }

        foreach (var chord in HotkeyKeys.KeptByTheBrowser(text))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.KeysKeptByTheBrowser, keys.Location, chord));
        }

        foreach (var (chord, reason) in HotkeyKeys.Clashes(text))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.ClashingKeys, keys.Location, chord, reason));
        }
    }

    // OnSubmit takes the place of the form's own check, which is what raises OnValidSubmit and OnInvalidSubmit.
    private static void CheckSubmitHandlers(OperationAnalysisContext context, ComponentUsage usage,
        INamedTypeSymbol? form)
    {
        if (!SymbolEqualityComparer.Default.Equals(usage.Component, form) || !IsGiven(usage, "OnSubmit"))
        {
            return;
        }

        var others = new[] { "OnValidSubmit", "OnInvalidSubmit" }.Where(name => IsGiven(usage, name)).ToList();
        if (others.Count > 0)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.SubmitHandlers, usage.Parameters["OnSubmit"].Location,
                string.Join(" and ", others)));
        }
    }

    private static void CheckTelemetryName(OperationAnalysisContext context, ComponentUsage usage)
    {
        if (IsTrailblazors(usage.Component)
            && usage.Parameters.TryGetValue("TelemetryName", out var name) && IsBuiltFromData(name.Value))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.TelemetryNameFromData, name.Location,
                usage.Component.Name));
        }
    }

    // A name that isn't a constant, a choice among constants, or text whose only values are enums or bools, which
    // have few values each. A parameter, or another TelemetryName, passed along carries a name set elsewhere.
    private static bool IsBuiltFromData(IOperation? value) => Unwrap(value) switch
    {
        null or { ConstantValue.HasValue: true } => false,
        IConditionalOperation choice => IsBuiltFromData(choice.WhenTrue) || IsBuiltFromData(choice.WhenFalse),
        ICoalesceOperation choice => IsBuiltFromData(choice.Value) || IsBuiltFromData(choice.WhenNull),
        IConditionalAccessOperation access => IsBuiltFromData(access.WhenNotNull),
        ISwitchExpressionOperation choice => choice.Arms.Any(arm => IsBuiltFromData(arm.Value)),
        IInterpolatedStringOperation text =>
            text.Parts.OfType<IInterpolationOperation>().Any(hole => IsDataInText(hole.Expression)),
        IBinaryOperation { OperatorKind: BinaryOperatorKind.Add } join =>
            IsDataInText(join.LeftOperand) || IsDataInText(join.RightOperand),
        var other => !IsPassedAlong(other),
    };

    // Razor maps no unmatched attribute's name back to the page, so this points at the component.
    private static void CheckRenamed(OperationAnalysisContext context, ComponentUsage usage,
        (INamedTypeSymbol Type, string Old, string New)[] renamed)
    {
        foreach (var name in usage.Parameters.Keys.Where(name => ParameterNamed(usage.Component, name) is null))
        {
            if (RenameOf(usage.Component, name, renamed) is { } rename)
            {
                context.ReportDiagnostic(Diagnostic.Create(Rules.RenamedParameter, usage.Location,
                    usage.Component.Name, name, rename));
            }
        }
    }

    private static string? RenameOf(INamedTypeSymbol component, string name,
        (INamedTypeSymbol Type, string Old, string New)[] renamed) =>
        renamed.FirstOrDefault(entry => InheritsFrom(component, entry.Type)
            && string.Equals(entry.Old, name, StringComparison.OrdinalIgnoreCase)).New;

    // An attribute on a Trailblazor component that names none of its parameters. A renamed parameter, and a name
    // shaped like a type parameter on a generic component, have rules of their own. On any component, a name with a
    // quote, bracket or semicolon is the rest of an attribute cut short by a quote; the other names may be leftovers
    // too, so none gets TB018.
    private static void CheckUnknownAttributes(OperationAnalysisContext context, ComponentUsage usage,
        (INamedTypeSymbol Type, string Old, string New)[] renamed, ImmutableDictionary<string, AdditionalText> razorFiles)
    {
        var component = usage.Component;
        if (usage.Parameters.Keys.FirstOrDefault(name => name.IndexOfAny(NotInAttributeNames) >= 0) is { } leftover)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.QuotesEndEarly, usage.Location, component.Name,
                leftover));
            return;
        }

        if (!IsTrailblazors(component))
        {
            return;
        }

        var takesOthers = TakesOtherAttributes(component);
        string? patterns = null;
        foreach (var name in usage.Parameters.Keys.Where(name => ParameterNamed(component, name) is null
            && RenameOf(component, name, renamed) is null
            && !(component.OriginalDefinition.TypeParameters.Length > 0 && IsTypeParameterName(name))))
        {
            if (takesOthers && HtmlAttributes.IsKnown(name, patterns ??= AppPatterns(context, razorFiles) ?? ""))
            {
                continue;
            }

            var problem = takesOthers ? $", and {name} isn't an HTML attribute, so it does nothing."
                : " and takes no other attributes, so it throws as it renders.";
            context.ReportDiagnostic(Diagnostic.Create(Rules.UnknownAttribute, usage.Location, component.Name, name,
                problem));
        }
    }

    private static readonly char[] NotInAttributeNames = ['"', '\'', '(', ')', '{', '}', '[', ']', ';'];

    // Razor builds an element as OpenElement, then its attributes, then what it holds. Its attribute names aren't
    // mapped to the .razor file, but a value written in C# is, on its own line. That C# is read from the syntax, since
    // an AddAttribute call holding a cut-short value doesn't compile and so isn't an invocation.
    private static void CheckElementAttributes(OperationAnalysisContext context, IInvocationOperation open)
    {
        if (open.Arguments.Length < 2 || open.Arguments[1].Value.ConstantValue.Value is not string element
            || open.Parent is not IExpressionStatementOperation statement
            || statement.Parent is not IBlockOperation block)
        {
            return;
        }

        var builder = ComponentUsage.Builder(open);
        // The cut-short attribute comes just before its leftover, so the last C# seen is on its line.
        Location? mapped = null;
        for (var i = block.Operations.IndexOf(statement) + 1; i < block.Operations.Length; i++)
        {
            if (block.Operations[i].Syntax is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax
                { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "AddAttribute" } } attribute })
            {
                mapped = attribute.ArgumentList.Arguments.Skip(2).SelectMany(value => value.DescendantNodes())
                    .Select(node => node.GetLocation())
                    .FirstOrDefault(location => location.GetMappedLineSpan().HasMappedPath) ?? mapped;
            }

            if (block.Operations[i] is not IExpressionStatementOperation { Operation: IInvocationOperation call }
                || !SymbolEqualityComparer.Default.Equals(ComponentUsage.Builder(call), builder))
            {
                continue;
            }

            if (call.TargetMethod.Name != "AddAttribute")
            {
                if (ElementSetup.Contains(call.TargetMethod.Name))
                {
                    continue;
                }

                break;
            }

            if (call.Arguments.Length >= 2 && call.Arguments[1].Value.ConstantValue.Value is string name
                && name.IndexOfAny(NotInAttributeNames) >= 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(Rules.QuotesEndEarly, mapped ?? open.Syntax.GetLocation(),
                    $"<{element}>", name));
                return;
            }
        }
    }

    // What Razor writes between an element's OpenElement and its content, besides its attributes. The event modifiers,
    // such as @onclick:preventDefault, are extension methods that take the builder as an argument, not calls on it, so
    // the walk skips them anyway.
    private static readonly string[] ElementSetup =
        ["AddMultipleAttributes", "SetKey", "AddElementReferenceCapture", "SetUpdatesAttributeName"];

    // A component with a parameter that captures unmatched values passes other attributes on to its element.
    private static bool TakesOtherAttributes(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMembers().OfType<IPropertySymbol>().Any(property => property.GetAttributes().Any(attribute =>
                attribute.AttributeClass?.ToDisplayString() == "Microsoft.AspNetCore.Components.ParameterAttribute"
                && attribute.NamedArguments.Any(argument =>
                    argument is { Key: "CaptureUnmatchedValues", Value.Value: true }))))
            {
                return true;
            }
        }

        return false;
    }

    // The app's patterns, set for the .razor file in .editorconfig, else for the generated code or the project.
    private static string? AppPatterns(OperationAnalysisContext context,
        ImmutableDictionary<string, AdditionalText> razorFiles)
    {
        var options = context.Options.AnalyzerConfigOptionsProvider;
        var tree = context.Operation.Syntax.SyntaxTree;
        var key = HtmlAttributes.AppPatternsKey;
        if (RazorTag.RazorPath(tree, context.CancellationToken) is { } path && razorFiles.TryGetValue(path, out var page)
            && options.GetOptions(page).TryGetValue(key, out var patterns))
        {
            return patterns;
        }

        return options.GetOptions(tree).TryGetValue(key, out patterns)
            || options.GlobalOptions.TryGetValue(key, out patterns) ? patterns : null;
    }

    private static bool IsDataInText(IOperation part) =>
        Unwrap(part)?.Type is { } type && NonNullable(type) is not { TypeKind: TypeKind.Enum }
            and not { SpecialType: SpecialType.System_Boolean } && IsBuiltFromData(part);

    private static bool IsPassedAlong(IOperation? value) =>
        value is IPropertyReferenceOperation { Property: var property }
        && (IsParameter(property) || property.Name == "TelemetryName");

    // OpenOnFocus on a list the page already has is there so people can pick without typing, which is a select's
    // job. A select has no Search, FreeText, OnTextChanged, Columns or MinCharacters, and splatted attributes may hold
    // any of them.
    private static void CheckKnownList(OperationAnalysisContext context, ComponentUsage usage,
        INamedTypeSymbol? autocomplete)
    {
        if (SymbolEqualityComparer.Default.Equals(usage.Component.OriginalDefinition, autocomplete)
            && usage.Parameters.TryGetValue("OpenOnFocus", out var opens)
            && Unwrap(opens.Value)?.ConstantValue is { HasValue: true, Value: true }
            && usage.Parameters.TryGetValue("Items", out var items) && IsSurelySet(items.Value)
            && !usage.Has("Search") && !IsOn(usage, "FreeText") && !usage.Has("OnTextChanged")
            && !usage.Has("Columns") && !WaitsForCharacters(usage) && !usage.HasSplattedAttributes)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.KnownListAutocomplete, opens.Location,
                usage.Component.Name));
        }
    }

    // A tree view or a tree select whose items are their own keys, of a class that compares by reference. A tree
    // written with TbTreeItems is left out, since its values are written in the markup, and so is one with splatted
    // attributes, which may hold the KeySelector. An app's own tree may take other type parameters, so only the
    // library's trees are checked.
    private static void CheckReferenceKeys(OperationAnalysisContext context, IInvocationOperation open,
        ComponentUsage usage, KnownTypes types)
    {
        if (!types.KeyedTrees.Contains(usage.Component.OriginalDefinition, SymbolEqualityComparer.Default)
            || usage.Has("KeySelector") || usage.Has("ChildContent") || usage.HasSplattedAttributes)
        {
            return;
        }

        var tree = ComponentNesting.Resolved(usage.Component, open);
        if (SymbolEqualityComparer.Default.Equals(tree.TypeArguments[0], tree.TypeArguments[1])
            && ComparesByReference(tree.TypeArguments[0]))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.ReferenceKeys, usage.Location, usage.Component.Name));
        }
    }

    // A class that keeps object's Equals or its GetHashCode, both of which a record and a string override: a tree
    // finds a key by its hash and then by Equals. What an object holds isn't known, so object isn't counted.
    private static bool ComparesByReference(ITypeSymbol type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Class, SpecialType: not SpecialType.System_Object }
        && !(Overrides(type, "Equals") && Overrides(type, "GetHashCode"));

    private static bool Overrides(ITypeSymbol type, string method)
    {
        for (var current = type; current is { SpecialType: not SpecialType.System_Object }; current = current.BaseType)
        {
            if (current.GetMembers(method).OfType<IMethodSymbol>().Any(found => found.IsOverride))
            {
                return true;
            }
        }

        return false;
    }

    private static bool WaitsForCharacters(ComponentUsage usage) =>
        usage.Parameters.TryGetValue("MinCharacters", out var least)
        && !(Unwrap(least.Value)?.ConstantValue is { HasValue: true, Value: 0 });

    private static bool IsGiven(ComponentUsage usage, string name) =>
        usage.Parameters.TryGetValue(name, out var parameter) && IsSurelySet(parameter.Value);

    // Whether markup surely gives the parameter a value. A component's own parameter passed along, or a ?: choice,
    // may be null as the page runs, and the tree view's checks treat null as not given.
    private static bool IsSurelySet(IOperation? value) => Unwrap(value) switch
    {
        null => true,
        { ConstantValue: { HasValue: true, Value: null } } => false,
        IConditionalOperation => false,
        IPropertyReferenceOperation { Property: var property } => !IsParameter(property),
        _ => true,
    };

    private static bool IsParameter(IPropertySymbol property) => property.GetAttributes().Any(attribute =>
        attribute.AttributeClass?.ToDisplayString() == "Microsoft.AspNetCore.Components.ParameterAttribute");

    // Whether each item can be its own key, as the tree view checks with TKey.IsAssignableFrom(TItem).
    private static bool AreOwnKeys(Compilation compilation, INamedTypeSymbol tree)
    {
        var (item, key) = (tree.TypeArguments[0], tree.TypeArguments[1]);
        if (item is ITypeParameterSymbol or IErrorTypeSymbol || key is ITypeParameterSymbol or IErrorTypeSymbol)
        {
            return true;
        }

        var conversion = compilation.ClassifyConversion(item, key);
        return conversion.IsIdentity || (conversion.IsImplicit && (conversion.IsReference || conversion.IsBoxing));
    }

    private static bool IsNumber(ITypeSymbol type) => type.SpecialType is SpecialType.System_SByte
        or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16 or SpecialType.System_Int32
        or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64
        or SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal;

    // A value of one type can be the other at run time: the same type, or one a cast could reach without changing it.
    // A type known only as the page runs could be anything.
    private static bool Fits(Compilation compilation, ITypeSymbol item, ITypeSymbol held)
    {
        if (item is ITypeParameterSymbol or IErrorTypeSymbol || held is ITypeParameterSymbol or IErrorTypeSymbol)
        {
            return true;
        }

        var conversion = compilation.ClassifyConversion(item, held);
        return conversion.IsIdentity || conversion.IsReference || conversion.IsBoxing || conversion.IsUnboxing;
    }

    // Whether the list's type holds the number written in the page, which the list then converts. A number known only
    // as the page runs may fit, and so may one between decimal and a floating type, as .NET versions convert those
    // differently and the compiler may run on another version than the page.
    private static bool HoldsExactly(ITypeSymbol held, IOperation? value)
    {
        if (Unwrap(value)?.ConstantValue.Value is not { } number)
        {
            return true;
        }

        var written = Type.GetTypeCode(number.GetType());
        var type = (TypeCode)Enum.Parse(typeof(TypeCode), held.Name);
        if (written is < TypeCode.SByte or > TypeCode.Decimal
            || written == TypeCode.Decimal && type is TypeCode.Single or TypeCode.Double
            || type == TypeCode.Decimal && written is TypeCode.Single or TypeCode.Double)
        {
            return true;
        }

        try
        {
            var converted = Convert.ChangeType(number, type, CultureInfo.InvariantCulture);
            return number.Equals(Convert.ChangeType(converted, written, CultureInfo.InvariantCulture));
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    private static ITypeSymbol NonNullable(ITypeSymbol type) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
            ? nullable.TypeArguments[0] : type;

    private static string Shown(ITypeSymbol type) => type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
        .ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

    private static bool IsTypeParameterName(string name) =>
        name.Length > 0 && name[0] == 'T' && (name.Length == 1 || char.IsUpper(name[1]))
        && name.All(char.IsLetterOrDigit);

    // A name that's missing, or given only as blank text. A missing [EditorRequired] parameter is left to Razor's own
    // warning, so the same mistake isn't reported twice.
    private static void CheckName(OperationAnalysisContext context, ComponentUsage usage, string[] names,
        DiagnosticDescriptor rule, params object[] messageArgs)
    {
        if (usage.HasSplattedAttributes)
        {
            return;
        }

        var given = names.Where(usage.Has).ToArray();
        if (given.Length == 0)
        {
            if (!names.Any(name => Property(usage.Component, name) is { } property && IsEditorRequired(property)))
            {
                context.ReportDiagnostic(Diagnostic.Create(rule, usage.Location, messageArgs));
            }
        }
        else if (given.All(name => IsBlank(usage.Parameters[name].Value)))
        {
            context.ReportDiagnostic(Diagnostic.Create(rule, usage.Parameters[given[0]].Location, messageArgs));
        }
    }

    // A parameter of the component's own that's set, and not to false. An attribute it doesn't take does nothing.
    internal static bool IsOn(ComponentUsage usage, string name) =>
        Property(usage.Component, name) is not null && usage.Parameters.TryGetValue(name, out var parameter)
        && !(Unwrap(parameter.Value)?.ConstantValue is { HasValue: true, Value: false });

    // A null title gives way to the content's DefaultTitle; a dynamic dialog's content is checked as it opens.
    private static bool TakesDefaultTitle(IInvocationOperation invocation, IArgumentOperation title)
    {
        if (Unwrap(title.Value)?.ConstantValue.Value is not null)
        {
            return false;
        }

        var method = invocation.TargetMethod;
        if (method.TypeParameters.FirstOrDefault(type => type.Name == "TDialog") is not { } dialog)
        {
            return method.Name.StartsWith("ShowDynamic", StringComparison.Ordinal);
        }

        // A dialog type that is itself a type parameter is known only as it opens, so it's checked then.
        if (method.TypeArguments[dialog.Ordinal] is ITypeParameterSymbol)
        {
            return true;
        }

        for (var type = method.TypeArguments[dialog.Ordinal]; type is not null; type = type.BaseType)
        {
            if (type.GetMembers("DefaultTitle").OfType<IPropertySymbol>().Any(property => property.IsOverride))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsBlank(IOperation? value) =>
        Unwrap(value)?.ConstantValue is { HasValue: true } constant
        && (constant.Value is null || constant.Value is string text && string.IsNullOrWhiteSpace(text));

    // The value as written in markup, looking through conversions, Razor's type checks, the EventCallback.Factory call
    // that wraps an EventCallback passed along, and the parameters of its type-inference helpers, which receive the
    // markup's values from a call elsewhere in the page.
    internal static IOperation? Unwrap(IOperation? value) => value switch
    {
        IConversionOperation conversion => Unwrap(conversion.Operand),
        IInvocationOperation { TargetMethod.Name: "TypeCheck", Arguments.Length: 1 } check =>
            Unwrap(check.Arguments[0].Value),
        IInvocationOperation
        {
            TargetMethod: { Name: "Create", ContainingType.Name: "EventCallbackFactory" }, Arguments.Length: 2,
        } create when create.Arguments[1].Parameter?.Type.Name == "EventCallback" => Unwrap(create.Arguments[1].Value),
        IParameterReferenceOperation
        {
            Parameter.ContainingSymbol: IMethodSymbol { ContainingType.Name: "TypeInference" },
        } reference => Unwrap(ArgumentAtCall(reference)),
        _ => value,
    };

    private static IOperation? ArgumentAtCall(IParameterReferenceOperation reference) =>
        ComponentNesting.CallTo(reference)?.Arguments
            .FirstOrDefault(argument => argument.Parameter?.Ordinal == reference.Parameter.Ordinal)?.Value;

    private static (INamedTypeSymbol, INamedTypeSymbol)[] Pairs(Compilation compilation,
        (string, string)[] table) =>
        table.Select(entry => (compilation.GetTypeByMetadataName(entry.Item1),
                compilation.GetTypeByMetadataName(entry.Item2)))
            .Where(entry => entry.Item1 is not null && entry.Item2 is not null)
            .Select(entry => (entry.Item1!, entry.Item2!)).ToArray();

    private static (INamedTypeSymbol Type, string[] Names)[] Resolve(Compilation compilation,
        (string Type, string[] Names)[] table) =>
        table.Select(entry => (Type: compilation.GetTypeByMetadataName(entry.Type), entry.Names))
            .Where(entry => entry.Type is not null).Select(entry => (entry.Type!, entry.Names)).ToArray();

    private static bool InheritsFrom(INamedTypeSymbol type, INamedTypeSymbol? baseType)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, baseType))
            {
                return true;
            }
        }

        return false;
    }

    private static IPropertySymbol? Property(INamedTypeSymbol type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault() is { } property)
            {
                return property;
            }
        }

        return null;
    }

    // Blazor matches an attribute to a parameter by name, ignoring case.
    private static IPropertySymbol? ParameterNamed(INamedTypeSymbol type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMembers().OfType<IPropertySymbol>().FirstOrDefault(property => IsParameter(property)
                && string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) is { } parameter)
            {
                return parameter;
            }
        }

        return null;
    }

    private static (INamedTypeSymbol, string, string)[] Renamed(Compilation compilation) =>
        Renames.All.Select(entry => (Type: compilation.GetTypeByMetadataName(entry.Type), entry.Old, entry.New))
            .Where(entry => entry.Type is not null).Select(entry => (entry.Type!, entry.Old, entry.New)).ToArray();

    private static bool IsEditorRequired(IPropertySymbol property) => property.GetAttributes().Any(attribute =>
        attribute.AttributeClass?.ToDisplayString() == "Microsoft.AspNetCore.Components.EditorRequiredAttribute");

    private sealed class KnownTypes(
        (INamedTypeSymbol Type, string[] Names)[] named, INamedTypeSymbol fieldBase,
        (INamedTypeSymbol Type, string[] Names)[] otherFields, INamedTypeSymbol? dialog,
        INamedTypeSymbol? dialogService, (INamedTypeSymbol Child, INamedTypeSymbol Host)[] hosted,
        (INamedTypeSymbol Item, INamedTypeSymbol List)[] listed, INamedTypeSymbol[] sliders,
        INamedTypeSymbol? treeView, INamedTypeSymbol[] labeled, INamedTypeSymbol? autocomplete,
        INamedTypeSymbol[] keyedTrees, INamedTypeSymbol? dataGrid, INamedTypeSymbol[] displayOnly,
        INamedTypeSymbol? hotkey, INamedTypeSymbol? form, INamedTypeSymbol? scheduler, INamedTypeSymbol? tooltip,
        (INamedTypeSymbol Type, string Old, string New)[] renamed)
    {
        public (INamedTypeSymbol Type, string[] Names)[] Named { get; } = named;

        public INamedTypeSymbol FieldBase { get; } = fieldBase;

        public (INamedTypeSymbol Type, string[] Names)[] OtherFields { get; } = otherFields;

        public INamedTypeSymbol? Dialog { get; } = dialog;

        public INamedTypeSymbol? DialogService { get; } = dialogService;

        public (INamedTypeSymbol Child, INamedTypeSymbol Host)[] Hosted { get; } = hosted;

        public (INamedTypeSymbol Item, INamedTypeSymbol List)[] Listed { get; } = listed;

        public INamedTypeSymbol[] Sliders { get; } = sliders;

        public INamedTypeSymbol? TreeView { get; } = treeView;

        public INamedTypeSymbol[] Labeled { get; } = labeled;

        public INamedTypeSymbol? Autocomplete { get; } = autocomplete;

        public INamedTypeSymbol[] KeyedTrees { get; } = keyedTrees;

        public INamedTypeSymbol? DataGrid { get; } = dataGrid;

        public INamedTypeSymbol[] DisplayOnly { get; } = displayOnly;

        public INamedTypeSymbol? Hotkey { get; } = hotkey;

        public INamedTypeSymbol? Form { get; } = form;

        public INamedTypeSymbol? Scheduler { get; } = scheduler;

        public INamedTypeSymbol? Tooltip { get; } = tooltip;

        public (INamedTypeSymbol Type, string Old, string New)[] Renamed { get; } = renamed;
    }
}
