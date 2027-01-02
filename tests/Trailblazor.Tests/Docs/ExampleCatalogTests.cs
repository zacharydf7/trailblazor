using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Trailblazor.Docs.Examples;
using Trailblazor.Tests.Contract;

namespace Trailblazor.Tests.Docs;

public partial class ExampleCatalogTests
{
    public static TheoryData<string> Names => new(ExampleCatalog.All.Select(example => example.Name));

    [Theory, MemberData(nameof(Names))]
    public void Example_ShouldHaveTheSourceOfEachOfItsFiles_WhenInTheCatalog(string name)
    {
        var example = ExampleCatalog.Find(name)!;

        Assert.All(example.Sources, source => Assert.Contains("<Tb", source.Text));
    }

    // Each section's id is an anchor on the page, so it must be unique and can't reuse one of the page's fixed ids.
    [Theory, MemberData(nameof(Names))]
    public void Example_ShouldGiveEachSectionAnIdOfItsOwn_WhenInTheCatalog(string name)
    {
        var example = ExampleCatalog.Find(name)!;
        List<string> ids = [.. example.Sections.Select(section => section.Id),
            .. example.Groups.Select(group => group.Id)];

        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Empty(ids.Intersect(["usage", "when-to-use", "when-not-to-use", "accessibility", "keyboard", "labeling",
            "announcements", "what-it-does", "app-duties", "before-interactive", "notes", "telemetry", "design-tokens",
            "testing", "finding-it", "whole-test", "testing-tips", "related"]));
    }

    // The page shows a grouped entry's sections through its groups, so one left out would never show.
    [Fact]
    public void Example_ShouldPutEachSectionAfterTheFirstInOneGroup_WhenItHasGroups()
    {
        var grouped = ExampleCatalog.All.Where(example => example.Groups.Count > 0).ToList();

        Assert.NotEmpty(grouped);
        Assert.All(grouped, example => Assert.Equal(example.Sections.Skip(1).Select(section => section.Id).Order(),
            example.Groups.SelectMany(group => group.Sections).Order()));
    }

    [Theory, MemberData(nameof(Names))]
    public void Example_ShouldNameOnlyComponentsInTheCatalog_WhenItListsRelatedOnes(string name)
    {
        var example = ExampleCatalog.Find(name)!;

        Assert.All(example.Related, related => Assert.NotNull(ExampleCatalog.Find(related)));
        Assert.DoesNotContain(name, example.Related);
    }

    // A link in catalog text, written [text](components/name) or [text](guides/name), must reach a page the site has.
    [Theory, MemberData(nameof(Names))]
    public void Example_ShouldLinkOnlyToPagesTheSiteHas_WhenItsTextHasLinks(string name)
    {
        var example = ExampleCatalog.Find(name)!;
        IEnumerable<string?> texts = [.. example.Accessibility, .. example.WhenToUse, .. example.WhenNotToUse,
            .. example.LabelingNotes, .. example.Announcements, .. example.AppDutiesShown, .. example.BeforeInteractive,
            .. example.NotesShown.Select(note => note.Text), .. example.Keyboard.Select(row => row.Action),
            .. example.Keyboard.Select(row => row.When), .. example.TelemetryNotes,
            .. example.Sections.Select(section => section.Description), .. example.TestingTips,
            .. example.DataParts.Select(part => part.Description), example.RightToLeftKeys];

        // Matches the path of every link DocsText renders, and anything else written like one.
        var paths = texts.OfType<string>().SelectMany(text => Regex.Matches(text, @"\]\(([^)\s]+)\)"))
            .Select(match => match.Groups[1].Value.Split('#')[0]);

        Assert.All(paths, path => Assert.True(
            path.StartsWith("components/") && ExampleCatalog.Find(path["components/".Length..]) is not null
                || GuideCatalog.All.Any(guide => guide.Path == path), $"{path} isn't a page the site has."));
    }

    // These show inside a paragraph or as plain text, so they can't hold a list, a table or a second paragraph.
    [Theory, MemberData(nameof(Names))]
    public void Example_ShouldKeepTextShownInAParagraphOnOneLine_WhenInTheCatalog(string name)
    {
        var example = ExampleCatalog.Find(name)!;
        IEnumerable<string?> texts = [example.Summary, example.NoPattern, example.RightToLeftKeys,
            .. example.Keyboard.Select(row => row.When), example.Scenario?.Checks];

        Assert.All(texts.OfType<string>(), text => Assert.DoesNotContain('\n', text));
    }

