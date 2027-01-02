using Microsoft.CodeAnalysis;

namespace Trailblazor.Analyzers;

internal static class Rules
{
    private const string Accessibility = "Accessibility";
    private const string Usage = "Usage";

    // Each rule's help link opens its row in the docs site's analyzers guide.
    private const string Guide = "https://trailblazor.dev/guides/analyzers#";

    public static readonly DiagnosticDescriptor NoAccessibleName = new("TB001", "A control has no accessible name",
        "{0} has no accessible name. Set {1}.", Accessibility, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        "Screen readers announce a control by its name. Without one, it is read as just its role, such as \"button\".",
        Guide + "tb001");

    public static readonly DiagnosticDescriptor NoDialogTitle = new("TB002", "A dialog has no title",
        "The dialog has no title, which is also its accessible name", Accessibility, DiagnosticSeverity.Warning,
        isEnabledByDefault: true, "A dialog's title is announced when it opens and names it to screen readers.",
        Guide + "tb002");

    public static readonly DiagnosticDescriptor ValueWithoutValueChanged = new("TB003",
        "Value is set without ValueChanged", "{0} sets Value without ValueChanged, so the parent's next render " +
        "undoes the user's change. {1}.", Usage, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        "An input shows the user's change at once, but the parent still holds the old value and puts it back the " +
        "next time it renders.", Guide + "tb003");

    public static readonly DiagnosticDescriptor NoFieldLabel = new("TB004", "A field has no label",
        "{0} has no label. Set Label, or AriaLabel when the layout has no room for one.", Accessibility,
        DiagnosticSeverity.Warning, isEnabledByDefault: true,
        "A field's label is its accessible name, and it tells every user what to enter.", Guide + "tb004");

    public static readonly DiagnosticDescriptor TypeParameterAsAttribute = new("TB005",
        "An attribute looks like a type parameter", "{0} has no {1} parameter, so {1} doesn't set its type. To set " +
        "the type, write {2}.", Usage, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        "Razor sets a generic component's type only from an attribute with the type parameter's exact name. Any " +
        "other name, such as T, doesn't set the type and is passed to the component like any other attribute.",
        Guide + "tb005");

    public static readonly DiagnosticDescriptor OutsideItsParent = new("TB006",
        "A component is outside the one it belongs in", "{0} isn't inside a {1}, so it throws as it renders", Usage,
        DiagnosticSeverity.Warning, isEnabledByDefault: true, "Some components work only inside another, such as a " +
        "tab inside its tabs. Anywhere else, the component throws as it renders, which ends a Blazor Server circuit.",
        Guide + "tb006");

    public static readonly DiagnosticDescriptor ItemTypeMismatch = new("TB007",
        "An item's value isn't the type its list holds", "{0}'s value is {1}, but the {2} it's in holds {3}", Usage,
        DiagnosticSeverity.Warning, isEnabledByDefault: true, "The value of an option, toggle item, radio, checkbox " +
        "item or menu radio item must be the type of the select, list box, toggle group, radio group, checkbox " +
        "group or menu radio group it's in, or a number the type holds exactly. Razor infers each one's type from " +
        "its own value, so a value such as 1 in a list of strings makes an option of int, which throws as it " +
        "renders.", Guide + "tb007");

    public static readonly DiagnosticDescriptor SliderNotANumber = new("TB008", "A slider holds something other " +
        "than a number", "{0} holds {1}, but a slider needs a number type", Usage, DiagnosticSeverity.Warning,
        isEnabledByDefault: true, "A slider moves through numbers, so its type must be one, such as int or double. " +
        "Any other type throws as it renders.", Guide + "tb008");

    public static readonly DiagnosticDescriptor TreeSetup = new("TB009", "A tree view's parameters don't go together",
        "TbTreeView {0}", Usage, DiagnosticSeverity.Warning, isEnabledByDefault: true, "A tree view takes its rows " +
        "from Items or from TbTreeItems written inside it, finds children through either a ParentKeySelector or a " +
        "ChildrenSelector and LoadChildren, virtualizes only Items, and needs a KeySelector unless its items are " +
        "their own keys. Any other setup throws as it renders.", Guide + "tb009");

    public static readonly DiagnosticDescriptor CodeAsText = new("TB010", "A parameter's text looks like code",
        "{0}'s {1} is the text \"{2}\". To use it as code, write {1}=\"@{2}\".", Usage, DiagnosticSeverity.Warning,
        isEnabledByDefault: true, "Razor passes an attribute written without @ to a string parameter as plain " +
        "text, so Value=\"GetColor()\" shows the words GetColor() instead of calling the method. Only text shaped " +
        "like a call, a member path or a field starting with _ is reported, when it names a value or a method the " +
        "page can see.", Guide + "tb010");

    public static readonly DiagnosticDescriptor KnownListAutocomplete = new("TB011",
        "An autocomplete opens a known list on focus", "{0} opens a known list on focus. A TbSelect with " +
        "Filterable fits better.", Usage, DiagnosticSeverity.Info, isEnabledByDefault: true,
        "An autocomplete is a text field that suggests: it shows no arrow, and a click on a field that already has " +
        "focus doesn't open its list. Given Items and OpenOnFocus with no Search, FreeText, OnTextChanged, " +
        "Columns or MinCharacters, it's used to pick from a list the page already has. A TbSelect with Filterable " +
        "does that with an arrow and a click that opens it, and narrows the list as someone types.", Guide + "tb011");

