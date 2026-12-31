using System.Linq.Expressions;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Trailblazor.Tests.Contract;

// Rules every public Trailblazor component must follow, checked against all of them by reflection.
public class ComponentContractTests : BunitContext
{
    // TbRoot, TbDialogTitle, TbDialogHeader, TbDialogHeaderActions and TbModelField render no element of their own,
    // TbStyles only a <link>, TbThemeHead only a <script>, TbPaletteStyle only a <style> with a nonce and
    // TbInteractiveMark only a hidden mark, which take no class or style; TbRadio, TbCheckboxItem, TbTab, TbOption,
    // TbToggleItem, TbSplitterPane, TbTreeItem, TbMenuRadioItem, TbDialogDescription, TbColumn, TbTemplateColumn,
    // TbActionColumn, TbColumnGroup, TbTableOfContentsItem, TbBreadcrumb, TbNavLink, TbNavGroup, TbStep,
    // TbCarouselSlide, TbDockPanel and TbRibbonTab only render inside their parent (see their parents' tests),
    // TbRowAction only inside a TbActionColumn,
    // TbTreeItemEnd only in a tree row's template, TbSmartPaste and TbValidationSummary only inside a TbForm,
    // TbDescriptionItem only inside a TbDescriptionList, TbLineSeries, TbAreaSeries, TbScatterSeries,
    // TbBarSeries, TbXAxis, TbYAxis, TbReferenceLine and TbReferenceBand only inside a TbChart, and TbGaugeRange
    // only inside a TbGauge or a TbLinearGauge.
    // TbHotkeyEntry renders nothing at all, TbLeaveGuard only Blazor's NavigationLock, TbMediaQuery only the app's
    // content, and TbErrorBoundary only the app's content until it catches an error (see TbErrorBoundaryTests).
    internal static readonly Type[] NotRenderedAlone =
    [
        typeof(TbRoot), typeof(TbStyles), typeof(TbThemeHead), typeof(TbPaletteStyle), typeof(TbInteractiveMark),
        typeof(TbRadio<>),
        typeof(TbCheckboxItem<>), typeof(TbTab), typeof(TbOption<>), typeof(TbToggleItem<>), typeof(TbSplitterPane),
        typeof(TbRibbonTab),
        typeof(TbTreeItem<>), typeof(TbMenuRadioItem<>), typeof(TbDialogDescription), typeof(TbColumn<,>),
        typeof(TbTemplateColumn<>), typeof(TbActionColumn<>), typeof(TbRowAction<>), typeof(TbDialogTitle),
        typeof(TbTableOfContentsItem), typeof(TbBreadcrumb), typeof(TbNavLink), typeof(TbNavGroup),
        typeof(TbStep), typeof(TbCarouselSlide), typeof(TbColumnGroup<>), typeof(TbModelField),
        typeof(TbDialogHeaderActions), typeof(TbDialogHeader), typeof(TbTreeItemEnd), typeof(TbSmartPaste),
        typeof(TbDockPanel), typeof(TbDescriptionItem), typeof(TbValidationSummary), typeof(TbLineSeries<>),
        typeof(TbBarSeries<>), typeof(TbXAxis), typeof(TbYAxis), typeof(TbAreaSeries<>),
        typeof(TbScatterSeries<>), typeof(TbGaugeRange), typeof(TbReferenceLine), typeof(TbReferenceBand),
        typeof(TbHotkeyEntry),
        typeof(TbLeaveGuard), typeof(TbMediaQuery), typeof(TbErrorBoundary),
    ];