    // These show in a table's cells, where a list fits but another table doesn't.
    [Theory, MemberData(nameof(Names))]
    public void Example_ShouldKeepTablesOutOfItsTableCells_WhenInTheCatalog(string name)
    {
        var example = ExampleCatalog.Find(name)!;
        IEnumerable<string> texts = [.. example.Keyboard.Select(row => row.Action),
            .. example.DataParts.Select(part => part.Description)];

        Assert.DoesNotContain(texts, text => CatalogMarkup.Blocks(text).OfType<CatalogTable>().Any());
    }

    [Theory, MemberData(nameof(Names))]
    public void Example_ShouldLinkAnAuthoringPracticesPattern_WhenItNamesOne(string name)
    {
        if (ExampleCatalog.Find(name)!.Pattern is { } pattern)
        {
            Assert.StartsWith("https://www.w3.org/WAI/ARIA/apg/patterns/", pattern.Url);
        }
    }

    [Theory, MemberData(nameof(Names))]
    public void Example_ShouldSayWhatTheAppMustDo_WhenItHasAPage(string name) =>
        Assert.NotEmpty(ExampleCatalog.Find(name)!.AppDutiesShown);

    // The roles an Authoring Practices pattern is built around. Button is left out: many entries' targets are a button
    // inside a larger component, such as a countdown's, which the component's own pattern covers.
    private static readonly string[] PatternRoles = ["alert", "alertdialog", "checkbox", "combobox", "dialog", "feed",
        "grid", "link", "listbox", "menu", "menubar", "meter", "radiogroup", "separator", "slider", "spinbutton",
        "switch", "tab", "table", "tablist", "toolbar", "tooltip", "tree", "treegrid"];

    [Theory, MemberData(nameof(Names))]
    public void Example_ShouldLinkAnAuthoringPracticesPattern_WhenItsRoleHasOne(string name)
    {
        var example = ExampleCatalog.Find(name)!;

        Assert.False(example.Pattern is not null && example.NoPattern is not null,
            $"{name} sets both Pattern and NoPattern.");
        if (example.Target is { } target && PatternRoles.Contains(target.Role))
        {
            Assert.True(example.Pattern is not null || example.NoPattern is not null,
                $"{name} has the {target.Role} role: link its pattern, or say in NoPattern why none fits.");
        }
    }

    [Theory, MemberData(nameof(Names))]
    public void Example_ShouldGiveATestingTip_WhenATestCanFindItsComponent(string name)
    {
        var example = ExampleCatalog.Find(name)!;

        if (example.Target is not null)
        {
            Assert.NotEmpty(example.TestingTips);
        }
    }

    private const int MaxTestingTipLength = 300;

    // The tips show as a list, so each item stays short enough to read at a glance.
    [Theory, MemberData(nameof(Names))]
    public void Example_ShouldKeepEachTestingTipShort_WhenItsPageListsThem(string name)
    {
        Assert.All(ExampleCatalog.Find(name)!.TestingTipsShown,
            tip => Assert.True(tip.Length <= MaxTestingTipLength, tip));
    }

    [Theory, MemberData(nameof(Names))]
    public void Example_ShouldListTheTypeOfEachClassesParameter_WhenItsComponentsHaveOne(string name)
    {
        var example = ExampleCatalog.Find(name)!;

        var parts = example.Api.Select(type => type.GetProperty(nameof(TbButton.Classes))?.PropertyType).OfType<Type>();

        Assert.All(parts, type => Assert.Contains(type, example.Api));
    }

    [Fact]
    public void Steps_ShouldHoverTheOpenerFirst_WhenTheTargetOpensOnHover()
    {
        var steps = ExampleCatalog.Find("tooltip")!.Target!.Steps;

        Assert.Equal("await page.Tb().InteractiveAsync();\n"
            + "await page.GetByRole(AriaRole.Button, new() { Name = \"Add\" }).HoverAsync();\n"
            + "page.GetByRole(AriaRole.Tooltip, new() { Name = \"Add an item\" })", steps);
    }

