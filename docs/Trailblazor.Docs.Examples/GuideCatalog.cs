namespace Trailblazor.Docs.Examples;

public sealed record Guide(string Path, string Title, string Summary)
{
    /// <summary>The types the guide shows an API table for, so a cross-reference elsewhere can link to
    /// them.</summary>
    public IReadOnlyList<Type> Api { get; init; } = [];

    /// <summary>Whether it's a recipe, which the site lists apart from the guides.</summary>
    public bool IsRecipe => Path.StartsWith("recipes/", StringComparison.Ordinal);

    /// <summary>The live demo a recipe shows, with its code behind Show code.</summary>
    public ExampleSection? Demo { get; init; }
}

// The docs site's guides, in the order it lists them.
public static class GuideCatalog
{
    public static IReadOnlyList<Guide> All { get; } =
    [
        new("guides/getting-started", "Getting started",
            "Add Trailblazor to an app, check that it works, and choose a render mode.")
        {
            Api = [typeof(TbRoot), typeof(TbStyles), typeof(TbInteractiveMark)],
        },
        new("guides/forms", "Forms and validation",
            "Check what people enter, show server errors, list errors in a summary, and word every message well."),
        new("guides/accessibility", "Accessibility",
            "What components do for assistive technology, what your app must do, and what has and hasn't been tested."),
        new("guides/conformance", "Accessibility conformance report",
            "How well the components meet each WCAG 2.2 Level A and AA success criterion, and where they fall short."),
        new("guides/theming", "Theming", "Light and dark, palettes, density, and changing any design token.")
        {
            Api = [typeof(Palette), typeof(PaletteSeeds), typeof(TbPaletteStyle), typeof(ContrastProblem)],
        },
        new("guides/palettes", "Palettes", "Every built-in palette on real components, in light and dark."),
        new("guides/theme-studio", "Theme studio",
            "Build a palette from seed colors, see it on real components, check its contrast, and copy it as C# "
                + "or CSS."),
        new("guides/spacing", "Spacing",
            "Pad, space and push apart your own markup with tb-* classes on the components' spacing scale, hold bars "
                + "in view with tb-sticky-*, and hide content by breakpoint with tb-hide-*."),
        new("guides/browser", "Browser",
            "Copy to the clipboard, download and save files, pick colors, scroll, follow the viewport and media "
                + "queries, and read the time zone from C#.")
        {
            Api = [typeof(IBrowserService), typeof(SaveFileOptions), typeof(SaveFileType), typeof(IBrowserFolder)],
        },
        new("guides/announcements", "Announcements",
            "Tell screen reader users about changes they can't see, and clear the messages once heard.")
        {
            Api = [typeof(IAnnouncer)],
        },
        new("guides/rich-text", "Rich text",
            "Clean up HTML from anywhere, show it safely, and read its blocks, formats and links from C#.")
        {
            Api =
            [
                typeof(RichTextDocument), typeof(RichTextParagraph), typeof(RichTextRun), typeof(RichTextImage),
                typeof(RichTextTableCell), typeof(RichTextSchema), typeof(RichTextMark), typeof(RichTextBlock),
            ],
        },
        new("guides/icons", "Icons",
            "Draw Material Symbols, Tabler Icons or your own SVG icons, and find the one you need."),
        new("guides/localization", "Localization",
            "Change the words components say and show, or translate them all for each user's culture.")
        {
            Api = [typeof(ITbLocalizer),
                typeof(Microsoft.Extensions.DependencyInjection.TrailblazorLocalizationServiceCollectionExtensions),
                typeof(TbResourceLocalizer), typeof(TbPluralRules)],
        },
        new("guides/right-to-left", "Right-to-left and culture",
            "Mirror layouts and arrow keys for right-to-left languages, and show numbers and dates in each culture."),
        new("guides/time-zones", "Time zones",
            "Show timestamps, chat, timeline and data grid dates in each user's time zone, on Blazor Server as "
                + "on WebAssembly."),
        new("guides/recurring-events", "Recurring events",
            "Read, write and expand the repeat rules calendars use, with removed and moved occurrences, in any time "
                + "zone.")
        {
            Api =
            [
                typeof(Recurrence), typeof(RecurrenceFrequency), typeof(RecurrenceDay),
                typeof(RecurrenceExceptions), typeof(RecurrenceOccurrence), typeof(RecurrenceSplit),
                typeof(RecurrenceSeries), typeof(RecurrenceSeriesSplit), typeof(RecurrenceScope),
            ],
        },
        new("guides/testing", "Testing",
            "Test pages built with Trailblazor in bUnit and Playwright, and find components the way users do."),
        new("guides/migrating-tests", "Migrating tests",
            "Move tests over from another component library: what replaces its providers, mocks, state reads and "
                + "class selectors, and the helpers that throw where a click did nothing."),
        new("guides/plain-and-helpers", "Plain bUnit and Playwright, and the helpers",
            "Common testing tasks in plain bUnit and Playwright beside the helpers, and what the helpers add."),
        new("guides/wrapping", "Wrapping components",
            "Give a component your app's defaults in a wrapper of your own and pass everything else through, or build "
                + "your own field around any input.")
        {
            Api = [typeof(TbFieldBase<>)],
        },
        new("guides/coming-from-another-library", "Coming from another library",
            "Move pages over from another Blazor component library: the components, services, parameters, values, "
                + "theme settings and icon names that differ, the behaviors that change, and the build warnings that "
                + "catch habits carried over."),
        new("guides/troubleshooting", "Troubleshooting",
            "Find what's wrong from what you see: missing styles, dialogs that never show, build errors and values "
                + "that snap back."),
        new("guides/upgrading", "Upgrading",
            "Every public name that was renamed or removed and what to use in its place, plus every change to markup or "
                + "behavior that tests, styles or scripts can depend on."),
        new("guides/security", "Content Security Policy",
            "Run under a strict Content Security Policy: the minimum policy, the nonce, and what each part allows.")
        {
            Api = [typeof(TbThemeHead)],
        },
        new("guides/analyzers", "Analyzers",
            "As your app builds, catch an unnamed control or field, an untitled dialog, or a value that snaps back "
                + "after the user changes it."),
        new("guides/telemetry", "Telemetry",
            "See which features people use and which they never touch, in the dashboard you already have.")
        {
            Api = [typeof(TelemetrySettings), typeof(ITelemetryTags), typeof(ITelemetryFilter),
                typeof(TelemetryCatalogEntryAttribute), typeof(ControlTelemetry), typeof(TelemetryCall)],
        },
        new("recipes/filter-and-grid", "A filter bar with a data grid",
            "Narrow a long list from a server, with fields above a grid that loads a page at a time.")
        {
            Demo = Demo(typeof(RecipeFilterGridExample)),
        },
        new("recipes/grid-from-database", "A data grid from a database",
            "Turn what a grid asks for into an EF Core query, and reload the grid after the data changes."),
        new("recipes/edit-in-dialog", "Edit in a dialog",
            "Open a form in a dialog from a row, and save what comes back.")
        {
            Demo = Demo(typeof(RecipeEditExample), typeof(RecipeEditDialog)),
        },
        new("recipes/confirm-and-delete", "Confirm and delete",
            "Ask before deleting, offer an undo, and keep focus somewhere useful afterward.")
        {
            Demo = Demo(typeof(RecipeDeleteExample)),
        },
        new("recipes/settings-page", "A settings page", "Split a long form into tabs that save together.")
        {
            Demo = Demo(typeof(RecipeSettingsExample)),
        },
        new("recipes/master-detail", "Master and detail", "Pick an item from a tree and read about it beside the tree.")
        {
            Demo = Demo(typeof(RecipeMasterDetailExample)),
        },
        new("recipes/file-import", "Import a file",
            "Read a CSV file the user chooses, with progress, skipped lines and the rows in a data grid.")
        {
            Demo = Demo(typeof(RecipeFileImportExample)),
        },
        new("recipes/wizard", "A booking wizard",
            "Take a booking in steps, check each step's answers, review them, and book on Finish.")
        {
            Demo = Demo(typeof(RecipeWizardExample)),
        },
        new("recipes/dashboard", "A dashboard",
            "Show a period's figures and charts in cards inside the app shell, and reload them for another period.")
        {
            Demo = Demo(typeof(RecipeDashboardExample)),
        },
        new("recipes/sign-up", "A sign-up form",
            "Collect a few required answers, check them, and confirm what happened.")
        {
            Demo = Demo(typeof(FormExample)),
        },
        new("recipes/keep-bots-off", "Keep bots off a public form",
            "Stop bots on a sign-up, contact or password reset form with checks that ask nothing of people, and add a "
                + "CAPTCHA only when you must.")
        {
            Demo = Demo(typeof(RecipeContactExample)),
        },
        new("recipes/identity-pages", "Identity's sign-in pages",
            "Rebuild the sign-in, register, password reset and two-factor pages that the Blazor template writes for "
                + "ASP.NET Core Identity, keeping its lockout, confirmation, two-factor and passkey flow.")
        {
            Demo = Demo(typeof(RecipeSignInExample)),
        },
        new("recipes/edit-json", "Edit JSON",
            "Check JSON text and format it, or edit it as a tree that keeps JSON's rules, for settings and payloads "
                + "stored as JSON.")
        {
            Demo = Demo(typeof(RecipeJsonExample)),
        },
    ];

    private static ExampleSection Demo(Type component, params Type[] parts) =>
        new("try-it", "Try it", "", component, parts);
}