    // Generic components, such as fields, are checked with string as their type argument unless listed here.
    private static readonly Dictionary<Type, Type> TypeArguments = new()
    {
        [typeof(TbNumberField<>)] = typeof(int), [typeof(TbCheckbox<>)] = typeof(bool),
        [typeof(TbSlider<>)] = typeof(int), [typeof(TbRangeSlider<>)] = typeof(int),
        [typeof(TbMultiSlider<>)] = typeof(int),
        [typeof(TbDateRangePicker<>)] = typeof(DateOnly), [typeof(TbCalendar<>)] = typeof(DateOnly),
        [typeof(TbRangeCalendar<>)] = typeof(DateOnly), [typeof(TbMultiCalendar<>)] = typeof(DateOnly),
        [typeof(TbDatePicker<>)] = typeof(DateOnly), [typeof(TbTimePicker<>)] = typeof(TimeOnly),
        [typeof(TbDateTimePicker<>)] = typeof(DateTime), [typeof(TbDurationField<>)] = typeof(TimeSpan),
    };

    // Components that render nothing until they are shown are checked shown; a popover, a popconfirm, a menu, a
    // tooltip, a progress, a toggle group, an avatar, a kbd, a virtual list, a tab, a column and a watermark get the
    // label, text, name, keys, items or title they need when they are given none. A hotkey's sample keys are a
    // character key, which it must allow, and a property grid gets an empty Fields list in place of a model. A chart
    // series gets a Name, which it needs unless it has a SplitBy, and a media query gets the query it needs.
    internal static readonly Dictionary<Type, (string Name, object Value)> Setup = new()
    {
        [typeof(TbOverlay)] = (nameof(TbOverlay.Open), true),
        [typeof(TbPopover)] = (nameof(TbPopover.Label), "Sample"),
        [typeof(TbPopconfirm)] = (nameof(TbPopconfirm.Label), "Sample"),
        [typeof(TbMenu)] = (nameof(TbMenu.Label), "Sample"),
        [typeof(TbToolbarButton)] = (nameof(TbToolbarButton.Label), "Sample"),
        [typeof(TbTooltip)] = (nameof(TbTooltip.Text), "Sample"),
        [typeof(TbProgress)] = (nameof(TbProgress.Label), "Sample"),
        [typeof(TbGauge)] = (nameof(TbGauge.Label), "Sample"),
        [typeof(TbLinearGauge)] = (nameof(TbLinearGauge.Label), "Sample"),
        [typeof(TbDescriptionItem)] = (nameof(TbDescriptionItem.Term), "Sample"),
        [typeof(TbLineSeries<string>)] = (nameof(TbLineSeries<string>.Name), "Sample"),
        [typeof(TbBarSeries<string>)] = (nameof(TbBarSeries<string>.Name), "Sample"),
        [typeof(TbAreaSeries<string>)] = (nameof(TbAreaSeries<string>.Name), "Sample"),
        [typeof(TbScatterSeries<string>)] = (nameof(TbScatterSeries<string>.Name), "Sample"),
        [typeof(TbToggleGroup<string>)] = (nameof(TbToggleGroup<string>.AriaLabel), "Sample"),
        [typeof(TbMultiToggleGroup<string>)] = (nameof(TbMultiToggleGroup<string>.AriaLabel), "Sample"),
        [typeof(TbDialog)] = (nameof(TbDialog.Open), true),
        [typeof(TbDrawer)] = (nameof(TbDrawer.Open), true),
        [typeof(TbLightbox)] = (nameof(TbLightbox.Open), true),
        [typeof(TbHotkeysHelp)] = (nameof(TbHotkeysHelp.Open), true),
        [typeof(TbTour)] = (nameof(TbTour.Open), true),
        [typeof(TbCommandPalette<string>)] = (nameof(TbCommandPalette<string>.Open), true),
        [typeof(TbAvatar)] = (nameof(TbAvatar.Name), "Sample"),
        [typeof(TbKbd)] = (nameof(TbKbd.Keys), "Ctrl+K"),
        [typeof(TbQrCode)] = (nameof(TbQrCode.Value), "Sample"),
        [typeof(TbBarcode)] = (nameof(TbBarcode.Value), "Sample"),
        [typeof(TbHotkey)] = (nameof(TbHotkey.AllowCharacterKey), true),
        [typeof(TbPropertyGrid<string>)] = (nameof(TbPropertyGrid<string>.Fields), Array.Empty<PropertyGridField>()),
        [typeof(TbVirtualList<string>)] = (nameof(TbVirtualList<string>.Items), Array.Empty<string>()),
        [typeof(TbTab)] = (nameof(TbTab.Text), "Sample"),
        [typeof(TbColumn<string, string>)] = (nameof(TbColumn<string, string>.Title), "Sample"),
        [typeof(TbTemplateColumn<string>)] = (nameof(TbTemplateColumn<string>.Title), "Sample"),
        [typeof(TbActionColumn<string>)] = (nameof(TbActionColumn<string>.Title), "Sample"),
        [typeof(TbRowAction<string>)] = (nameof(TbRowAction<string>.Label), "Sample"),
        [typeof(TbModelField)] = (nameof(TbModelField.Name), nameof(string.Length)),
        [typeof(TbWatermark)] = (nameof(TbWatermark.Text), "Sample"),
        [typeof(TbMediaQuery)] = (nameof(TbMediaQuery.Query), "(hover: none)"),
    };