    [Fact]
    public void Steps_ShouldScrollTheOpenerFirst_WhenTheTargetOpensOnScroll()
    {
        var steps = ExampleCatalog.Find("back-to-top")!.Target!.Steps;

        Assert.Equal("await page.Tb().InteractiveAsync();\n"
            + "await page.GetByRole(AriaRole.Region, new() { Name = \"Trail log\" })"
            + ".EvaluateAsync(\"element => element.scrollTop = element.scrollHeight\");\n"
            + "page.GetByRole(AriaRole.Button, new() { Name = \"Back to top\" })", steps);
    }

    [Fact]
    public void Steps_ShouldFilterByText_WhenTheTargetIsFoundByItsText()
    {
        var steps = ExampleCatalog.Find("alert")!.Target!.Steps;

        Assert.Equal("page.GetByRole(AriaRole.Alert).Filter(new() { HasText = \"Danger alert.\" })", steps);
    }

    // With no blocks, the page would list every token the theme has.
    [Theory, MemberData(nameof(Names))]
    public void Example_ShouldNameAtLeastOneBlockAndOnlyBlocksTheStylesheetHas_WhenInTheCatalog(string name)
    {
        var blocks = ExampleCatalog.Find(name)!.Blocks;

        var css = DesignTokens.Stylesheets();

        Assert.NotEmpty(blocks);
        Assert.All(blocks, block => Assert.Matches($@"\.{block}(?:--|__|[^\w-])", css));
    }

    [Fact]
    public void ExampleCatalog_ShouldGiveEveryPageItsUsageSectionsRelatedAndBeforeInteractiveNotes_WhenCalled()
    {
        var incomplete = ExampleCatalog.All.Where(example => example.WhenToUse.Count == 0 || example.Sections.Count == 0
            || example.Related.Count == 0 || example.BeforeInteractive.Count == 0);

        Assert.Empty(incomplete.Select(example => example.Name));
    }

    [Theory, MemberData(nameof(Names))]
    public void Example_ShouldDocumentTelemetry_WhenAComponentCountsUses(string name)
    {
        var example = ExampleCatalog.Find(name)!;
        var components = example.Api.Where(type => type.IsAssignableTo(typeof(IComponent))).ToList();

        if (components.SelectMany(SourcesOf).Select(File.ReadAllText).Any(source => Counts().IsMatch(source)))
        {
            Assert.NotEmpty(example.TelemetryNotes);
        }

        // A component listed on several pages, such as the data grid, needs its actions described on only one of
        // them. A field with no other actions leaves change to the note every field's page starts with.
        Assert.All(components, component =>
        {
            var named = ExampleCatalog.All.Where(page => page.Api.Contains(component))
                .SelectMany(page => page.TelemetryActions).ToHashSet();
            var actions = ActionsOf(component).Where(action => action != "change"
                || named.Count > 0 && !CountedAsOtherActions.Contains(component));
            Assert.All(actions, action => Assert.Contains(action, named));
        });
    }

    // Fields that count their changes as add, remove or move instead.
    private static readonly Type[] CountedAsOtherActions = [typeof(TbTagInput), typeof(TbTransferList<>)];

    // The actions a component counts, fails or times.
    private static IEnumerable<string> ActionsOf(Type component)
    {
        var files = SourcesOf(component).Select(file => Path.GetRelativePath(TelemetryVocabularyTests.Source, file))
            .ToList();
        return TelemetryCatalog.Actions.Select(action => action.Value)
            .Where(action => TelemetryVocabularyTests.Reported.Value[action].Overlaps(files));
    }

    [GeneratedRegex(@"\bTelemetry\.(?:Rendered|Used|Failed|Loaded|Invalid|Submitted)\(")]
    private static partial Regex Counts();

    // The files of a component and of the library's classes it's built on, such as TbButtonBase.cs, partial files
    // such as TbDataGrid.Editing.cs included.
    private static IEnumerable<string> SourcesOf(Type component)
    {
        var separator = Path.DirectorySeparatorChar;
        for (var type = component; type is not null && type.Assembly == component.Assembly; type = type.BaseType)
        {
            var name = type.Name.Split('`')[0];
            foreach (var file in Directory.EnumerateFiles(Path.Combine(Repository.Root, "src"), $"{name}.*",
                SearchOption.AllDirectories))
            {
                var built = file.Contains($"{separator}obj{separator}") || file.Contains($"{separator}bin{separator}");
                if (!built && (file.EndsWith(".cs", StringComparison.Ordinal)
                    || file.EndsWith(".razor", StringComparison.Ordinal)))
                {
                    yield return file;
                }
            }
        }
    }