    public static readonly DiagnosticDescriptor ReferenceKeys = new("TB012",
        "A tree's items are their own keys and compare by reference", "{0}'s items are their own keys and compare " +
        "by reference, so what is open and selected is lost when Items is loaded again. Give it a KeySelector.",
        Usage, DiagnosticSeverity.Info, isEnabledByDefault: true, "A tree keeps what is open, selected and checked " +
        "by key. When a class is its own key and doesn't override both Equals and GetHashCode, data that is " +
        "loaded again brings new instances, which are new keys: no row shows as open, selected or checked anymore, " +
        "and the tab stop goes back to the first row. A tree whose objects live as long as the page is fine as it " +
        "is, so this is a suggestion. A record, a string, and a class that overrides both Equals and GetHashCode " +
        "aren't reported.", Guide + "tb012");

    public static readonly DiagnosticDescriptor GridSetup = new("TB013", "A data grid's parameters don't go together",
        "TbDataGrid {0}", Usage, DiagnosticSeverity.Warning, isEnabledByDefault: true, "A data grid takes its rows " +
        "from Items or from a DataProvider. SelectAllPages selects every matching row of Items, and AllMatching every " +
        "matching row of a DataProvider. A DataProvider's groups always start closed, so it can't be combined with " +
        "ExpandedGroupLevels. A tree grid, one with a ChildrenSelector, takes its rows from Items and can't be " +
        "grouped, split into pages or given OnMove. A virtualized grid needs a Height or Fill, and can't have a " +
        "PageSize or a DetailTemplate. A grid that virtualizes its rows or columns can't stack its rows with " +
        "StackBelow. Each of these setups throws as it renders. For a virtualized grid, open each row's details in a " +
        "TbDrawer instead, as the data grid page's \"Details of virtual rows\" example does.", Guide + "tb013");

    public static readonly DiagnosticDescriptor HotkeyKeys = new("TB014", "A hotkey's keys can't be used as written",
        "TbHotkey's keys \"{0}\" {1}", Usage, DiagnosticSeverity.Warning, isEnabledByDefault: true, "A hotkey's " +
        "keys are any of Mod, Ctrl, Alt, Shift and Meta, then one key, joined by plus signs, with alternates separated " +
        "by spaces. A key people type, with no Mod, Ctrl, Alt or Meta, needs AllowCharacterKey. Any other keys throw " +
        "as the hotkey renders.", Guide + "tb014");

    public static readonly DiagnosticDescriptor SubmitHandlers = new("TB015",
        "A form has OnSubmit beside OnValidSubmit or OnInvalidSubmit", "TbForm has OnSubmit beside {0}, so it " +
        "throws as it renders. Check the form in OnSubmit with ValidateAsync, or remove OnSubmit.", Usage,
        DiagnosticSeverity.Warning, isEnabledByDefault: true, "OnSubmit is raised in place of the form's own " +
        "check, so a form with it never raises OnValidSubmit or OnInvalidSubmit. A form given both throws as it " +
        "renders, which ends a Blazor Server circuit.", Guide + "tb015");

    public static readonly DiagnosticDescriptor TelemetryNameFromData = new("TB016",
        "A TelemetryName is built from data", "{0}'s TelemetryName is built from data, which splits its counts and " +
        "can record what people work on. Give it a constant name.", Usage, DiagnosticSeverity.Warning,
        isEnabledByDefault: true, "Dashboards group counts by TelemetryName. A name read from a variable, field, " +
        "property or method, or text with such a value in it, is a new name for each value: the counts split, and " +
        "the names can carry a record's id or what people type. A constant, a choice among constants, text whose " +
        "only values are enums or bools, and a parameter or another TelemetryName passed along aren't reported.",
        Guide + "tb016");

    public static readonly DiagnosticDescriptor RenamedParameter = new("TB017", "A parameter was renamed",
        "{0} has no {1} parameter, which was renamed. Write {2}.", Usage, DiagnosticSeverity.Warning,
        isEnabledByDefault: true, "Most components pass an attribute they don't know on to their element, where it " +
        "does nothing, so a parameter set under the name it had before a rename often still builds but no longer " +
        "sets anything. A component that takes no other attributes throws as it renders.", Guide + "tb017");

    public static readonly DiagnosticDescriptor UnknownAttribute = new("TB018",
        "An attribute isn't a parameter or an HTML attribute", "{0} has no {1} parameter{2}", Usage,
        DiagnosticSeverity.Warning, isEnabledByDefault: true, "A component passes an attribute that isn't one of " +
        "its parameters on to its element, so a misspelled parameter builds but sets nothing. Only an HTML " +
        "attribute, an aria-* or data-* attribute, an event such as onclick, or a name matching a pattern in the " +
        "trailblazor_known_attributes setting of .editorconfig is passed on without a warning. A component that " +
        "takes no attributes beyond its parameters throws as it renders for any other name.", Guide + "tb018");