    private readonly FakeTimeProvider _time = new();

    public ComponentContractTests()
    {
        Services.AddSingleton<TimeProvider>(_time);
        this.AddTrailblazor();
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
    }

    public static TheoryData<Type> Components => new(typeof(TbComponentBase).Assembly.GetExportedTypes()
        .Where(type => !type.IsAbstract && typeof(IComponent).IsAssignableFrom(type))
        .Except(NotRenderedAlone)
        .Select(type => Closed.TryGetValue(type, out var closed) ? closed
            : type.IsGenericTypeDefinition
                ? type.MakeGenericType([.. type.GetGenericArguments()
                    .Select(_ => TypeArguments.GetValueOrDefault(type, typeof(string)))])
                : type));

    // A component whose type arguments depend on each other, so one type can't stand in for all of them.
    private static readonly Dictionary<Type, Type> Closed = new()
    {
        [typeof(TbDialogContentHost<,>)] = typeof(TbDialogContentHost<SampleContent, string>),
    };

    internal sealed class SampleContent : TbDialogContent<string>;

    [Theory, MemberData(nameof(Components))]
    public async Task Render_ShouldCallNoScriptAndNameItsInput_WhenThePageIsStatic(Type component)
    {
        var values = ValueContractTests.BaseParameters(component);
        if (component.GetProperty("ValueExpression") is not null
            && component.GetProperty("Value")?.PropertyType is { } type
            && ContractRules.Samples(Nullable.GetUnderlyingType(type) ?? type) is { } samples)
        {
            values.TryAdd("Value", samples.First);
        }

        if (ValueContractTests.Content.TryGetValue(component, out var content))
        {
            values[content.Name] = content.Value;
        }

        var failures = await ContractRules.CheckStaticAsync(this, _time, component, values);
        if (PostsNothing.Contains(component))
        {
            Assert.Contains("a form there wouldn't post its value", Assert.Single(failures));
            return;
        }

        Assert.Empty(failures);
    }

    // Fields whose pages say that a static form posts nothing for them.
    private static readonly Type[] PostsNothing =
    [
        typeof(TbMultiTreeSelect<string, string>), typeof(TbRecurrenceEditor), typeof(TbRichTextEditor),
        typeof(TbSignaturePad), typeof(TbTransferList<string>), typeof(TbTreeSelect<string, string>),
    ];