    [Fact]
    public void ExampleCatalog_ShouldShowEveryEmbeddedSource_WhenCalled()
    {
        // Sections can share a file, such as a dialog that two of them open.
        var shown = ExampleCatalog.All.SelectMany(example => example.Sources).Select(source => $"Source/{source.File}")
            .Distinct().Concat(GuideSources());

        var embedded = typeof(Example).Assembly.GetManifestResourceNames().Where(name => name.StartsWith("Source/"));

        Assert.Equal(embedded.Order(), shown.Order());
    }

    // The example components a recipe's demo or a guide page shows the source of, which a guide names as
    // typeof(FormExample).
    private static IEnumerable<string> GuideSources()
    {
        var pages = GuidePages.Sources();
        var shown = ExampleCatalog.All.SelectMany(example => example.Sources).Select(source => source.File).ToHashSet();
        var demos = GuideCatalog.All.SelectMany(guide => guide.Demo?.Sources ?? []).Select(source => source.File);

        return pages.SelectMany(page => Regex.Matches(page, @"ExampleSource\.Of\(typeof\((\w+)\)\)"))
            .Select(match => $"{match.Groups[1].Value}.razor").Concat(demos).Distinct()
            .Where(file => !shown.Contains(file)).Select(file => $"Source/{file}");
    }

    // TbRoot's live regions, which the testing guide names rather than a component's page.
    private static readonly string[] RootParts = ["announcer", "polite", "assertive"];

    // Parts a folder passes in by name rather than writing them as an attribute, found by that quoted name.
    private static readonly Dictionary<string, string[]> NamedParts = new()
    {
        ["Announcer"] = ["polite", "assertive"],
        ["Calendar"] = ["start-input", "end-input"],
        ["Charts"] = ["x-title", "y-title"],
        ["ColorPicker"] = ["hue", "saturation", "brightness", "alpha", "red", "green", "blue"],
        ["DataGrid"] = ["tree-cell", "merged-cell"],
        ["Dialog"] = ["minimize", "maximize", "move", "resize"],
        ["FileUpload"] = ["cancel", "retry"],
        ["Pagination"] = ["first", "previous", "next", "last"],
        ["Scheduler"] = ["scope-confirm"],
        ["Select"] = ["placeholder", "value"],
        ["Slider"] = ["start-thumb", "end-thumb"],
        ["TreeView"] = ["toggle", "toggle-space"],
    };

    // Parts a folder's script makes, which its markup doesn't hold: the script, and the parts it sets by name.
    private static readonly Dictionary<string, (string Script, string[] Parts)> ScriptParts = new()
    {
        ["Dialog"] = ("dialog.js", ["scrim"]),
        ["DockManager"] = ("dock-manager.js", ["connection-lost", "empty-window"]),
    };

    // Folders whose bases and children other components render, and the components whose pages may list their parts.
    private static readonly Dictionary<string, string[]> SharedFolders = new()
    {
        ["Avatar"] = ["chat"],
        ["Button"] = ["icon-button", "tabs", "app-shell"],
        ["Checkbox"] = ["switch"],
        ["ContextMenu"] = ["tabs"],
        ["DateRangePicker"] = ["date-picker", "date-time-picker"],
        ["Dialog"] = ["drawer"],
        ["NavMenu"] = ["app-shell"],
        ["Pagination"] = ["data-grid"],
        ["Popover"] = ["popconfirm"],
        ["Primitives"] = ["tabs", "accordion"],
        ["Tooltip"] = ["tabs", "accordion", "data-grid", "scheduler"],
        ["Field"] =
        [
            "text-field", "number-field", "checkbox", "checkbox-group", "switch", "slider", "radio-group", "select",
            "autocomplete", "color-picker", "file-upload", "date-range-picker", "listbox", "rich-text-editor", "rating",
            "tag-input", "calendar", "date-picker", "time-picker", "date-time-picker", "cascader", "markdown-editor",
            "mention-input", "tree-select", "duration-field", "recurrence-editor",
        ],
        ["Select"] = ["select", "listbox"],
        ["Sortable"] = ["data-grid", "kanban", "tree-view", "drop-zone"],
    };

