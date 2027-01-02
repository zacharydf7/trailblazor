; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
TB001 | Accessibility | Warning | A control has no accessible name
TB002 | Accessibility | Warning | A dialog has no title
TB003 | Usage | Warning | Value is set without ValueChanged
TB004 | Accessibility | Warning | A field has no label
TB005 | Usage | Warning | An attribute looks like a type parameter
TB006 | Usage | Warning | A component is outside the one it belongs in
TB007 | Usage | Warning | An item's value isn't the type its list holds
TB008 | Usage | Warning | A slider holds something other than a number
TB009 | Usage | Warning | A tree view's parameters don't go together
TB010 | Usage | Warning | A parameter's text looks like code
TB011 | Usage | Info | An autocomplete opens a known list on focus
TB012 | Usage | Info | A tree's items are their own keys and compare by reference
TB013 | Usage | Warning | A data grid's parameters don't go together
TB014 | Usage | Warning | A hotkey's keys can't be used as written
TB015 | Usage | Warning | A form has OnSubmit beside OnValidSubmit or OnInvalidSubmit
TB016 | Usage | Warning | A TelemetryName is built from data
TB017 | Usage | Warning | A parameter was renamed
TB018 | Usage | Warning | An attribute isn't a parameter or an HTML attribute
TB019 | Usage | Warning | A PrerenderKey has no PrerenderJson in a trimmed app
TB020 | Usage | Warning | An attribute's quotes end early
TB021 | Usage | Warning | A hotkey's keys belong to the browser
TB022 | Usage | Info | A hotkey's keys don't work for everyone
TB023 | Accessibility | Info | Only a pointer can click a data grid's rows
TB024 | Accessibility | Info | The keyboard can't show a tooltip