    [Theory, MemberData(nameof(Components))]
    public void Render_ShouldPutClassStyleAndAttributesOnTheRootElement_WhenTheyArePassed(Type component)
    {
        var cut = Render(builder =>
        {
            builder.OpenComponent(0, component);
            builder.AddAttribute(1, nameof(TbComponentBase.Class), "contract-class");
            builder.AddAttribute(2, nameof(TbComponentBase.Style), "outline: 1px solid red");
            builder.AddAttribute(3, "id", "contract-id");
            builder.AddAttribute(4, "data-contract", "yes");
            if (Setup.TryGetValue(component, out var setup))
            {
                builder.AddAttribute(5, setup.Name, setup.Value);
            }

            AddRequiredParameters(builder, component, sequence: 6);
            builder.CloseComponent();
        });

        var root = cut.Nodes.OfType<IElement>().First();
        Assert.Contains("contract-class", root.ClassList);
        // On a static page, an option group is a plain <optgroup> with no class of its own.
        Assert.True(component == typeof(TbOptionGroup) || root.ClassList.Any(name => name.StartsWith("tb-")),
            $"{component.Name} lost its own class.");
        Assert.Contains("outline: 1px solid red", root.GetAttribute("style"));
        Assert.Equal("yes", root.GetAttribute("data-contract"));
        // An id names the part users act on: a field's control, unless it has two or is a group, or a trigger.
        var named = Assert.Single(cut.FindAll("#contract-id"));
        var field = typeof(IFormField).IsAssignableFrom(component);
        if (named != root)
        {
            Assert.True(field || component == typeof(TbMenu) || component == typeof(TbSpeedDial)
                || component == typeof(TbPopover) || component == typeof(TbPopconfirm),
                $"{component.Name} moved its id off its root.");
            Assert.Equal(field ? "input" : "trigger", named.GetAttribute("data-part"));
        }
    }

    public static TheoryData<Type> Fields =>
        new(Components.Select(row => row.Data).Where(typeof(IFormField).IsAssignableFrom));

    [Theory, MemberData(nameof(Fields))]
    public void Render_ShouldShowTheParentsErrorAndMarkTheFieldInvalid_WhenTheParentSetsOne(Type field)
    {
        var cut = Render(builder =>
        {
            builder.OpenComponent(0, field);
            builder.AddAttribute(1, nameof(TbTextField<string>.Error), "That name is taken.");
            AddRequiredParameters(builder, field, sequence: 2);
            builder.CloseComponent();
        });

        Assert.Equal("That name is taken.", cut.Find("[data-part=error]").TextContent.Trim());
        Assert.NotEmpty(cut.FindAll("[aria-invalid=true]"));
    }

    [Theory, MemberData(nameof(Fields))]
    public void Render_ShouldLookInvalidWithoutAMessage_WhenTheParentSetsInvalid(Type field)
    {
        var cut = Render(builder =>
        {
            builder.OpenComponent(0, field);
            builder.AddAttribute(1, nameof(TbTextField<string>.Invalid), true);
            AddRequiredParameters(builder, field, sequence: 2);
            builder.CloseComponent();
        });

        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.NotEmpty(cut.FindAll("[aria-invalid=true]"));
        Assert.Contains(cut.Nodes.OfType<IElement>().First().ClassList, name => name.EndsWith("--invalid"));
    }

    public static TheoryData<Type, bool> ComponentsStaticAndInteractive =>
        new(from row in Components from interactive in new[] { false, true } select (row.Data, interactive));

    // A strict Content Security Policy refuses <style> elements, inline scripts and inline handlers without a nonce, so
    // no component renders any; TbThemeHead's and TbPaletteStyle's styles take a nonce, and the default palette has no
    // style to write.
    [Theory, MemberData(nameof(ComponentsStaticAndInteractive))]
    public void Render_ShouldNeedNoInlineStyleElementOrHandler_WhenRendered(Type component, bool interactive)
    {
        if (interactive)
        {
            SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        }

        var cut = Render(builder =>
        {
            builder.OpenComponent(0, component);
            if (Setup.TryGetValue(component, out var setup))
            {
                builder.AddAttribute(1, setup.Name, setup.Value);
            }

            AddRequiredParameters(builder, component, sequence: 2);
            builder.CloseComponent();
        });

        Assert.Empty(cut.FindAll("style, script:not([src])"));
        Assert.Empty(cut.FindAll("*").SelectMany(element => element.Attributes)
            .Where(attribute => attribute.Name.StartsWith("on", StringComparison.Ordinal))
            .Select(attribute => attribute.Name));
    }