    public static readonly DiagnosticDescriptor QuotesEndEarly = new("TB020", "An attribute's quotes end early",
        "{1} on {0} looks like the rest of an attribute cut short by a quote in its C#. Write its C# as @(...), or " +
        "put the other kind of quotes around the attribute.", Usage, DiagnosticSeverity.Warning,
        isEnabledByDefault: true, "An attribute ends at the next quote of the kind it starts with, even one inside " +
        "a C# string or character, as in OnClick=\"() => Pick(\"files\")\". Razor reads what's left as more " +
        "attribute names and reports errors in the C#. Write the C# as @(...), as in " +
        "OnClick=\"@(() => Pick(\"files\"))\", or put the other kind of quotes around the attribute, as in " +
        "OnClick='() => Pick(\"files\")'. It's reported once for a component, in place of TB018, and once for an " +
        "HTML element, such as <button @onclick=\"() => Pick(\"files\")\">.", Guide + "tb020");

    public static readonly DiagnosticDescriptor PrerenderByReflection = new("TB019",
        "A PrerenderKey has no PrerenderJson in a trimmed app", "{0} keeps its prerendered items by " +
        "reflection, which trimming can break. Set PrerenderJson to the metadata a JsonSerializerContext generates " +
        "for its item type.", Usage, DiagnosticSeverity.Warning, isEnabledByDefault: true, "A data grid, " +
        "tree view or scheduler with a PrerenderKey writes the items it loaded while prerendering to JSON and reads " +
        "them back in the interactive page. Without PrerenderJson it does so by reflection, and trimming can remove " +
        "the constructors and properties reflection needs, so the items are lost and loaded a second time. It's " +
        "reported only in a project whose trim analysis is on, as in an app published with AOT or a WebAssembly app " +
        "that sets SuppressTrimAnalysisWarnings to false.", Guide + "tb019");

    public static readonly DiagnosticDescriptor KeysKeptByTheBrowser = new("TB021",
        "A hotkey's keys belong to the browser", "TbHotkey's \"{0}\" never fires in a Chrome or Edge tab, since " +
        "the browser uses it to open, close or switch tabs or windows. Choose other keys.", Usage,
        DiagnosticSeverity.Warning, isEnabledByDefault: true, "Browsers keep a few keys for themselves, whatever a " +
        "page does with them. Chrome and Edge keep Ctrl (or Command) with N, T or W, with or without Shift; Ctrl " +
        "with Tab, with or without Shift; Ctrl with Page Up, Page Down or F4; and Alt+F4. Firefox keeps some of " +
        "them, such as Ctrl+N, Ctrl+T and Ctrl+W. In Chrome and Edge, a hotkey on them works only in full screen or " +
        "in an installed app, which has a window of its own.", Guide + "tb021");

    public static readonly DiagnosticDescriptor ClashingKeys = new("TB022", "A hotkey's keys don't work for everyone",
        "TbHotkey's \"{0}\" doesn't work for everyone: {1}", Usage, DiagnosticSeverity.Info, isEnabledByDefault: true,
        "Some keys reach the page on most computers but do something else for some people. Ctrl+Alt is the same as " +
        "AltGr, which types characters such as € and @ on many keyboards. Screen readers such as NVDA move through " +
        "tables with Ctrl+Alt and an arrow key, Home, End, Page Up or Page Down, and NVDA and JAWS start their own " +
        "commands with Insert. On a Mac, VoiceOver starts its own with Ctrl+Alt (Control and Option). Firefox opens " +
        "a private window with Ctrl+Shift+P.", Guide + "tb022");

    public static readonly DiagnosticDescriptor PointerOnlyRows = new("TB023",
        "Only a pointer can click a data grid's rows", "Only a pointer can click {0}'s rows. Set CellNavigation, or " +
        "put a button in each row that does what OnRowClick does.", Accessibility, DiagnosticSeverity.Info,
        isEnabledByDefault: true, "Without cell navigation, a data grid's rows take no focus, so people who use only " +
        "the keyboard can't do what OnRowClick does (WCAG 2.1.1). With CellNavigation, Enter on a cell clicks its " +
        "row. A grid is reported only when everything in it, apart from EmptyContent, LoadingContent and " +
        "FailedContent, is written in the page's markup, with no button, link, field, TbActionColumn or editable " +
        "column.", Guide + "tb023");

    public static readonly DiagnosticDescriptor PointerOnlyTooltip = new("TB024", "The keyboard can't show a tooltip",
        "The keyboard can't show this {0}, since nothing it wraps takes focus. Put it around a control, such as a " +
        "button, or set Focusable.", Accessibility, DiagnosticSeverity.Info, isEnabledByDefault: true, "A tooltip shows when " +
        "what it wraps takes keyboard focus. Text, an icon or a chip with nothing to click takes none, so people who " +
        "use only the keyboard never see the tooltip (WCAG 2.1.1). Focusable makes its trigger a tab stop. A tooltip " +
        "is reported only when everything it wraps is written in the page's markup, with no button, link or field.",
        Guide + "tb024");
}