    [Fact]
    public void DataParts_ShouldDescribeEachPartOnceInASentence_WhenAComponentHasParts()
    {
        Assert.All(ExampleCatalog.All, example =>
        {
            Assert.Equal(example.DataParts.Count, example.DataParts.DistinctBy(part => part.Name).Count());
            Assert.All(example.DataParts, part => Assert.Matches(@"(?s)^[A-Z].*\.$", part.Description));
        });
    }

    [Fact]
    public void Anatomy_ShouldBeGiven_WhenTheComponentIsMadeOfParts()
    {
        string[] composed = ["dialog", "select", "listbox", "tabs", "menu", "accordion", "toolbar", "data-grid",
            "tree-view", "radio-group", "checkbox-group", "splitter", "toggle-group", "grid", "chip", "list",
            "table-of-contents", "button-group", "breadcrumbs", "card", "drawer", "app-shell", "stepper",
            "timeline", "stack"];

        Assert.All(composed, name => Assert.NotNull(ExampleCatalog.Find(name)!.Anatomy));
    }

    [Fact]
    public void Anatomy_ShouldNameOnlyComponentsTheLibraryHas_WhenGiven()
    {
        var components = typeof(TbButton).Assembly.GetTypes().Select(type => type.Name.Split('`')[0]).ToHashSet();

        var named = ExampleCatalog.All.Where(example => example.Anatomy is not null)
            .SelectMany(example => Regex.Matches(example.Anatomy!, @"(?<=<|@inherits )(Tb\w+)"))
            .Select(match => match.Value);

        Assert.All(named, name => Assert.Contains(name, components));
    }

    [Fact]
    public void Anatomy_ShouldUseOnlyParametersTheComponentsHave_WhenGiven()
    {
        var components = typeof(TbButton).Assembly.GetTypes().Where(type => type.IsAssignableTo(typeof(IComponent)))
            .ToLookup(type => type.Name.Split('`')[0]);
        HashSet<string> Parameters(string component) => [.. components[component].SelectMany(type => type
            .GetProperties().Where(property => property.IsDefined(typeof(ParameterAttribute)))
            .Select(property => property.Name))];
        string[] typeArguments = ["TItem", "TKey", "TValue"];
        // An aria-* attribute passes through to the component's outer element, but if the component has the matching
        // parameter (AriaLabel for aria-label), the anatomy has to use the parameter instead.
        bool Allowed(string component, string attribute) => Parameters(component).Contains(attribute)
            || (attribute.StartsWith("aria-") && !Parameters(component).Any(parameter =>
                parameter.Equals(attribute.Replace("-", ""), StringComparison.OrdinalIgnoreCase)));

        var wrong = ExampleCatalog.All.Where(example => example.Anatomy is not null).SelectMany(example =>
        {
            // A < right after a name, as in TbDialogContent<TResult>, doesn't start a tag; a quoted value can hold >.
            var tags = Regex.Matches(example.Anatomy!,
                @"(?<!\w)<(?<name>[A-Z]\w*)(?<attributes>(?:""[^""]*""|[^>""])*)>").ToList();
            var named = tags.Select(tag => tag.Groups["name"].Value).Where(name => name.StartsWith("Tb")).ToList();
            return tags.SelectMany(tag =>
            {
                var name = tag.Groups["name"].Value;
                // A tag that isn't a component, such as <CellTemplate>, is a fragment parameter of a component
                // around it.
                if (!name.StartsWith("Tb"))
                {
                    return named.Any(component => Parameters(component).Contains(name))
                        ? [] : [$"{example.Name}: {name}"];
                }

                var attributes = Regex.Replace(tag.Groups["attributes"].Value, "\"[^\"]*\"", "")
                    .Split([' ', '/'], StringSplitOptions.RemoveEmptyEntries)
                    .Select(attribute => attribute.TrimEnd('=').Replace("@bind-", ""));
                return attributes.Except(typeArguments).Where(attribute => !Allowed(name, attribute))
                    .Select(attribute => $"{example.Name}: {name}.{attribute}");
            });
        });

        Assert.Empty(wrong);
    }