    [Theory, MemberData(nameof(ComponentsStaticAndInteractive))]
    public void Render_ShouldLeaveAriaDescribedByOff_WhenNothingDescribesAnElement(Type component, bool interactive)
    {
        if (interactive)
        {
            SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        }

        var cut = Render(builder =>
        {
            builder.OpenComponent(0, component);
            if (Setup.TryGetValue(component, out var setup))
            {
                builder.AddAttribute(1, setup.Name, setup.Value);
            }

            AddRequiredParameters(builder, component, sequence: 2);
            builder.CloseComponent();
        });

        Assert.Empty(cut.FindAll("[aria-describedby]")
            .Where(element => string.IsNullOrWhiteSpace(element.GetAttribute("aria-describedby")))
            .Select(element => element.OuterHtml));
    }

    public static TheoryData<Type, bool> FieldsStaticAndInteractive =>
        new(from row in Fields from interactive in new[] { false, true } select (row.Data, interactive));

    [Theory, MemberData(nameof(FieldsStaticAndInteractive))]
    public void Render_ShouldNameTheControlWithAHiddenLabel_WhenGivenOnlyAnAriaLabel(Type field, bool interactive)
    {
        if (interactive)
        {
            SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        }

        var cut = Render(builder =>
        {
            builder.OpenComponent(0, field);
            builder.AddAttribute(1, nameof(TbTextField<string>.AriaLabel), "Search trails");
            AddRequiredParameters(builder, field, sequence: 2);
            builder.CloseComponent();
        });

        var hidden = Assert.Single(cut.FindAll(".tb-visually-hidden"),
            part => part.TextContent.Trim().StartsWith("Search trails"));
        var names = hidden.TagName == "LEGEND"
            || (hidden.GetAttribute("for") is { } target && cut.FindAll($"[id='{target}']").Count > 0)
            || (hidden.Id is { Length: > 0 } id && cut.FindAll($"[aria-labelledby~='{id}']").Count > 0)
            || hidden.Closest("label")?.QuerySelector("input") is not null;
        Assert.True(names, $"The hidden label of {field.Name} names no control.");
        // A label with an id names each of the field's own parts, such as a range's thumbs and a popup list.
        if (hidden.Id is { Length: > 0 } labelId)
        {
            Assert.All(cut.FindAll("input[aria-labelledby], [role=combobox][aria-labelledby], "
                    + "[role=listbox][aria-labelledby], [role=group][aria-labelledby]"),
                part => Assert.Contains(labelId, part.GetAttribute("aria-labelledby")!.Split(' ')));
        }
    }

    [Theory, MemberData(nameof(Fields))]
    public async Task Focus_ShouldRaiseOnFocusAndOnBlurOnce_WhenFocusCrossesTheField(Type field)
    {
        var events = new List<string>();
        var cut = Render(builder =>
        {
            builder.OpenComponent(0, field);
            builder.AddAttribute(1, nameof(TbTextField<string>.OnFocus),
                EventCallback.Factory.Create<FocusEventArgs>(this, () => events.Add("focus")));
            builder.AddAttribute(2, nameof(TbTextField<string>.OnBlur),
                EventCallback.Factory.Create<FocusEventArgs>(this, () => events.Add("blur")));
            AddRequiredParameters(builder, field, sequence: 3);
            builder.CloseComponent();
        });

        var root = cut.Find("[data-tb-focus-root]");
        await root.TriggerEventAsync("ontbfocusenter", new FieldFocusEventArgs { CrossesField = true });
        await root.TriggerEventAsync("ontbfocusleave", new FieldFocusEventArgs { CrossesField = false });
        await root.TriggerEventAsync("ontbfocusleave", new FieldFocusEventArgs { CrossesField = true });

        Assert.Equal(["focus", "blur"], events);
    }

    [Theory, MemberData(nameof(Fields))]
    public async Task Leave_ShouldCheckTheFieldOnce_WhenItsFormValidatesOnBlur(Type field)
    {
        var context = new EditContext(new object());
        var checks = 0;
        context.OnFieldChanged += (_, _) => checks++;
        var cut = Render(builder =>
        {
            builder.OpenComponent<TbForm>(0);
            builder.AddComponentParameter(1, nameof(TbForm.EditContext), context);
            builder.AddComponentParameter(2, nameof(TbForm.ValidateOn), (ValidateOn?)ValidateOn.Blur);
            builder.AddComponentParameter(3, nameof(TbForm.ChildContent), (RenderFragment)(form =>
            {
                form.OpenComponent(0, field);
                AddRequiredParameters(form, field, sequence: 1);
                form.CloseComponent();
            }));
            builder.CloseComponent();
        });

        await cut.Find("[data-tb-leave]").TriggerEventAsync("ontbleave", EventArgs.Empty);
        await cut.Find("[data-tb-leave]").TriggerEventAsync("ontbleave", EventArgs.Empty);

        Assert.Equal(1, checks);
    }

    [Theory, MemberData(nameof(Fields))]
    public void Render_ShouldMarkOneControlForFocus_WhenAutoFocusIsSet(Type field)
    {
        // Fields are marked only on an interactive page; the browser focuses the mark as it appears.
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var cut = Render(builder =>
        {
            builder.OpenComponent(0, field);
            builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Trail");
            builder.AddAttribute(2, nameof(TbTextField<string>.AutoFocus), true);
            AddRequiredParameters(builder, field, sequence: 3);
            builder.CloseComponent();
        });

        Assert.Single(cut.FindAll("[data-tb-autofocus]"));
    }

    public static TheoryData<Type> BoxedFields => new(Components.Select(row => row.Data).Where(type =>
    {
        for (var parent = type.BaseType; parent is not null; parent = parent.BaseType)
        {
            if (parent.IsGenericType && parent.GetGenericTypeDefinition() == typeof(TbBoxedFieldBase<>))
            {
                return true;
            }
        }

        return false;
    }));

    [Theory, MemberData(nameof(BoxedFields))]
    public void Render_ShouldDrawTheBoxInItsVariantAndSize_WhenGivenThem(Type field)
    {
        var cut = Render(builder =>
        {
            builder.OpenComponent(0, field);
            builder.AddAttribute(1, nameof(TbTextField<string>.Variant), FieldVariant.Filled);
            builder.AddAttribute(2, nameof(TbTextField<string>.Size), Size.Large);
            AddRequiredParameters(builder, field, sequence: 3);
            builder.CloseComponent();
        });
        var plain = Render(builder =>
        {
            builder.OpenComponent(0, field);
            AddRequiredParameters(builder, field, sequence: 1);
            builder.CloseComponent();
        });

        Assert.Superset(new HashSet<string> { "tb-field", "tb-field--filled", "tb-field--large" },
            cut.Find(".tb-field").ClassList.ToHashSet());
        Assert.Superset(new HashSet<string> { "tb-field--outlined", "tb-field--medium" },
            plain.Find(".tb-field").ClassList.ToHashSet());
    }

    // Supplies a sample value for each [EditorRequired] parameter, so every component renders without setup.
    private static void AddRequiredParameters(RenderTreeBuilder builder, Type component, int sequence)
    {
        foreach (var (name, value) in RequiredParameters(component))
        {
            builder.AddAttribute(sequence++, name, value);
        }
    }