    [Fact]
    public void DataParts_ShouldNameEveryPartTheLibraryHasAndNoOthers_WhenComparedWithItsSource()
    {
        var documented = ExampleCatalog.All.SelectMany(example => example.DataParts).Select(part => part.Name)
            .Concat(RootParts).ToHashSet();
        var inSource = SourceParts().SelectMany(folder => folder.Value).ToHashSet();

        Assert.Empty(inSource.Except(documented).Order());
        Assert.Empty(documented.Except(inSource).Order());
    }

    // A folder's parts belong to the components named after it, such as Checkbox's to checkbox and checkbox-group.
    [Fact]
    public void DataParts_ShouldListEachComponentsPartsAndNoOthers_WhenComparedWithItsFolder()
    {
        var folders = SourceParts();
        // Each component goes to the longest folder name its own starts with, so text-field is TextField's, not Text's.
        var owners = ExampleCatalog.All.ToLookup(example => folders.Keys
            .Where(folder => example.Name.Replace("-", "").StartsWith(folder, StringComparison.OrdinalIgnoreCase))
            .MaxBy(folder => folder.Length));
        var wrong = folders.SelectMany(folder =>
        {
            var examples = owners[folder.Key].ToList();
            if (examples.Count == 0)
            {
                return [];
            }

            var unlisted = folder.Value
                .Except(examples.SelectMany(example => example.DataParts).Select(part => part.Name))
                .Select(part => $"{folder.Key} has {part}");
            var gone = examples.SelectMany(example => example.DataParts.Select(part => part.Name).Except(folder.Value)
                .Except(SharedFolders.Where(shared => shared.Value.Contains(example.Name))
                    .SelectMany(shared => folders[shared.Key]))
                .Select(part => $"{example.Name} lists {part}"));
            return unlisted.Concat(gone);
        });

        Assert.Empty(wrong);
    }

    private static Dictionary<string, HashSet<string>> SourceParts()
    {
        var library = Path.Combine(Repository.Root, "src", "Trailblazor");
        // Markup, a render tree attribute and an attribute dictionary entry.
        var part = new Regex(@"data-part=""([a-z0-9-]+)""|""data-part"",\s*""([a-z0-9-]+)""|"
            + @"\[""data-part""\]\s*=\s*""([a-z0-9-]+)""");
        // Comments name parts too, as the Classes records' summaries do, without rendering them.
        var comments = new Regex(@"^\s*//[^\n]*|@\*[\s\S]*?\*@", RegexOptions.Multiline);
        var parts = Directory.EnumerateFiles(library, "*.*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".razor") || file.EndsWith(".cs"))
            .Select(file => Path.GetRelativePath(library, file).Split(Path.DirectorySeparatorChar))
            .Where(path => path.Length > 1 && path[0] is not ("obj" or "bin"))
            .GroupBy(path => path[0], path => comments.Replace(File.ReadAllText(Path.Combine([library, .. path])), ""))
            .ToDictionary(folder => folder.Key, folder => folder
                .SelectMany(text => part.Matches(text))
                .Select(match => match.Groups.Values.Skip(1).First(group => group.Success).Value)
                .Concat(NamedParts.GetValueOrDefault(folder.Key, [])
                    .Where(name => folder.Any(text => text.Contains($"\"{name}\""))))
                .Concat(ScriptParts.TryGetValue(folder.Key, out var made)
                    ? made.Parts.Where(name => File.ReadAllText(Path.Combine(library, "wwwroot", made.Script))
                        .Contains($"dataset.part = '{name}'"))
                    : [])
                .ToHashSet());
        // The PDF viewer is a side package, with its component's files at its root.
        var viewer = Path.Combine(Repository.Root, "src", "Trailblazor.PdfViewer");
        parts["PdfViewer"] = Directory.EnumerateFiles(viewer)
            .Where(file => file.EndsWith(".razor") || file.EndsWith(".cs"))
            .SelectMany(file => part.Matches(comments.Replace(File.ReadAllText(file), "")))
            .Select(match => match.Groups.Values.Skip(1).First(group => group.Success).Value).ToHashSet();
        return parts;
    }
}