    // A sample for each parameter a component requires, so it renders.
    internal static IEnumerable<(string Name, object Value)> RequiredParameters(Type component)
    {
        // A reference line needs a value and a band two, which aren't marked as required because a place along the
        // chart can stand in for them. An empty state needs a title, which a status can stand in for.
        if (component == typeof(TbReferenceLine))
        {
            yield return (nameof(TbReferenceLine.Value), 1d);
        }
        else if (component == typeof(TbReferenceBand))
        {
            yield return (nameof(TbReferenceBand.From), 1d);
            yield return (nameof(TbReferenceBand.To), 2d);
        }
        else if (component == typeof(TbEmptyState))
        {
            yield return (nameof(TbEmptyState.Title), "Sample");
        }
        // A multi slider draws a thumb for each value, so with none it would have no control.
        else if (component == typeof(TbMultiSlider<int>))
        {
            yield return (nameof(TbMultiSlider<int>.Value), new[] { 20, 60 });
        }
        // An AI prompt needs a Generate, which isn't marked as required because an inline prompt takes Revise instead.
        else if (component == typeof(TbAiPrompt))
        {
            yield return (nameof(TbAiPrompt.Generate), (Func<string, CancellationToken, IAsyncEnumerable<string>>)(
                (_, _) => AsyncEnumerable.Empty<string>()));
        }

        var required = component.GetProperties()
            .Where(property => property.IsDefined(typeof(EditorRequiredAttribute), inherit: true));
        foreach (var property in required)
        {
            object value = property.PropertyType switch
            {
                var type when type == typeof(string) => "Sample",
                var type when type == typeof(int) => 3,
                var type when type == typeof(TimeSpan) => TimeSpan.FromMinutes(1),
                var type when type == typeof(Icon) => new Icon("<path d=\"M4 4h16v16H4z\" />"),
                var type when type == typeof(Palette) => new Palette("brand") { Seeds = new() { Primary = "#1F5FAD" } },
                var type when type == typeof(IEnumerable<string>) => Array.Empty<string>(),
                var type when type == typeof(IReadOnlyList<string>) => Array.Empty<string>(),
                var type when type == typeof(IReadOnlyList<CascaderItem<string>>) =>
                    new[] { new CascaderItem<string>("Canada", "ca") { Children = [new("Ontario", "on")] } },
                var type when type == typeof(IReadOnlyList<TourStep>) => new[] { new TourStep("#a", "A") },
                var type when type == typeof(IReadOnlyList<LightboxImage>) =>
                    new[] { new LightboxImage("/a.png", "A") },
                var type when type == typeof(IReadOnlyList<KanbanColumn<string>>) =>
                    new[] { new KanbanColumn<string>("todo", "To do", []) },
                var type when type == typeof(IReadOnlyList<QueryField>) => new[] { new QueryField("Name", "Name",
                    QueryFieldKind.Text) },
                var type when type == typeof(RenderFragment<InPlaceEditorContext<string>>) =>
                    (RenderFragment<InPlaceEditorContext<string>>)(_ => field => field.AddContent(0, "Editing")),
                var type when type == typeof(RenderFragment<string>) =>
                    (RenderFragment<string>)(text => item => item.AddContent(0, text)),
                var type when type == typeof(Func<string, object>) => (Func<string, object>)(text => text),
                var type when type == typeof(Func<CancellationToken, Task>) =>
                    (Func<CancellationToken, Task>)(_ => Task.CompletedTask),
                var type when type == typeof(Func<string, string>) => (Func<string, string>)(text => text),
                var type when type == typeof(Expression<Func<string, string>>) =>
                    (Expression<Func<string, string>>)(text => text),
                var type when type == typeof(Func<string, DateTimeOffset>) =>
                    (Func<string, DateTimeOffset>)(_ => new DateTimeOffset(2026, 3, 10, 9, 0, 0, TimeSpan.Zero)),
                var type when type == typeof(Func<string, CancellationToken, IAsyncEnumerable<string>>) =>
                    (Func<string, CancellationToken, IAsyncEnumerable<string>>)((_, _) =>
                        AsyncEnumerable.Empty<string>()),
                var type when type == typeof(Func<SmartPasteRequest, CancellationToken,
                    Task<IReadOnlyDictionary<string, string>>>) =>
                    (Func<SmartPasteRequest, CancellationToken, Task<IReadOnlyDictionary<string, string>>>)((_, _) =>
                        Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>())),
                _ => throw new NotSupportedException($"Add a sample {property.PropertyType.Name} to the contract " +
                    $"kit for {component.Name}.{property.Name}."),
            };
            yield return (property.Name, value);
        }
    }
}
