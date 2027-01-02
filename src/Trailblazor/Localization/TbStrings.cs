using System.Collections.Frozen;

namespace Trailblazor;

/// <summary>The keys of Trailblazor's built-in strings, for <see cref="ITbLocalizer"/> and
/// <see cref="TrailblazorOptions.Strings"/>. Each summary gives the English text, with what its placeholders hold.
/// </summary>
public static class TbStrings
{
    /// <summary>"Close": names an alert's close button.</summary>
    public const string AlertClose = "Alert.Close";

    /// <summary>"Notice": names a banner with no title for screen readers.</summary>
    public const string BannerLabel = "Banner.Label";

    /// <summary>"Close": names a banner's close button.</summary>
    public const string BannerClose = "Banner.Close";

    /// <summary>"Previous slide": names a carousel's previous button.</summary>
    public const string CarouselPrevious = "Carousel.Previous";

    /// <summary>"Next slide": names a carousel's next button.</summary>
    public const string CarouselNext = "Carousel.Next";

    /// <summary>"Slide {0}": names a carousel's button that shows a slide; {0} is the slide's number.</summary>
    public const string CarouselSlide = "Carousel.Slide";

    /// <summary>"{0} of {1}": names a carousel's slide; {0} is its number and {1} the number of slides.</summary>
    public const string CarouselSlideOf = "Carousel.SlideOf";

    /// <summary>"Stop slide rotation": names the button that stops a carousel turning its slides.</summary>
    public const string CarouselStop = "Carousel.Stop";

    /// <summary>"Start slide rotation": names the button that starts a carousel turning its slides again.</summary>
    public const string CarouselStart = "Carousel.Start";

    /// <summary>"Choose slide to display": names a carousel's group of buttons that pick a slide.</summary>
    public const string CarouselPicker = "Carousel.Picker";

    /// <summary>"Data table": the control under a chart that opens its values as a table.</summary>
    public const string ChartTable = "Chart.Table";

    /// <summary>"No data": shown in place of a chart's plot when it has no items or no series.</summary>
    public const string ChartEmpty = "Chart.Empty";

    /// <summary>"Every series is hidden": shown in place of a chart's plot when all of its series are hidden.
    /// </summary>
    public const string ChartAllHidden = "Chart.AllHidden";

    /// <summary>"(hidden)": what screen readers hear after a hidden series' name in a chart's legend that has no
    /// buttons.</summary>
    public const string ChartHidden = "Chart.Hidden";

    /// <summary>"{0}: {1}": what screen readers hear for a chart's drawing; {0} is the kind of chart and {1} its
    /// series' names.</summary>
    public const string ChartSummary = "Chart.Summary";

    /// <summary>"{0}, {1}: {2}, {3} of {4}": what screen readers hear for a chart's point; {0} is its place, {1}
    /// its series, {2} its value or the text TooltipText gives it, {3} its position along the chart and {4} the
    /// number of places.</summary>
    public const string ChartPoint = "Chart.Point";

    /// <summary>"No value": what a chart's tooltip shows for a series with no value at a place.</summary>
    public const string ChartNoValue = "Chart.NoValue";

    /// <summary>"{0} ({1})": on a chart with two value axes, a series' name with the title of the axis it reads
    /// against, in the data table's heading and what screen readers hear for a point. <c>{0}</c> is the name and
    /// <c>{1}</c> the title, as in "Cumulative share (Share of complaints)".</summary>
    public const string ChartSeriesOnAxis = "Chart.SeriesOnAxis";

    /// <summary>"Bar chart": the kind of a chart with only bar series, in <see cref="ChartSummary"/>.</summary>
    public const string ChartBars = "Chart.Bars";

    /// <summary>"Line chart": the kind of a chart with only line series, or with a mix of lines, areas and
    /// scatters, in <see cref="ChartSummary"/>.</summary>
    public const string ChartLines = "Chart.Lines";

    /// <summary>"Area chart": the kind of a chart with only area series, in <see cref="ChartSummary"/>.</summary>
    public const string ChartAreas = "Chart.Areas";

    /// <summary>"Scatter chart": the kind of a chart with only scatter series, in <see cref="ChartSummary"/>.
    /// </summary>
    public const string ChartScatter = "Chart.Scatter";

    /// <summary>"{0}: {1}": what a chart writes for a reference line. <c>{0}</c> is its name and <c>{1}</c> its
    /// value or its place along the items, as in "Target: 60" or "Storm: Thu".</summary>
    public const string ChartReferenceLine = "Chart.ReferenceLine";

    /// <summary>"{0}: {1} to {2}": what a chart writes for a reference band. <c>{0}</c> is its name, and
    /// <c>{1}</c> and <c>{2}</c> the values or places it runs between, as in "Normal: 20 to 40".</summary>
    public const string ChartReferenceBand = "Chart.ReferenceBand";

    /// <summary>"Zoom in": names the button that zooms in on a zoomable chart.</summary>
    public const string ChartZoomIn = "Chart.ZoomIn";

    /// <summary>"Zoom out": names the button that zooms out on a zoomable chart.</summary>
    public const string ChartZoomOut = "Chart.ZoomOut";

    /// <summary>"Move back": names the button that moves a zoomed chart's view back along its scale.</summary>
    public const string ChartMoveBack = "Chart.MoveBack";

    /// <summary>"Move forward": names the button that moves a zoomed chart's view forward along its scale.</summary>
    public const string ChartMoveForward = "Chart.MoveForward";

    /// <summary>"Show all": the button that shows all of a zoomed chart's scale again.</summary>
    public const string ChartShowAll = "Chart.ShowAll";

    /// <summary>"Showing {0} to {1}": says what part of a zoomable chart's scale is shown. <c>{0}</c> and <c>{1}</c>
    /// are its ends, written as the items are, as in "Showing Jun 8 to Jun 20".</summary>
    public const string ChartView = "Chart.View";

    /// <summary>"Bar and line chart": the kind of a chart with bars beside lines, areas or scatters, in
    /// <see cref="ChartSummary"/>.</summary>
    public const string ChartBarsAndLines = "Chart.BarsAndLines";

    /// <summary>"Pie chart": the kind of a pie chart without a hole, in <see cref="ChartSummary"/>.</summary>
    public const string ChartPie = "Chart.Pie";

    /// <summary>"Donut chart": the kind of a pie chart with a hole, in <see cref="ChartSummary"/>.</summary>
    public const string ChartDonut = "Chart.Donut";

    /// <summary>"{0}: {1}, {2} of {3}": what screen readers hear for a pie chart's slice the keys are on, with its
    /// label, its value and share or the text TooltipText gives it, its position among the items and how many items
    /// there are.</summary>
    public const string ChartSlice = "Chart.Slice";

    /// <summary>"{0} ({1})": a pie chart slice's value and its share, in the tooltip and in the slice's name, unless
    /// TooltipText gives the slice a text.</summary>
    public const string ChartValueAndShare = "Chart.ValueAndShare";

    /// <summary>"Value": heads the column of values in a pie chart's data table.</summary>
    public const string ChartValue = "Chart.Value";

    /// <summary>"Share": heads the column of shares in a pie chart's data table.</summary>
    public const string ChartShare = "Chart.Share";

    /// <summary>"No value": shown in a gauge, and read out for it, while it has no value.</summary>
    public const string GaugeNoValue = "Gauge.NoValue";

    /// <summary>"{0}, {1}": what screen readers hear for a gauge whose value is in a named range. <c>{0}</c> is
    /// the value's text and <c>{1}</c> the range's name, as in "72%, High".</summary>
    public const string GaugeValueInRange = "Gauge.ValueInRange";

    /// <summary>"{0}, target {1}": what screen readers hear for a linear gauge with a target. <c>{0}</c> is what it
    /// says without one and <c>{1}</c> the target's text, as in "72%, High, target 80%".</summary>
    public const string GaugeValueWithTarget = "Gauge.ValueWithTarget";

    /// <summary>"up {0} {1}": what screen readers hear for a statistic's rise. <c>{0}</c> is the change's text and
    /// <c>{1}</c> the statistic's DeltaLabel, which may be empty, as in "up 12% from last month".</summary>
    public const string StatisticUp = "Statistic.Up";

    /// <summary>"down {0} {1}": what screen readers hear for a statistic's fall. <c>{0}</c> is the change's text
    /// without its sign and <c>{1}</c> the statistic's DeltaLabel, which may be empty, as in "down 3% from last
    /// month".</summary>
    public const string StatisticDown = "Statistic.Down";

    /// <summary>"no change {1}": what screen readers hear for a statistic's change that is zero in its format.
    /// <c>{1}</c> is the statistic's DeltaLabel, which may be empty, as in "no change from last month".</summary>
    public const string StatisticNoChange = "Statistic.NoChange";

    /// <summary>"Loading…": what screen readers hear in place of a statistic's value while it loads.</summary>
    public const string StatisticLoading = "Statistic.Loading";

    /// <summary>"Message": names the box a chat's user types in.</summary>
    public const string ChatMessage = "Chat.Message";

    /// <summary>"Send": the chat composer's send button.</summary>
    public const string ChatSend = "Chat.Send";

    /// <summary>"Stop": the chat composer's button that stops a reply while it streams.</summary>
    public const string ChatStop = "Chat.Stop";

    /// <summary>"Sending…": shown under a chat message on its way.</summary>
    public const string ChatSending = "Chat.Sending";

    /// <summary>"Sent": shown under a chat message that was sent.</summary>
    public const string ChatSent = "Chat.Sent";

    /// <summary>"Not sent": shown under a chat message that wasn't sent.</summary>
    public const string ChatNotSent = "Chat.NotSent";

    /// <summary>"Retry": the button under a failed chat message that sends it again.</summary>
    public const string ChatRetry = "Chat.Retry";

    /// <summary>"A message wasn't sent.": read out when a chat message fails to send.</summary>
    public const string ChatSendFailed = "Chat.SendFailed";

    /// <summary>"Attach files": the chat composer's attach button.</summary>
    public const string ChatAttach = "Chat.Attach";

    /// <summary>"Attachments": names a chat's list of files chosen to send.</summary>
    public const string ChatAttachments = "Chat.Attachments";

    /// <summary>"Suggestions": names a chat's group of quick replies.</summary>
    public const string ChatSuggestions = "Chat.Suggestions";

    /// <summary>"{0} is typing…": shown under a chat's messages while one person types, and read out when they start;
    /// {0} is their name.</summary>
    public const string ChatTyping = "Chat.Typing";

    /// <summary>"{0} and {1} are typing…": shown while several people type, and read out when another one starts; {0}
    /// is the list of all but the last name, and {1} the last name.</summary>
    public const string ChatTypingMany = "Chat.TypingMany";

    /// <summary>"Newest messages": the button that goes back to the newest message after scrolling up.</summary>
    public const string ChatNewest = "Chat.Newest";

    /// <summary>"Messages": names a chat's feed of messages, inside its region.</summary>
    public const string ChatMessages = "Chat.Messages";

    /// <summary>"Generate": an AI prompt's button that sends the prompt.</summary>
    public const string AiPromptGenerate = "AiPrompt.Generate";

    /// <summary>"Stop": an AI prompt's button that stops a response while it generates.</summary>
    public const string AiPromptStop = "AiPrompt.Stop";

    /// <summary>"Suggestions": names an AI prompt's group of suggested prompts.</summary>
    public const string AiPromptSuggestions = "AiPrompt.Suggestions";

    /// <summary>"Responses": names an AI prompt's list of responses.</summary>
    public const string AiPromptResponses = "AiPrompt.Responses";

    /// <summary>"Copy": copies a response's text.</summary>
    public const string AiPromptCopy = "AiPrompt.Copy";

    /// <summary>"Retry": generates a response again for the same prompt.</summary>
    public const string AiPromptRetry = "AiPrompt.Retry";

    /// <summary>"Insert": hands a response's text to the app, such as into the document being written.</summary>
    public const string AiPromptInsert = "AiPrompt.Insert";

    /// <summary>"Generating a response": read out when a response starts.</summary>
    public const string AiPromptGenerating = "AiPrompt.Generating";

    /// <summary>"Response ready": read out when a response is done.</summary>
    public const string AiPromptDone = "AiPrompt.Done";

    /// <summary>"Response stopped": read out when the user stops a response.</summary>
    public const string AiPromptStopped = "AiPrompt.Stopped";

    /// <summary>"Couldn't generate a response. Try again.": shown on a failed response and read out.</summary>
    public const string AiPromptFailed = "AiPrompt.Failed";

    /// <summary>"Copied": read out once a response is copied.</summary>
    public const string AiPromptCopied = "AiPrompt.Copied";

    /// <summary>"Accept": puts an inline AI prompt's suggestion in place of the text it works on.</summary>
    public const string AiPromptAccept = "AiPrompt.Accept";

    /// <summary>"Reject": closes an inline AI prompt and leaves the text as it was.</summary>
    public const string AiPromptReject = "AiPrompt.Reject";

    /// <summary>"Original": the caption over the text an inline AI prompt works on.</summary>
    public const string AiPromptOriginal = "AiPrompt.Original";

    /// <summary>"Suggested": the caption over an inline AI prompt's suggestion.</summary>
    public const string AiPromptSuggested = "AiPrompt.Suggested";

    /// <summary>"{0} of {1}": a Kanban column's count against its limit; {0} is the cards in it and {1} the limit.
    /// </summary>
    public const string KanbanCount = "Kanban.Count";

    /// <summary>"{0} is full: its limit is {1}.": why a card can't move into a full Kanban column; {0} is the
    /// column's title, or for a lane's cell with its own limits, its name, such as "Doing, Urgent", and {1} its limit.
    /// </summary>
    public const string KanbanFull = "Kanban.Full";

    /// <summary>"{0} can't go under its minimum of {1}.": why a card can't move out of a Kanban column at or under its
    /// minimum; {0} is the column's title, or for a lane's cell with its own limits, its name, such as "Doing, Urgent",
    /// and {1} its minimum.</summary>
    public const string KanbanAtMinimum = "Kanban.AtMinimum";

    /// <summary>"Under the minimum of {0}": shown in a Kanban column's header while it holds fewer cards than its
    /// minimum; {0} is the minimum.</summary>
    public const string KanbanUnder = "Kanban.Under";

    /// <summary>"{0} is over its limit of {1}.": read out when a card moves into a full Kanban column; {0} is the
    /// column's title, or for a lane's cell with its own limits, its name, such as "Doing, Urgent", and {1} its limit.
    /// </summary>
    public const string KanbanOverLimit = "Kanban.OverLimit";

    /// <summary>"{0} is under its minimum of {1}.": read out when a card moves out of a Kanban column at or under its
    /// minimum; {0} is the column's title, or for a lane's cell with its own limits, its name, such as "Doing, Urgent",
    /// and {1} its minimum.</summary>
    public const string KanbanUnderMinimum = "Kanban.UnderMinimum";

    /// <summary>"Select {0}": names the checkbox that selects a Kanban card; {0} is the card's label.</summary>
    public const string KanbanSelect = "Kanban.Select";

    /// <summary>"{0} selected.": read out when a shortcut on a Kanban card's body selects the card; {0} is the card's
    /// label.</summary>
    public const string KanbanSelected = "Kanban.Selected";

    /// <summary>"{0} deselected.": read out when a shortcut on a Kanban card's body deselects the card; {0} is the
    /// card's label.</summary>
    public const string KanbanDeselected = "Kanban.Deselected";

    /// <summary>"Cards in {0}": names the button that collapses a Kanban column and opens it again, whose
    /// aria-expanded says which; {0} is the column's title.</summary>
    public const string KanbanCards = "Kanban.Cards";

    /// <summary>"{0}, more choices": names a cascader's choice that opens more choices; {0} is its text.</summary>
    public const string CascaderMore = "Cascader.More";

    /// <summary>"Results: {0}": read out with the number of paths that match what was typed in a cascader.</summary>
    public const string CascaderResults = "Cascader.Results";

    /// <summary>"No matches": shown when no path matches what was typed in a cascader.</summary>
    public const string CascaderNoResults = "Cascader.NoResults";

    /// <summary>"Nothing to choose from": shown in a cascader's first list when it has no choices.</summary>
    public const string CascaderEmpty = "Cascader.Empty";

    /// <summary>"Clear": names a cascader's clear button.</summary>
    public const string CascaderClear = "Cascader.Clear";

    /// <summary>"Suggestions: {0}": read out as a mention input's suggestions come in; {0} is how many.</summary>
    public const string MentionInputSuggestions = "MentionInput.Suggestions";

    /// <summary>"Couldn't load suggestions.": shown in the list and read out when a mention input's search fails.
    /// </summary>
    public const string MentionInputSearchFailed = "MentionInput.SearchFailed";

    /// <summary>"Previous image": names a lightbox's previous button.</summary>
    public const string LightboxPrevious = "Lightbox.Previous";

    /// <summary>"Next image": names a lightbox's next button.</summary>
    public const string LightboxNext = "Lightbox.Next";

    /// <summary>"Zoom in": names a lightbox's zoom in button.</summary>
    public const string LightboxZoomIn = "Lightbox.ZoomIn";

    /// <summary>"Zoom out": names a lightbox's zoom out button.</summary>
    public const string LightboxZoomOut = "Lightbox.ZoomOut";

    /// <summary>"Fit to window": names a lightbox's button that undoes zoom and rotation.</summary>
    public const string LightboxFit = "Lightbox.Fit";

    /// <summary>"Rotate left": names a lightbox's button that turns the image a quarter turn counterclockwise.
    /// </summary>
    public const string LightboxRotateLeft = "Lightbox.RotateLeft";

    /// <summary>"Rotate right": names a lightbox's button that turns the image a quarter turn clockwise.</summary>
    public const string LightboxRotateRight = "Lightbox.RotateRight";

    /// <summary>"{0} of {1}": shows which image a lightbox shows; {0} is its number and {1} the number of images.
    /// </summary>
    public const string LightboxPosition = "Lightbox.Position";

    /// <summary>"{0}, {1} of {2}": read out when a lightbox shows another image; {0} is its alt text, {1} its number
    /// and {2} the number of images.</summary>
    public const string LightboxShown = "Lightbox.Shown";

    /// <summary>"Loading image…": read out while a lightbox's image is slow to load.</summary>
    public const string LightboxLoading = "Lightbox.Loading";

    /// <summary>"Couldn't load this image.": shown and read out in place of a lightbox's image that fails to load.
    /// </summary>
    public const string LightboxLoadFailed = "Lightbox.LoadFailed";

    /// <summary>"{0}%": shows a lightbox's zoom, where 100% fits the image to the window.</summary>
    public const string LightboxZoom = "Lightbox.Zoom";

    /// <summary>"Navigation": names an app shell's menu button and titles its navigation drawer.</summary>
    public const string AppShellMenu = "AppShell.Menu";

    /// <summary>"Main": names an app shell's navigation landmark, heard as "Main navigation".</summary>
    public const string AppShellNavigation = "AppShell.Navigation";

    /// <summary>"Side panel": names an app shell's aside landmark and titles its drawer.</summary>
    public const string AppShellAside = "AppShell.Aside";

    /// <summary>"Skip to content": the text of an app shell's link that skips to the page's content.</summary>
    public const string AppShellSkipToContent = "AppShell.SkipToContent";

    /// <summary>"Clear": names an autocomplete's clear button.</summary>
    public const string AutocompleteClear = "Autocomplete.Clear";

    /// <summary>"Searching…": shown while an autocomplete waits for suggestions.</summary>
    public const string AutocompleteSearching = "Autocomplete.Searching";

    /// <summary>"No matches": shown when an autocomplete finds nothing.</summary>
    public const string AutocompleteNoResults = "Autocomplete.NoResults";

    /// <summary>"Couldn't load suggestions.": shown and read out when an autocomplete's search fails.</summary>
    public const string AutocompleteSearchFailed = "Autocomplete.SearchFailed";

    /// <summary>"Type to search": shown before the user has typed enough for suggestions.</summary>
    public const string AutocompleteTypeToSearch = "Autocomplete.TypeToSearch";

    /// <summary>"Suggestions: {0}": announced when suggestions arrive; {0} is how many.</summary>
    public const string AutocompleteResults = "Autocomplete.Results";

    /// <summary>"Use “{0}”": names a free-text autocomplete's option that takes the typed text; {0} is the text.
    /// </summary>
    public const string AutocompleteUse = "Autocomplete.Use";

    /// <summary>"{0} more": names an avatar group's count of the people not shown; {0} is how many.</summary>
    public const string AvatarGroupMore = "AvatarGroup.More";

    /// <summary>"Breadcrumb": names a breadcrumb trail's navigation.</summary>
    public const string BreadcrumbsNavigation = "Breadcrumbs.Navigation";

    /// <summary>"More steps": names the "…" button that lists a breadcrumb trail's folded steps.</summary>
    public const string BreadcrumbsMore = "Breadcrumbs.More";

    /// <summary>"Remove": names the remove button of a chip with no text.</summary>
    public const string ChipRemove = "Chip.Remove";

    /// <summary>"Remove {0}": names a chip's remove button; {0} is the chip's text.</summary>
    public const string ChipRemoveNamed = "Chip.RemoveNamed";

    /// <summary>"Command palette": names a command palette's dialog.</summary>
    public const string CommandPaletteLabel = "CommandPalette.Label";

    /// <summary>"Type a command or search": the placeholder in a command palette's search box.</summary>
    public const string CommandPalettePlaceholder = "CommandPalette.Placeholder";

    /// <summary>"No matching commands": shown, and read out, when nothing in a command palette matches.</summary>
    public const string CommandPaletteNoResults = "CommandPalette.NoResults";

    /// <summary>"Results: {0}": announced when the number of a command palette's results changes; {0} is how many.
    /// </summary>
    public const string CommandPaletteResults = "CommandPalette.Results";

    /// <summary>"Couldn't load search results.": shown and read out when a command palette's search fails.</summary>
    public const string CommandPaletteSearchFailed = "CommandPalette.SearchFailed";

    /// <summary>"Search commands": describes a command palette's shortcut in a hotkeys help.</summary>
    public const string CommandPaletteShortcut = "CommandPalette.Shortcut";

    /// <summary>"Keyboard shortcuts": the title of the dialog that lists the page's hotkeys.</summary>
    public const string HotkeysHelpTitle = "HotkeysHelp.Title";

    /// <summary>"Show keyboard shortcuts": what the hotkey that opens the list of hotkeys does, as the list shows it.
    /// </summary>
    public const string HotkeysHelpShow = "HotkeysHelp.Show";

    /// <summary>"General": the heading of the hotkeys that have no group.</summary>
    public const string HotkeysHelpGeneral = "HotkeysHelp.General";

    /// <summary>"Keys": the heading screen readers hear for the column of keys in the list of hotkeys.</summary>
    public const string HotkeysHelpKeys = "HotkeysHelp.Keys";

    /// <summary>"Action": the heading screen readers hear for the column that says what each hotkey does.</summary>
    public const string HotkeysHelpAction = "HotkeysHelp.Action";

    /// <summary>"or": goes between a hotkey's alternate keys in the list of hotkeys, as in "E or Ctrl+E".</summary>
    public const string HotkeysHelpOr = "HotkeysHelp.Or";
    /// <summary>"Leave this page?": the title of the dialog that asks before the user leaves unsaved changes.</summary>
    public const string LeaveGuardTitle = "LeaveGuard.Title";

    /// <summary>"Changes you made won't be saved.": the message of the dialog that asks before the user leaves unsaved
    /// changes.</summary>
    public const string LeaveGuardMessage = "LeaveGuard.Message";

    /// <summary>"Leave": the button that leaves the page despite unsaved changes.</summary>
    public const string LeaveGuardLeave = "LeaveGuard.Leave";

    /// <summary>"Stay": the button that stays on the page with the unsaved changes.</summary>
    public const string LeaveGuardStay = "LeaveGuard.Stay";

    /// <summary>"Choose a color": names the button that opens a color picker's panel.</summary>
    public const string ColorPickerOpen = "ColorPicker.Open";

    /// <summary>"Pick a color from the screen": names the eyedropper button.</summary>
    public const string ColorPickerEyedropper = "ColorPicker.Eyedropper";

    /// <summary>"Clear": names a color picker's clear button.</summary>
    public const string ColorPickerClear = "ColorPicker.Clear";

    /// <summary>"Swatches": names the list of preset colors.</summary>
    public const string ColorPickerSwatches = "ColorPicker.Swatches";

    /// <summary>"Hue": names the hue slider.</summary>
    public const string ColorPickerHue = "ColorPicker.Hue";

    /// <summary>"Saturation": names the saturation axis of the color area.</summary>
    public const string ColorPickerSaturation = "ColorPicker.Saturation";

    /// <summary>"Brightness": names the brightness axis of the color area.</summary>
    public const string ColorPickerBrightness = "ColorPicker.Brightness";

    /// <summary>"Opacity": names the alpha slider.</summary>
    public const string ColorPickerAlpha = "ColorPicker.Alpha";

    /// <summary>"Red": names the red channel field.</summary>
    public const string ColorPickerRed = "ColorPicker.Red";

    /// <summary>"Green": names the green channel field.</summary>
    public const string ColorPickerGreen = "ColorPicker.Green";

    /// <summary>"Blue": names the blue channel field.</summary>
    public const string ColorPickerBlue = "ColorPicker.Blue";

    /// <summary>"Enter a color as #RRGGBB.": shown when the color can't be read.</summary>
    public const string ColorPickerBadColor = "ColorPicker.BadColor";

    /// <summary>"Choose one of the palette's colors.": shown when a palette-only field is given another color.
    /// </summary>
    public const string ColorPickerNotInPalette = "ColorPicker.NotInPalette";

    /// <summary>"Previous month": names a calendar's button that shows the month before.</summary>
    public const string CalendarPreviousMonth = "Calendar.PreviousMonth";

    /// <summary>"Next month": names a calendar's button that shows the month after.</summary>
    public const string CalendarNextMonth = "Calendar.NextMonth";

    /// <summary>"Previous year": names a calendar's button that shows the year before, while months are shown.
    /// </summary>
    public const string CalendarPreviousYear = "Calendar.PreviousYear";

    /// <summary>"Next year": names a calendar's button that shows the year after, while months are shown.</summary>
    public const string CalendarNextYear = "Calendar.NextYear";

    /// <summary>"Previous decade": names a calendar's button that shows the decade before, while years are shown.
    /// </summary>
    public const string CalendarPreviousDecade = "Calendar.PreviousDecade";

    /// <summary>"Next decade": names a calendar's button that shows the decade after, while years are shown.</summary>
    public const string CalendarNextDecade = "Calendar.NextDecade";

    /// <summary>"{0}, choose a month": names a calendar's title button while days are shown, which shows the year's
    /// months; {0} is the month and year.</summary>
    public const string CalendarChooseMonth = "Calendar.ChooseMonth";

    /// <summary>"{0}, choose a year": names a calendar's title button while months are shown, which shows the
    /// decade's years; {0} is the year.</summary>
    public const string CalendarChooseYear = "Calendar.ChooseYear";

    /// <summary>"Wk": heads a calendar's column of week numbers.</summary>
    public const string CalendarWeekShort = "Calendar.WeekShort";

    /// <summary>"Week": the full name of a calendar's column of week numbers, which screen readers can say in place of
    /// its heading.</summary>
    public const string CalendarWeek = "Calendar.Week";

    /// <summary>"Week {0}": the full name of a week's row in a calendar, which screen readers can say in place of its
    /// number; {0} is the number.</summary>
    public const string CalendarWeekNumber = "Calendar.WeekNumber";

    /// <summary>"selected": added to the name of the chosen day, month or year in a calendar.</summary>
    public const string CalendarSelected = "Calendar.Selected";

    /// <summary>"New range canceled.": said when Escape drops a range calendar's start before its end is picked.
    /// </summary>
    public const string CalendarRangeCanceled = "Calendar.RangeCanceled";

    /// <summary>"Choose a date": names a date picker's button that opens the calendar, and the calendar.</summary>
    public const string DatePickerOpen = "DatePicker.Open";

    /// <summary>"Clear": names a date picker's button that clears the date.</summary>
    public const string DatePickerClear = "DatePicker.Clear";

    /// <summary>"Enter the date as {0}.": shown when a date picker can't read the typed date; {0} is the format, such as
    /// MM/DD/YYYY.</summary>
    public const string DatePickerBadDate = "DatePicker.BadDate";

    /// <summary>"D": the letter for a day in a date format hint, such as the D in MM/DD/YYYY; French uses J.</summary>
    public const string DateHintDay = "Date.HintDay";

    /// <summary>"M": the letter for a month in a date format hint, such as the M in MM/DD/YYYY.</summary>
    public const string DateHintMonth = "Date.HintMonth";

    /// <summary>"Y": the letter for a year in a date format hint, such as the Y in MM/DD/YYYY; German uses J.</summary>
    public const string DateHintYear = "Date.HintYear";

    /// <summary>"Not set": what screen readers hear for a value that's missing, shown as a dash.</summary>
    public const string EmptyValue = "Value.Empty";

    /// <summary>"UTC{0}": a timestamp's zone when the app has no abbreviation for it; {0} is the offset, such as "−5",
    /// or nothing at UTC itself.</summary>
    public const string TimestampZone = "Timestamp.Zone";

    /// <summary>"just now": a relative timestamp less than 45 seconds from now, either way.</summary>
    public const string TimestampJustNow = "Timestamp.JustNow";

    /// <summary>"{0} minutes ago": a relative timestamp of a past moment; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="TimestampMinutesAgoOne"/> as its one-form.</summary>
    public const string TimestampMinutesAgo = "Timestamp.MinutesAgo";

    /// <summary>"1 minute ago": the one-form of <see cref="TimestampMinutesAgo"/>.</summary>
    public const string TimestampMinutesAgoOne = "Timestamp.MinutesAgoOne";

    /// <summary>"in {0} minutes": a relative timestamp of a moment ahead; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="TimestampInMinutesOne"/> as its one-form.</summary>
    public const string TimestampInMinutes = "Timestamp.InMinutes";

    /// <summary>"in 1 minute": the one-form of <see cref="TimestampInMinutes"/>.</summary>
    public const string TimestampInMinutesOne = "Timestamp.InMinutesOne";

    /// <summary>"{0} hours ago": a relative timestamp of a past moment; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="TimestampHoursAgoOne"/> as its one-form.</summary>
    public const string TimestampHoursAgo = "Timestamp.HoursAgo";

    /// <summary>"1 hour ago": the one-form of <see cref="TimestampHoursAgo"/>.</summary>
    public const string TimestampHoursAgoOne = "Timestamp.HoursAgoOne";

    /// <summary>"in {0} hours": a relative timestamp of a moment ahead; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="TimestampInHoursOne"/> as its one-form.</summary>
    public const string TimestampInHours = "Timestamp.InHours";

    /// <summary>"in 1 hour": the one-form of <see cref="TimestampInHours"/>.</summary>
    public const string TimestampInHoursOne = "Timestamp.InHoursOne";

    /// <summary>"{0} days ago": a relative timestamp of a past moment; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="TimestampDaysAgoOne"/> as its one-form.</summary>
    public const string TimestampDaysAgo = "Timestamp.DaysAgo";

    /// <summary>"1 day ago": the one-form of <see cref="TimestampDaysAgo"/>.</summary>
    public const string TimestampDaysAgoOne = "Timestamp.DaysAgoOne";

    /// <summary>"in {0} days": a relative timestamp of a moment ahead; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="TimestampInDaysOne"/> as its one-form.</summary>
    public const string TimestampInDays = "Timestamp.InDays";

    /// <summary>"in 1 day": the one-form of <see cref="TimestampInDays"/>.</summary>
    public const string TimestampInDaysOne = "Timestamp.InDaysOne";

    /// <summary>"{0} months ago": a relative timestamp of a past moment; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="TimestampMonthsAgoOne"/> as its one-form.</summary>
    public const string TimestampMonthsAgo = "Timestamp.MonthsAgo";

    /// <summary>"1 month ago": the one-form of <see cref="TimestampMonthsAgo"/>.</summary>
    public const string TimestampMonthsAgoOne = "Timestamp.MonthsAgoOne";

    /// <summary>"in {0} months": a relative timestamp of a moment ahead; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="TimestampInMonthsOne"/> as its one-form.</summary>
    public const string TimestampInMonths = "Timestamp.InMonths";

    /// <summary>"in 1 month": the one-form of <see cref="TimestampInMonths"/>.</summary>
    public const string TimestampInMonthsOne = "Timestamp.InMonthsOne";

    /// <summary>"{0} years ago": a relative timestamp of a past moment; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="TimestampYearsAgoOne"/> as its one-form.</summary>
    public const string TimestampYearsAgo = "Timestamp.YearsAgo";

    /// <summary>"1 year ago": the one-form of <see cref="TimestampYearsAgo"/>.</summary>
    public const string TimestampYearsAgoOne = "Timestamp.YearsAgoOne";

    /// <summary>"in {0} years": a relative timestamp of a moment ahead; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="TimestampInYearsOne"/> as its one-form.</summary>
    public const string TimestampInYears = "Timestamp.InYears";

    /// <summary>"in 1 year": the one-form of <see cref="TimestampInYears"/>.</summary>
    public const string TimestampInYearsOne = "Timestamp.InYearsOne";

    /// <summary>"Go now": the button that runs a countdown's action at once.</summary>
    public const string CountdownGoNow = "Countdown.GoNow";

    /// <summary>"Stay on this page": the button that stops a countdown.</summary>
    public const string CountdownStay = "Countdown.Stay";

    /// <summary>"Stayed on this page": shown in place of a countdown that was stopped.</summary>
    public const string CountdownStayed = "Countdown.Stayed";

    /// <summary>"{0} seconds": the time a countdown has left, under a minute; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="CountdownSecondsOne"/> as its one-form.</summary>
    public const string CountdownSeconds = "Countdown.Seconds";

    /// <summary>"1 second": the one-form of <see cref="CountdownSeconds"/>.</summary>
    public const string CountdownSecondsOne = "Countdown.SecondsOne";

    /// <summary>"{0} minutes": the time a countdown has left, a minute or more, rounded up; {0} is how many. Asked
    /// for through <see cref="ITbLocalizer.Plural"/>, with <see cref="CountdownMinutesOne"/> as its one-form.</summary>
    public const string CountdownMinutes = "Countdown.Minutes";

    /// <summary>"1 minute": the one-form of <see cref="CountdownMinutes"/>.</summary>
    public const string CountdownMinutesOne = "Countdown.MinutesOne";

    /// <summary>"Fix these to continue": the heading of a validation summary.</summary>
    public const string ValidationSummaryTitle = "ValidationSummary.Title";

    /// <summary>"Copy": a copy button's words, and its name when it shows only its icon.</summary>
    public const string CopyButtonCopy = "CopyButton.Copy";

    /// <summary>"Copied": shown and announced for a moment after a copy button copies.</summary>
    public const string CopyButtonCopied = "CopyButton.Copied";

    /// <summary>"Couldn't copy": shown and announced for a moment when the browser refuses a copy button's copy.
    /// </summary>
    public const string CopyButtonFailed = "CopyButton.Failed";

    /// <summary>"{0} can't be chosen.": shown when a date is outside Min and Max, or IsDateDisabled rules it out; {0} is
    /// the date.</summary>
    public const string DatePickerUnavailable = "DatePicker.Unavailable";

    /// <summary>"Choose a time from {0} to {1}.": shown when a time is outside a time picker's Min and Max; {0} and
    /// {1} are the earliest and latest times.</summary>
    public const string TimePickerOutOfRange = "TimePicker.OutOfRange";

    /// <summary>"Choose {0} or later.": shown when a time, or a date and time, is before a picker's Min and there is no
    /// Max; {0} is the earliest.</summary>
    public const string TimePickerAtLeast = "TimePicker.AtLeast";

    /// <summary>"Choose {0} or earlier.": shown when a time, or a date and time, is after a picker's Max and there is
    /// no Min; {0} is the latest.</summary>
    public const string TimePickerAtMost = "TimePicker.AtMost";

    /// <summary>"{0} can't be chosen.": shown when a picker's <c>IsTimeDisabled</c> rules out a time, or a date and
    /// time; {0} is what was chosen.</summary>
    public const string TimePickerUnavailable = "TimePicker.Unavailable";

    /// <summary>"Choose a time": names the button that opens a time picker's or date-time picker's list of
    /// times.</summary>
    public const string TimePickerOpen = "TimePicker.Open";

    /// <summary>"Clear": names a time picker's button that clears the time.</summary>
    public const string TimePickerClear = "TimePicker.Clear";

    /// <summary>"Date": names a date-time picker's date box.</summary>
    public const string DateTimePickerDate = "DateTimePicker.Date";

    /// <summary>"Time": names a date-time picker's time box.</summary>
    public const string DateTimePickerTime = "DateTimePicker.Time";

    /// <summary>"Choose a date and time from {0} to {1}.": shown when a date-time picker's value is outside its Min
    /// and Max; {0} and {1} are the earliest and latest.</summary>
    public const string DateTimePickerOutOfRange = "DateTimePicker.OutOfRange";

    /// <summary>"Start date": names a date range's start field, and is added to the start day's name in the calendar.
    /// </summary>
    public const string DateRangePickerStart = "DateRangePicker.Start";

    /// <summary>"End date": names a date range's end field, and is added to the end day's name in the calendar.
    /// </summary>
    public const string DateRangePickerEnd = "DateRangePicker.End";

    /// <summary>"in range": added to the name of each day between a date range's start and end in the calendar.
    /// </summary>
    public const string DateRangePickerInRange = "DateRangePicker.InRange";

    /// <summary>"Choose dates": names the button that opens the calendar.</summary>
    public const string DateRangePickerOpen = "DateRangePicker.Open";

    /// <summary>"Previous month": names the calendar's previous-month button.</summary>
    public const string DateRangePickerPreviousMonth = "DateRangePicker.PreviousMonth";

    /// <summary>"Next month": names the calendar's next-month button.</summary>
    public const string DateRangePickerNextMonth = "DateRangePicker.NextMonth";

    /// <summary>"Presets": names the list of preset ranges.</summary>
    public const string DateRangePickerPresets = "DateRangePicker.Presets";

    /// <summary>"Clear": names a date range's clear button.</summary>
    public const string DateRangePickerClear = "DateRangePicker.Clear";

    /// <summary>"Now choose the end date.": announced once the start date is chosen.</summary>
    public const string DateRangePickerChooseEnd = "DateRangePicker.ChooseEnd";

    /// <summary>"{0} to {1}": announced once the end date is chosen; {0} and {1} are the two dates.</summary>
    public const string DateRangePickerChosen = "DateRangePicker.Chosen";

    /// <summary>"Enter the start date as {0}.": shown when the start can't be read; {0} is the date format.</summary>
    public const string DateRangePickerBadStart = "DateRangePicker.BadStart";

    /// <summary>"Enter the end date as {0}.": shown when the end can't be read; {0} is the date format.</summary>
    public const string DateRangePickerBadEnd = "DateRangePicker.BadEnd";

    /// <summary>"{0} can't be chosen.": shown for a date the rules leave out; {0} is the date.</summary>
    public const string DateRangePickerUnavailable = "DateRangePicker.Unavailable";

    /// <summary>"The end date is before the start date.": shown for a range that runs backwards.</summary>
    public const string DateRangePickerEndBeforeStart = "DateRangePicker.EndBeforeStart";

    /// <summary>"The range must be at least {0} days long.": said once the start is chosen, and shown for a range
    /// that's too short; {0} is the fewest days. Asked for through <see cref="ITbLocalizer.Plural"/>, with
    /// <see cref="DateRangePickerTooShortOne"/> as its one-form.</summary>
    public const string DateRangePickerTooShort = "DateRangePicker.TooShort";

    /// <summary>"The range must be at least 1 day long.": the one-form of <see cref="DateRangePickerTooShort"/>.
    /// </summary>
    public const string DateRangePickerTooShortOne = "DateRangePicker.TooShortOne";

    /// <summary>"The range must be at most {0} days long.": said once the start is chosen, and shown for a range
    /// that's too long; {0} is the most days. Asked for through <see cref="ITbLocalizer.Plural"/>, with
    /// <see cref="DateRangePickerTooLongOne"/> as its one-form.</summary>
    public const string DateRangePickerTooLong = "DateRangePicker.TooLong";

    /// <summary>"The range must be at most 1 day long.": the one-form of <see cref="DateRangePickerTooLong"/>.
    /// </summary>
    public const string DateRangePickerTooLongOne = "DateRangePicker.TooLongOne";

    /// <summary>"Close": names a dialog's close button.</summary>
    public const string DialogClose = "Dialog.Close";

    /// <summary>"Minimize": names a dialog's minimize button.</summary>
    public const string DialogMinimize = "Dialog.Minimize";

    /// <summary>"Maximize": names a dialog's maximize button.</summary>
    public const string DialogMaximize = "Dialog.Maximize";

    /// <summary>"Restore": names the minimize or maximize button of a dialog that is minimized or maximized.</summary>
    public const string DialogRestore = "Dialog.Restore";

    /// <summary>"Move": names a dialog's Move button and menu.</summary>
    public const string DialogMove = "Dialog.Move";

    /// <summary>"Arrow keys move the dialog.": describes the Move button.</summary>
    public const string DialogMoveHint = "Dialog.MoveHint";

    /// <summary>"Resize": names a dialog's Resize button and menu.</summary>
    public const string DialogResize = "Dialog.Resize";

    /// <summary>"Arrow keys resize the dialog.": describes the Resize button.</summary>
    public const string DialogResizeHint = "Dialog.ResizeHint";

    /// <summary>"Center": the Move menu's item for <see cref="DialogPosition.Center"/>.</summary>
    public const string DialogPositionCenter = "Dialog.Position.Center";

    /// <summary>"Top": the Move menu's item for <see cref="DialogPosition.Top"/>.</summary>
    public const string DialogPositionTop = "Dialog.Position.Top";

    /// <summary>"Bottom": the Move menu's item for <see cref="DialogPosition.Bottom"/>.</summary>
    public const string DialogPositionBottom = "Dialog.Position.Bottom";

    /// <summary>"Start": the Move menu's item for <see cref="DialogPosition.Start"/>.</summary>
    public const string DialogPositionStart = "Dialog.Position.Start";

    /// <summary>"End": the Move menu's item for <see cref="DialogPosition.End"/>.</summary>
    public const string DialogPositionEnd = "Dialog.Position.End";

    /// <summary>"Top start": the Move menu's item for <see cref="DialogPosition.TopStart"/>.</summary>
    public const string DialogPositionTopStart = "Dialog.Position.TopStart";

    /// <summary>"Top end": the Move menu's item for <see cref="DialogPosition.TopEnd"/>.</summary>
    public const string DialogPositionTopEnd = "Dialog.Position.TopEnd";

    /// <summary>"Bottom start": the Move menu's item for <see cref="DialogPosition.BottomStart"/>.</summary>
    public const string DialogPositionBottomStart = "Dialog.Position.BottomStart";

    /// <summary>"Bottom end": the Move menu's item for <see cref="DialogPosition.BottomEnd"/>.</summary>
    public const string DialogPositionBottomEnd = "Dialog.Position.BottomEnd";

    /// <summary>"Small": the Resize menu's item for <see cref="DialogSize.Small"/>.</summary>
    public const string DialogSizeSmall = "Dialog.Size.Small";

    /// <summary>"Medium": the Resize menu's item for <see cref="DialogSize.Medium"/>.</summary>
    public const string DialogSizeMedium = "Dialog.Size.Medium";

    /// <summary>"Large": the Resize menu's item for <see cref="DialogSize.Large"/>.</summary>
    public const string DialogSizeLarge = "Dialog.Size.Large";

    /// <summary>"Extra large": the Resize menu's item for <see cref="DialogSize.ExtraLarge"/>.</summary>
    public const string DialogSizeExtraLarge = "Dialog.Size.ExtraLarge";

    /// <summary>"OK": the confirm button of a dialog from <c>IDialogService</c>'s <c>ConfirmAsync</c>, <c>AlertAsync</c>
    /// or <c>PromptAsync</c>.</summary>
    public const string DialogConfirm = "Dialog.Confirm";

    /// <summary>"Cancel": the cancel button of a dialog from <c>IDialogService</c>'s <c>ConfirmAsync</c>,
    /// <c>AskAsync</c> or <c>PromptAsync</c>.</summary>
    public const string DialogCancel = "Dialog.Cancel";

    /// <summary>"{0} isn't valid.": shown when a field's text can't be read as its type; {0} is the field's label.
    /// </summary>
    public const string FieldInvalid = "Field.Invalid";

    /// <summary>"{0} is required.": shown when a <c>Required</c> field is empty; {0} is the field's label.</summary>
    public const string FieldRequired = "Field.Required";

    /// <summary>"The field": stands in for the label in a field's messages when it has none.</summary>
    public const string FieldUnnamed = "Field.Unnamed";

    /// <summary>"required": describes a required group or calendar to screen readers, since it can't carry
    /// <c>aria-required</c>.</summary>
    public const string FieldRequiredMark = "Field.RequiredMark";

    /// <summary>"Checking…": shown under a field that shows its validation status while a check of its value runs, and
    /// read out when the check of an edit takes a while.</summary>
    public const string FieldChecking = "Field.Checking";

    /// <summary>"Couldn't check {0}. Try again.": shown under a property grid's or data grid's editor when an async
    /// annotation of .NET 11 throws; <c>{0}</c> is the editor's label.</summary>
    public const string FieldCheckFailed = "Field.CheckFailed";

    /// <summary>"Drop files here, or click to choose them.": the file upload's drop zone.</summary>
    public const string FileUploadZone = "FileUpload.Zone";

    /// <summary>"Choose files": names the file upload's choose button.</summary>
    public const string FileUploadChoose = "FileUpload.Choose";

    /// <summary>"Drop a folder here, or click to choose one.": the drop zone of a file upload with <c>Folder</c>.
    /// </summary>
    public const string FileUploadZoneFolder = "FileUpload.ZoneFolder";

    /// <summary>"Choose a folder": names the choose button of a file upload with <c>Folder</c>.</summary>
    public const string FileUploadChooseFolder = "FileUpload.ChooseFolder";

    /// <summary>"Remove {0}": names a listed file's remove button; {0} is the file's name.</summary>
    public const string FileUploadRemove = "FileUpload.Remove";

    /// <summary>"Clear": names the button that removes every chosen file.</summary>
    public const string FileUploadClear = "FileUpload.Clear";

    /// <summary>"{0} files chosen.": announced after choosing; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="FileUploadChosenOne"/> as its one-form.</summary>
    public const string FileUploadChosen = "FileUpload.Chosen";

    /// <summary>"1 file chosen.": announced after choosing one file; {0}, if used, is the count.</summary>
    public const string FileUploadChosenOne = "FileUpload.ChosenOne";

    /// <summary>"{0} isn't one of {1}.": shown for a file of the wrong type; {0} is its name, {1} the allowed types.
    /// </summary>
    public const string FileUploadWrongType = "FileUpload.WrongType";

    /// <summary>"{0} is larger than {1}.": shown for a file over the size limit; {0} is its name, {1} the limit.
    /// </summary>
    public const string FileUploadTooLarge = "FileUpload.TooLarge";

    /// <summary>"{0} is already in the list.": shown for a file an appending file upload already lists; {0} is its
    /// name.</summary>
    public const string FileUploadAlreadyListed = "FileUpload.AlreadyListed";

    /// <summary>"{0} B": a file's size in bytes; {0} is the number.</summary>
    public const string FileUploadBytes = "FileUpload.Bytes";

    /// <summary>"{0} KB": a file's size in kilobytes; {0} is the number.</summary>
    public const string FileUploadKilobytes = "FileUpload.Kilobytes";

    /// <summary>"{0} MB": a file's size in megabytes; {0} is the number.</summary>
    public const string FileUploadMegabytes = "FileUpload.Megabytes";

    /// <summary>"{0} GB": a file's size in gigabytes; {0} is the number.</summary>
    public const string FileUploadGigabytes = "FileUpload.Gigabytes";

    /// <summary>"Choose at most {0} files.": shown when too many files are chosen; {0} is the limit and {1} how many
    /// there would be. Asked for through <see cref="ITbLocalizer.Plural"/>, with <see cref="FileUploadTooManyOne"/> as
    /// its one-form.</summary>
    public const string FileUploadTooMany = "FileUpload.TooMany";

    /// <summary>"Choose only one file.": shown when several files are chosen for a single-file upload; {0}, if used, is
    /// the limit, and {1} how many there would be.</summary>
    public const string FileUploadTooManyOne = "FileUpload.TooManyOne";

    /// <summary>"Upload": the file upload's button that sends the chosen files when it doesn't send them at once.
    /// </summary>
    public const string FileUploadUpload = "FileUpload.Upload";

    /// <summary>"Uploading {0}": a file's progress bar while it is sent; {0} is its name.</summary>
    public const string FileUploadUploading = "FileUpload.Uploading";

    /// <summary>"Cancel uploading {0}": the button that stops a file's upload; {0} is its name.</summary>
    public const string FileUploadCancel = "FileUpload.Cancel";

    /// <summary>"Retry {0}": the button that sends a failed or canceled file again; {0} is its name.</summary>
    public const string FileUploadRetry = "FileUpload.Retry";

    /// <summary>"Uploaded": what a sent or saved file shows.</summary>
    public const string FileUploadUploaded = "FileUpload.Uploaded";

    /// <summary>"Couldn't upload": what a file shows when its upload failed.</summary>
    public const string FileUploadFailed = "FileUpload.Failed";

    /// <summary>"Canceled": what a file shows when its upload was canceled.</summary>
    public const string FileUploadCanceled = "FileUpload.Canceled";

    /// <summary>"{0} uploaded.": said when a file is sent; {0} is its name.</summary>
    public const string FileUploadFileUploaded = "FileUpload.FileUploaded";

    /// <summary>"{0} didn't upload.": said when a file's upload fails; {0} is its name.</summary>
    public const string FileUploadFileFailed = "FileUpload.FileFailed";

    /// <summary>"Information about {0}": names a label's info button; {0} is the label's text.</summary>
    public const string LabelInfo = "Label.Info";

    /// <summary>"Nothing to choose from": shown in a list box when it has no options.</summary>
    public const string ListBoxEmpty = "ListBox.Empty";

    /// <summary>"{0} selected": said when one change chooses several options of a list box, such as Ctrl+A; {0} is
    /// how many options are chosen now.</summary>
    public const string ListBoxSelectedCount = "ListBox.SelectedCount";

    /// <summary>"Available": titles a transfer list's list of items not chosen.</summary>
    public const string TransferListAvailable = "TransferList.Available";

    /// <summary>"Chosen": titles a transfer list's list of chosen items.</summary>
    public const string TransferListChosen = "TransferList.Chosen";

    /// <summary>"Move to {0}": names the button that moves the marked items to the other list; {0} is that list's
    /// title.</summary>
    public const string TransferListMove = "TransferList.Move";

    /// <summary>"Move all to {0}": names the button that moves every item shown to the other list; {0} is that list's
    /// title.</summary>
    public const string TransferListMoveAll = "TransferList.MoveAll";

    /// <summary>"Moved {0} to {1}": read out after a move; {0} is how many items moved and {1} the list's title. Asked
    /// for through <see cref="ITbLocalizer.Plural"/>, so a translation can make the verb agree with the count.
    /// </summary>
    public const string TransferListMoved = "TransferList.Moved";

    /// <summary>"{0} needs all {1} characters.": the error a code field shows while its code is only partly typed;
    /// {0} is the field's label and {1} how many characters the code has. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="CodeFieldIncompleteOne"/> as its one-form.</summary>
    public const string CodeFieldIncomplete = "CodeField.Incomplete";

    /// <summary>"{0} needs its 1 character.": the same error for a code of one character; {0} is the field's label
    /// and {1}, if used, the count.</summary>
    public const string CodeFieldIncompleteOne = "CodeField.IncompleteOne";

    /// <summary>"{0} digits": describes a code field of digits by its length, which only its boxes show; {0} is how
    /// many digits the code has. Asked for through <see cref="ITbLocalizer.Plural"/>, with
    /// <see cref="CodeFieldDigitsOne"/> as its one-form.</summary>
    public const string CodeFieldDigits = "CodeField.Digits";

    /// <summary>"1 digit": the same description for a code of one digit.</summary>
    public const string CodeFieldDigitsOne = "CodeField.DigitsOne";

    /// <summary>"{0} characters": describes a code field of letters and digits by its length; {0} is how many
    /// characters the code has. Asked for through <see cref="ITbLocalizer.Plural"/>, with
    /// <see cref="CodeFieldCharactersOne"/> as its one-form.</summary>
    public const string CodeFieldCharacters = "CodeField.Characters";

    /// <summary>"1 character": the same description for a code of one character.</summary>
    public const string CodeFieldCharactersOne = "CodeField.CharactersOne";

    /// <summary>"Filter {0}": labels the filter box above a list; {0} is the list's title.</summary>
    public const string TransferListFilter = "TransferList.Filter";

    /// <summary>"Search properties": names a property grid's search box.</summary>
    public const string PropertyGridSearch = "PropertyGrid.Search";

    /// <summary>"{0} items": what a property grid and <c>TbModelFields</c> show for a collection; {0} is how many it
    /// holds. Asked for through <see cref="ITbLocalizer.Plural"/>.</summary>
    public const string PropertyGridItemCount = "PropertyGrid.ItemCount";

    /// <summary>"{0} item": the one-form of <see cref="PropertyGridItemCount"/>.</summary>
    public const string PropertyGridItemCountOne = "PropertyGrid.ItemCountOne";

    /// <summary>"opens in a new tab": read after the name of a link, button, card, chip, list item or menu item that
    /// opens a new tab, and shown with an icon button's name in its tooltip.</summary>
    public const string NewTabHint = "NewTabHint";

    /// <summary>"Has errors": describes a tab or accordion item marked invalid without a message of its own, and is
    /// read out after its name when the mark appears.</summary>
    public const string HasErrors = "HasErrors";

    /// <summary>"Decrease": names a number field's step-down button.</summary>
    public const string NumberFieldDecrease = "NumberField.Decrease";

    /// <summary>"Increase": names a number field's step-up button.</summary>
    public const string NumberFieldIncrease = "NumberField.Increase";

    /// <summary>"Clear": names the button that empties a number field.</summary>
    public const string NumberFieldClear = "NumberField.Clear";

    /// <summary>"{0} must be a number.": shown for text that isn't a number; {0} is the field's label.</summary>
    public const string NumberFieldNotANumber = "NumberField.NotANumber";

    /// <summary>"{0} must be from {1} to {2}.": shown for a number out of range; {1} and {2} are the limits.</summary>
    public const string NumberFieldRange = "NumberField.Range";

    /// <summary>"{0} must be at least {1}.": shown for a number below the minimum, {1}.</summary>
    public const string NumberFieldAtLeast = "NumberField.AtLeast";

    /// <summary>"{0} must be at most {1}.": shown for a number above the maximum, {1}.</summary>
    public const string NumberFieldAtMost = "NumberField.AtMost";

    /// <summary>"{0} must be a duration, such as {1}.": shown for text a duration field can't read; {0} is the field's
    /// label and {1} an example written as the field writes durations.</summary>
    public const string DurationFieldNotADuration = "DurationField.NotADuration";

    /// <summary>"{0} must be from {1} to {2}.": shown for a duration out of range; {1} and {2} are the limits.
    /// </summary>
    public const string DurationFieldRange = "DurationField.Range";

    /// <summary>"{0} must be at least {1}.": shown for a duration below the minimum, {1}.</summary>
    public const string DurationFieldAtLeast = "DurationField.AtLeast";

    /// <summary>"{0} must be at most {1}.": shown for a duration above the maximum, {1}.</summary>
    public const string DurationFieldAtMost = "DurationField.AtMost";

    /// <summary>"Clear": names the button that empties a duration field.</summary>
    public const string DurationFieldClear = "DurationField.Clear";

    /// <summary>"{0} d": a number of days as a duration field shows it; {0} is how many.</summary>
    public const string DurationFieldDaysShort = "DurationField.DaysShort";

    /// <summary>"{0} h": a number of hours as a duration field shows it; {0} is how many.</summary>
    public const string DurationFieldHoursShort = "DurationField.HoursShort";

    /// <summary>"{0} min": a number of minutes as a duration field shows it; {0} is how many.</summary>
    public const string DurationFieldMinutesShort = "DurationField.MinutesShort";

    /// <summary>"{0} s": a number of seconds as a duration field shows it; {0} is how many.</summary>
    public const string DurationFieldSecondsShort = "DurationField.SecondsShort";

    /// <summary>"{0} days": a number of days as a duration field says it to screen readers; {0} is how many. Asked for
    /// through <see cref="ITbLocalizer.Plural"/>, with <see cref="DurationFieldDaysOne"/> as its one-form.</summary>
    public const string DurationFieldDays = "DurationField.Days";

    /// <summary>"1 day": the one-form of <see cref="DurationFieldDays"/>.</summary>
    public const string DurationFieldDaysOne = "DurationField.DaysOne";

    /// <summary>"{0} hours": a number of hours as a duration field says it to screen readers; {0} is how many. Asked
    /// for through <see cref="ITbLocalizer.Plural"/>, with <see cref="DurationFieldHoursOne"/> as its one-form.
    /// </summary>
    public const string DurationFieldHours = "DurationField.Hours";

    /// <summary>"1 hour": the one-form of <see cref="DurationFieldHours"/>.</summary>
    public const string DurationFieldHoursOne = "DurationField.HoursOne";

    /// <summary>"{0} minutes": a number of minutes as a duration field says it to screen readers; {0} is how many.
    /// Asked for through <see cref="ITbLocalizer.Plural"/>, with <see cref="DurationFieldMinutesOne"/> as its
    /// one-form.</summary>
    public const string DurationFieldMinutes = "DurationField.Minutes";

    /// <summary>"1 minute": the one-form of <see cref="DurationFieldMinutes"/>.</summary>
    public const string DurationFieldMinutesOne = "DurationField.MinutesOne";

    /// <summary>"{0} seconds": a number of seconds as a duration field says it to screen readers; {0} is how many.
    /// Asked for through <see cref="ITbLocalizer.Plural"/>, with <see cref="DurationFieldSecondsOne"/> as its
    /// one-form.</summary>
    public const string DurationFieldSeconds = "DurationField.Seconds";

    /// <summary>"1 second": the one-form of <see cref="DurationFieldSeconds"/>.</summary>
    public const string DurationFieldSecondsOne = "DurationField.SecondsOne";

    /// <summary>"d|day|days": the words a duration field reads as days after a number, separated by |, in any letter
    /// case and with or without a period after them.</summary>
    public const string DurationFieldDayWords = "DurationField.DayWords";

    /// <summary>"h|hr|hrs|hour|hours": the words a duration field reads as hours, separated by |, as for
    /// <see cref="DurationFieldDayWords"/>.</summary>
    public const string DurationFieldHourWords = "DurationField.HourWords";

    /// <summary>"m|min|mins|minute|minutes": the words a duration field reads as minutes, separated by |, as for
    /// <see cref="DurationFieldDayWords"/>.</summary>
    public const string DurationFieldMinuteWords = "DurationField.MinuteWords";

    /// <summary>"s|sec|secs|second|seconds": the words a duration field reads as seconds, separated by |, as for
    /// <see cref="DurationFieldDayWords"/>.</summary>
    public const string DurationFieldSecondWords = "DurationField.SecondWords";

    /// <summary>"{0} removed": announced when a multi-select's chip is removed; {0} is its option.</summary>
    public const string MultiSelectRemoved = "MultiSelect.Removed";

    /// <summary>"Select all": names the option that chooses every option of a multi-select.</summary>
    public const string MultiSelectSelectAll = "MultiSelect.SelectAll";

    /// <summary>"You can choose up to {0}.": announced when a multi-select reaches its limit; {0} is the limit. Asked
    /// for through <see cref="ITbLocalizer.Plural"/>, with <see cref="MultiSelectLimitReachedOne"/> as its one-form.
    /// </summary>
    public const string MultiSelectLimitReached = "MultiSelect.LimitReached";

    /// <summary>"You can choose only one.": announced when a multi-select reaches a limit of one; {0}, if used, is the
    /// limit.</summary>
    public const string MultiSelectLimitReachedOne = "MultiSelect.LimitReachedOne";

    /// <summary>"{0} more": ends a multi-select's field when it shows only some of the chosen options; {0} is how many
    /// it leaves out.</summary>
    public const string MultiSelectMore = "MultiSelect.More";

    /// <summary>"Add “{0}”": names a multi-select's option that adds the typed text as a new value; {0} is the text.
    /// </summary>
    public const string MultiSelectAdd = "MultiSelect.Add";

    /// <summary>"{0} added": announced when a multi-select adds a new value; {0} is its text.</summary>
    public const string MultiSelectAdded = "MultiSelect.Added";

    /// <summary>"Pagination": names the pagination's navigation landmark.</summary>
    public const string PaginationNavigation = "Pagination.Navigation";

    /// <summary>"Page {0}": names a page button; {0} is its number.</summary>
    public const string PaginationPage = "Pagination.Page";

    /// <summary>"Page": names the page box in compact mode.</summary>
    public const string PaginationPageBox = "Pagination.PageBox";

    /// <summary>"of {0}": shown after the page box in compact mode; {0} is the page count.</summary>
    public const string PaginationOf = "Pagination.Of";

    /// <summary>"Previous page": names the previous-page button.</summary>
    public const string PaginationPrevious = "Pagination.Previous";

    /// <summary>"Next page": names the next-page button.</summary>
    public const string PaginationNext = "Pagination.Next";

    /// <summary>"First page": names the first-page button.</summary>
    public const string PaginationFirst = "Pagination.First";

    /// <summary>"Last page": names the last-page button.</summary>
    public const string PaginationLast = "Pagination.Last";

    /// <summary>"{0}–{1} of {2}": the items a pagination's page holds, shown and read out; {0} and {1} are the first and
    /// last, {2} the count of all.</summary>
    public const string PaginationRange = "Pagination.Range";

    /// <summary>"Items per page": names a pagination's list of page sizes.</summary>
    public const string PaginationPageSize = "Pagination.PageSize";

    /// <summary>"Page {0} of {1}": read out when the user goes to another page; {0} is the page and {1} the page
    /// count.</summary>
    public const string PaginationPageOf = "Pagination.PageOf";

    /// <summary>"Changing this opens another page.": describes the page box and the list of page sizes of a pagination
    /// whose pages are links.</summary>
    public const string PaginationChangeOpensPage = "Pagination.ChangeOpensPage";

    /// <summary>"PDF viewer": names a PDF viewer for screen readers, unless the app names it.</summary>
    public const string PdfViewerLabel = "PdfViewer.Label";

    /// <summary>"PDF viewer controls": names a PDF viewer's toolbar.</summary>
    public const string PdfViewerToolbar = "PdfViewer.Toolbar";

    /// <summary>"Previous page": names a PDF viewer's previous-page button.</summary>
    public const string PdfViewerPreviousPage = "PdfViewer.PreviousPage";

    /// <summary>"Next page": names a PDF viewer's next-page button.</summary>
    public const string PdfViewerNextPage = "PdfViewer.NextPage";

    /// <summary>"Page {0} of {1}": names a PDF viewer's page, shows the current page in its toolbar and announces a change of page; {0} is the page's number and {1} the number of pages.</summary>
    public const string PdfViewerPageOf = "PdfViewer.PageOf";

    /// <summary>"Page {0} couldn't be shown.": shown in place of a PDF viewer's page that couldn't be loaded or
    /// painted, and announced for the current page; {0} is the page's number.</summary>
    public const string PdfViewerPageFailed = "PdfViewer.PageFailed";

    /// <summary>"Retry": the button that tries a PDF viewer's document or page again after it failed.</summary>
    public const string PdfViewerRetry = "PdfViewer.Retry";

    /// <summary>"No document": shown in a PDF viewer's toolbar while it hasn't been given a document.</summary>
    public const string PdfViewerNoDocument = "PdfViewer.NoDocument";

    /// <summary>"Loading…": shown in a PDF viewer's toolbar while a document opens, and names the progress indicators
    /// over the pages and in the find bar.</summary>
    public const string PdfViewerLoading = "PdfViewer.Loading";

    /// <summary>"Couldn't open the document": shown in a PDF viewer's toolbar and over its pages after a document
    /// failed to open, and announced then.</summary>
    public const string PdfViewerOpenFailed = "PdfViewer.OpenFailed";

    /// <summary>"Zoom out": names a PDF viewer's zoom-out button.</summary>
    public const string PdfViewerZoomOut = "PdfViewer.ZoomOut";

    /// <summary>"Zoom in": names a PDF viewer's zoom-in button.</summary>
    public const string PdfViewerZoomIn = "PdfViewer.ZoomIn";

    /// <summary>"Fit width": the PDF viewer button that fits the page's width to the view.</summary>
    public const string PdfViewerFitWidth = "PdfViewer.FitWidth";

    /// <summary>"Fit page": the PDF viewer button that fits the whole page in the view.</summary>
    public const string PdfViewerFitPage = "PdfViewer.FitPage";

    /// <summary>"Rotate clockwise": names a PDF viewer's button that turns the pages clockwise.</summary>
    public const string PdfViewerRotate = "PdfViewer.Rotate";

    /// <summary>"Page view": names a PDF viewer's button whose menu chooses how many pages show side by side.</summary>
    public const string PdfViewerPageView = "PdfViewer.PageView";

    /// <summary>"One page": the PDF viewer's page view that shows one page across.</summary>
    public const string PdfViewerOnePage = "PdfViewer.OnePage";

    /// <summary>"Two pages": the PDF viewer's page view that shows pages 1 and 2 side by side, then 3 and 4.</summary>
    public const string PdfViewerTwoPages = "PdfViewer.TwoPages";

    /// <summary>"Two pages, separate cover": the PDF viewer's page view that shows page 1 alone, then pages 2 and 3
    /// side by side.</summary>
    public const string PdfViewerTwoPagesWithCover = "PdfViewer.TwoPagesWithCover";

    /// <summary>"Dark pages": names a PDF viewer's button that shows the pages as light text on dark paper.</summary>
    public const string PdfViewerDarkPages = "PdfViewer.DarkPages";

    /// <summary>"Open the PDF": the link a PDF viewer shows on a static or prerendering page, to its document.</summary>
    public const string PdfViewerOpenDocument = "PdfViewer.OpenDocument";

    /// <summary>"Regions on page {0}": names the list of regions on a PDF viewer's page; {0} is the page's number.</summary>
    public const string PdfViewerRegions = "PdfViewer.Regions";

    /// <summary>"Region {0} on page {1}": names a PDF viewer's region that has no label of its own; {0} is its number on its page and {1} the page's number.</summary>
    public const string PdfViewerRegion = "PdfViewer.Region";

    /// <summary>"{0} moved to {1}, {2}": announces where a key moved a PDF viewer's region; {0} is its name, and {1} and {2} its new x and y.</summary>
    public const string PdfViewerRegionMoved = "PdfViewer.RegionMoved";

    /// <summary>"{0} resized to {1} by {2}": announces what size a key resized a PDF viewer's region to; {0} is its name, and {1} and {2} its new width and height.</summary>
    public const string PdfViewerRegionResized = "PdfViewer.RegionResized";

    /// <summary>"{0} of {1}": announces a PDF viewer's search result, and shows it in the find bar; {0} is the current
    /// match's position and {1} the number of matches.</summary>
    public const string PdfViewerSearchResult = "PdfViewer.SearchResult";

    /// <summary>"No matches": announces a PDF viewer's search that found nothing, and shows it in the find bar and the
    /// side panel's Results tab.</summary>
    public const string PdfViewerNoMatches = "PdfViewer.NoMatches";

    /// <summary>"Find in document": names a PDF viewer's button that opens its find bar, the bar and its field.</summary>
    public const string PdfViewerSearch = "PdfViewer.Search";

    /// <summary>"Previous match": names the button in a PDF viewer's find bar that goes to the previous match.</summary>
    public const string PdfViewerPreviousMatch = "PdfViewer.PreviousMatch";

    /// <summary>"Next match": names the button in a PDF viewer's find bar that goes to the next match.</summary>
    public const string PdfViewerNextMatch = "PdfViewer.NextMatch";

    /// <summary>"Match case": names the button in a PDF viewer's find bar that makes the search tell capital letters from
    /// small ones.</summary>
    public const string PdfViewerMatchCase = "PdfViewer.MatchCase";

    /// <summary>"Whole word": names the button in a PDF viewer's find bar that finds whole words only.</summary>
    public const string PdfViewerWholeWord = "PdfViewer.WholeWord";

    /// <summary>"Close": names the button that closes a PDF viewer's find bar.</summary>
    public const string PdfViewerCloseSearch = "PdfViewer.CloseSearch";

    /// <summary>"Page": names a PDF viewer's page field in its toolbar.</summary>
    public const string PdfViewerPage = "PdfViewer.Page";

    /// <summary>"of {0}": follows a PDF viewer's page field in its toolbar; {0} is the number of pages.</summary>
    public const string PdfViewerPageCount = "PdfViewer.PageCount";

    /// <summary>"Zoom": names a PDF viewer's zoom menu in its toolbar.</summary>
    public const string PdfViewerZoom = "PdfViewer.Zoom";

    /// <summary>"Open a PDF": names a PDF viewer's button that opens a PDF from the user's device.</summary>
    public const string PdfViewerOpen = "PdfViewer.Open";

    /// <summary>"Download": names a PDF viewer's button that downloads its document.</summary>
    public const string PdfViewerDownload = "PdfViewer.Download";

    /// <summary>"Print": names a PDF viewer's button that prints its document.</summary>
    public const string PdfViewerPrint = "PdfViewer.Print";

    /// <summary>"Password needed": titles a PDF viewer's password prompt.</summary>
    public const string PdfViewerPasswordTitle = "PdfViewer.PasswordTitle";

    /// <summary>"This document is protected. Enter its password to open it.": explains a PDF viewer's password prompt.</summary>
    public const string PdfViewerPasswordDescription = "PdfViewer.PasswordDescription";

    /// <summary>"Password": names a PDF viewer's password field.</summary>
    public const string PdfViewerPassword = "PdfViewer.Password";

    /// <summary>"That password isn't right.": tells the user a PDF viewer's password prompt got a wrong password.</summary>
    public const string PdfViewerPasswordIncorrect = "PdfViewer.PasswordIncorrect";

    /// <summary>"Open": names a PDF viewer's button that tries a password.</summary>
    public const string PdfViewerPasswordSubmit = "PdfViewer.PasswordSubmit";

    /// <summary>"Link to {0}": names a link in a PDF to a web page; {0} is its address.</summary>
    public const string PdfViewerLink = "PdfViewer.Link";

    /// <summary>"Go to page {0}": names a link in a PDF to another of its pages; {0} is the page's number.</summary>
    public const string PdfViewerPageLink = "PdfViewer.PageLink";

    /// <summary>"Pages and outline": names a PDF viewer's side panel and the toolbar button that shows it.</summary>
    public const string PdfViewerSidePanel = "PdfViewer.SidePanel";

    /// <summary>"Pages": names a PDF viewer's tab of page thumbnails.</summary>
    public const string PdfViewerPages = "PdfViewer.Pages";

    /// <summary>"Outline": names a PDF viewer's tab with the document's outline.</summary>
    public const string PdfViewerOutline = "PdfViewer.Outline";

    /// <summary>"This document has no outline.": says a PDF viewer's document has no outline to show.</summary>
    public const string PdfViewerNoOutline = "PdfViewer.NoOutline";

    /// <summary>"Note": names a note in a PDF, such as a sticky note, that has no author.</summary>
    public const string PdfViewerNote = "PdfViewer.Note";

    /// <summary>"Note by {0}": names a note in a PDF by its author; {0} is the author.</summary>
    public const string PdfViewerNoteBy = "PdfViewer.NoteBy";

    /// <summary>"Draw a region": describes a PDF viewer's shortcut that starts drawing a region from the keyboard.</summary>
    public const string PdfViewerDraw = "PdfViewer.Draw";

    /// <summary>"Drawing a region on page {0}. ...": announces drawing a region in a PDF viewer from the keyboard, and
    /// its keys; {0} is the page's number.</summary>
    public const string PdfViewerKeyboardDraw = "PdfViewer.KeyboardDraw";

    /// <summary>"New region": names the rectangle being drawn from the keyboard in a PDF viewer's announcements.</summary>
    public const string PdfViewerNewRegion = "PdfViewer.NewRegion";

    /// <summary>"Drawing canceled": announces that drawing a region in a PDF viewer from the keyboard was canceled.</summary>
    public const string PdfViewerKeyboardDrawCanceled = "PdfViewer.KeyboardDrawCanceled";

    /// <summary>"Region drawn": announces that a region drawn in a PDF viewer from the keyboard was kept.</summary>
    public const string PdfViewerKeyboardDrawKept = "PdfViewer.KeyboardDrawKept";

    /// <summary>"Click where it goes, or press Escape to cancel.": announces that a click in a PDF viewer picked up a
    /// region, a handle or a rectangle's first corner, to put down with the next click.</summary>
    public const string PdfViewerPlacing = "PdfViewer.Placing";

    /// <summary>"Full screen": names a PDF viewer's button that fills the screen with the viewer.</summary>
    public const string PdfViewerFullScreen = "PdfViewer.FullScreen";

    /// <summary>"Full screen on": announces that a PDF viewer fills the screen.</summary>
    public const string PdfViewerFullScreenOn = "PdfViewer.FullScreenOn";

    /// <summary>"Full screen off": announces that a PDF viewer no longer fills the screen.</summary>
    public const string PdfViewerFullScreenOff = "PdfViewer.FullScreenOff";

    /// <summary>"Document properties": names the PDF viewer's button that shows what the document says about itself, and
    /// titles the dialog it opens.</summary>
    public const string PdfViewerProperties = "PdfViewer.Properties";

    /// <summary>"Title": a PDF document's title, in the viewer's document properties.</summary>
    public const string PdfViewerDocumentTitle = "PdfViewer.DocumentTitle";

    /// <summary>"Author": a PDF document's author, in the viewer's document properties.</summary>
    public const string PdfViewerDocumentAuthor = "PdfViewer.DocumentAuthor";

    /// <summary>"Subject": a PDF document's subject, in the viewer's document properties.</summary>
    public const string PdfViewerDocumentSubject = "PdfViewer.DocumentSubject";

    /// <summary>"Keywords": a PDF document's keywords, in the viewer's document properties.</summary>
    public const string PdfViewerDocumentKeywords = "PdfViewer.DocumentKeywords";

    /// <summary>"Created": when a PDF document was made, in the viewer's document properties.</summary>
    public const string PdfViewerDocumentCreated = "PdfViewer.DocumentCreated";

    /// <summary>"Modified": when a PDF document last changed, in the viewer's document properties.</summary>
    public const string PdfViewerDocumentModified = "PdfViewer.DocumentModified";

    /// <summary>"Application": the program a PDF document was written in, in the viewer's document
    /// properties.</summary>
    public const string PdfViewerDocumentCreator = "PdfViewer.DocumentCreator";

    /// <summary>"PDF producer": the program that made the PDF, in the viewer's document properties.</summary>
    public const string PdfViewerDocumentProducer = "PdfViewer.DocumentProducer";

    /// <summary>"PDF version": the version of PDF a document is written in, in the viewer's document
    /// properties.</summary>
    public const string PdfViewerDocumentPdfVersion = "PdfViewer.DocumentPdfVersion";

    /// <summary>"Number of pages": how many pages a PDF document has, in the viewer's document properties.</summary>
    public const string PdfViewerDocumentPageCount = "PdfViewer.DocumentPageCount";

    /// <summary>"File size": the size of a PDF document's file, in the viewer's document properties.</summary>
    public const string PdfViewerDocumentFileSize = "PdfViewer.DocumentFileSize";

    /// <summary>"Attachments": names the PDF viewer's side panel tab with the files attached to the document.</summary>
    public const string PdfViewerAttachments = "PdfViewer.Attachments";

    /// <summary>"Layers": names the PDF viewer's side panel tab with the document's layers.</summary>
    public const string PdfViewerLayers = "PdfViewer.Layers";

    /// <summary>"Other layers": the heading in the PDF viewer's Layers tab over those the document leaves out of its
    /// own list.</summary>
    public const string PdfViewerOtherLayers = "PdfViewer.OtherLayers";

    /// <summary>"Reset layers": the PDF viewer's button that puts the layers back to how the document has them.
    /// </summary>
    public const string PdfViewerResetLayers = "PdfViewer.ResetLayers";

    /// <summary>"Layers reset": announced once the PDF viewer's layers are back to how the document has them.</summary>
    public const string PdfViewerLayersReset = "PdfViewer.LayersReset";

    /// <summary>"Results": names the PDF viewer's side panel tab that lists a search's matches, and the button in its
    /// find bar that opens it.</summary>
    public const string PdfViewerResults = "PdfViewer.Results";

    /// <summary>"Download {0}": names the PDF viewer's button that downloads a file attached to the document. {0} is
    /// the file's name.</summary>
    public const string PdfViewerDownloadAttachment = "PdfViewer.DownloadAttachment";

    /// <summary>"Match": names a query builder group's list that picks whether an item must meet all of its conditions or any of them.</summary>
    public const string QueryBuilderMatch = "QueryBuilder.Match";

    /// <summary>"All of these": the choice that makes a query builder group match only items that meet all of its conditions.</summary>
    public const string QueryBuilderAll = "QueryBuilder.All";

    /// <summary>"Any of these": the choice that makes a query builder group match items that meet any of its conditions.</summary>
    public const string QueryBuilderAny = "QueryBuilder.Any";

    /// <summary>"Not": the toggle button that makes a query builder group match the items its conditions leave out.</summary>
    public const string QueryBuilderNot = "QueryBuilder.Not";

    /// <summary>"Field": names a query builder condition's list of fields.</summary>
    public const string QueryBuilderField = "QueryBuilder.Field";

    /// <summary>"Comparison": names a query builder condition's list of comparisons, such as "Contains".</summary>
    public const string QueryBuilderComparison = "QueryBuilder.Comparison";

    /// <summary>"Condition {0}": names one condition of a query builder group; {0} is its number in the group.</summary>
    public const string QueryBuilderCondition = "QueryBuilder.Condition";

    /// <summary>"Group {0}": names a group inside a query builder group; {0} is its number among the inner groups.</summary>
    public const string QueryBuilderGroup = "QueryBuilder.Group";

    /// <summary>"Add condition": a query builder group's button that adds a condition to it.</summary>
    public const string QueryBuilderAddCondition = "QueryBuilder.AddCondition";

    /// <summary>"Add group": a query builder group's button that adds a group inside it.</summary>
    public const string QueryBuilderAddGroup = "QueryBuilder.AddGroup";

    /// <summary>"Remove condition {0}": names a query builder condition's remove button; {0} is its number.</summary>
    public const string QueryBuilderRemoveCondition = "QueryBuilder.RemoveCondition";

    /// <summary>"Remove group {0}": names a query builder group's remove button; {0} is its number.</summary>
    public const string QueryBuilderRemoveGroup = "QueryBuilder.RemoveGroup";

    /// <summary>"The field “{0}” isn't available.": what a query builder's condition says when its field isn't in the
    /// builder's list; {0} is the field's key.</summary>
    public const string QueryBuilderMissingField = "QueryBuilder.MissingField";

    /// <summary>"Is any of": the comparison that matches any of several chosen values.</summary>
    public const string QueryBuilderIsAnyOf = "QueryBuilder.IsAnyOf";

    /// <summary>"Is none of": the condition that a query builder field's value is none of the chosen values.</summary>
    public const string QueryBuilderIsNoneOf = "QueryBuilder.IsNoneOf";

    /// <summary>"Before": the comparison that matches dates before a day.</summary>
    public const string QueryBuilderBefore = "QueryBuilder.Before";

    /// <summary>"On or before": the comparison that matches dates on or before a day.</summary>
    public const string QueryBuilderOnOrBefore = "QueryBuilder.OnOrBefore";

    /// <summary>"After": the comparison that matches dates after a day.</summary>
    public const string QueryBuilderAfter = "QueryBuilder.After";

    /// <summary>"On or after": the comparison that matches dates on or after a day.</summary>
    public const string QueryBuilderOnOrAfter = "QueryBuilder.OnOrAfter";

    /// <summary>"Minimum": names a range slider's lower thumb, after the field's label.</summary>
    public const string RangeSliderStart = "RangeSlider.Start";

    /// <summary>"Maximum": names a range slider's upper thumb, after the field's label.</summary>
    public const string RangeSliderEnd = "RangeSlider.End";

    /// <summary>"Value {0}": names a multi slider's thumb, after the field's label; {0} is its place, counting from 1.
    /// </summary>
    public const string MultiSliderThumb = "MultiSlider.Thumb";

    /// <summary>"1 star": what screen readers hear for a rating's first star; {0}, if used, is its number.</summary>
    public const string RatingStar = "Rating.Star";

    /// <summary>"{0} stars": what screen readers hear for a rating's stars; {0} is the star's number. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="RatingStar"/> as its one-form.</summary>
    public const string RatingStars = "Rating.Stars";

    /// <summary>"Rated {0} out of {1}": names a rating display's stars for screen readers. <c>{0}</c> is the value,
    /// rounded to a tenth in the current culture, and <c>{1}</c> the number of stars, as in "Rated 4.3 out of 5".
    /// </summary>
    public const string RatingDisplayRated = "RatingDisplay.Rated";

    /// <summary>"Undo": the signature pad's button that takes back the last stroke.</summary>
    public const string SignaturePadUndo = "SignaturePad.Undo";

    /// <summary>"Clear": the signature pad's button that clears the signature.</summary>
    public const string SignaturePadClear = "SignaturePad.Clear";

    /// <summary>"Type your name": the signature pad's toggle that switches to typing a name instead of drawing.
    /// </summary>
    public const string SignaturePadTypeName = "SignaturePad.TypeName";

    /// <summary>"Your full name": the label of the signature pad's field for a typed name.</summary>
    public const string SignaturePadTypedName = "SignaturePad.TypedName";

    /// <summary>"Full screen": the signature pad's button that opens a dialog as big as the window to draw in.
    /// </summary>
    public const string SignaturePadFullScreen = "SignaturePad.FullScreen";

    /// <summary>"Done": the button that closes the signature pad's full-screen dialog.</summary>
    public const string SignaturePadDone = "SignaturePad.Done";

    /// <summary>"{0}, nothing drawn": what screen readers hear for an empty signature pad; {0} is its label.</summary>
    public const string SignaturePadBlank = "SignaturePad.Blank";

    /// <summary>"{0}, signed": what screen readers hear for a signature pad with something drawn; {0} is its label.
    /// </summary>
    public const string SignaturePadDrawn = "SignaturePad.Drawn";

    /// <summary>"Filter": names a select's or a list box's filter box.</summary>
    public const string SelectFilter = "Select.Filter";

    /// <summary>"No matches": shown when a select's or a list box's filter, or a property grid's search, finds nothing.
    /// </summary>
    public const string SelectNoResults = "Select.NoResults";

    /// <summary>"Results: {0}": read out with the number of options that contain what was typed in the filter box of a
    /// select, a list box or a tree select, or of properties in a property grid's search; {0} is the number.</summary>
    public const string SelectResults = "Select.Results";

    /// <summary>"Nothing to choose from": shown in a select's list when it has no options.</summary>
    public const string SelectEmpty = "Select.Empty";

    /// <summary>"Clear": names a select's clear button.</summary>
    public const string SelectClear = "Select.Clear";

    /// <summary>"Panel group {0}": names the tab list of a dock's group; {0} is the group's number.</summary>
    public const string DockGroup = "Dock.Group";

    /// <summary>"Resize {0}": names a dock's separator, where {0} is the title of the panel showing before it, and
    /// a slid-out panel's inner edge, where it is that panel's title.</summary>
    public const string DockResize = "Dock.Resize";

    /// <summary>"Press Delete to close": tells screen readers how to close a dock's closable tab.</summary>
    public const string DockCloseHint = "Dock.CloseHint";

    /// <summary>"Unsaved changes": tells screen readers that a dock panel holds unsaved changes.</summary>
    public const string DockModified = "Dock.Modified";

    /// <summary>"Options for {0}": names a dock group's menu button; {0} is the title of its showing panel.</summary>
    public const string DockMenu = "Dock.Menu";

    /// <summary>"Tab options": names the menu that opens on a dock's tab or a reorderable tab with a right-click, a long
    /// press, Shift+F10 or the context menu key.</summary>
    public const string DockTabMenu = "Dock.TabMenu";

    /// <summary>"Move tab back": a menu item that moves a dock's tab or a reorderable tab one place toward the start.
    /// </summary>
    public const string DockMoveTabBack = "Dock.MoveTabBack";

    /// <summary>"Move tab forward": a menu item that moves a dock's tab or a reorderable tab one place toward the end.
    /// </summary>
    public const string DockMoveTabForward = "Dock.MoveTabForward";

    /// <summary>"Move to group": a dock submenu that lists the other groups.</summary>
    public const string DockMoveToGroup = "Dock.MoveToGroup";

    /// <summary>"Group {0}: {1}": names a group in that submenu; {0} is its number and {1} the title of its showing
    /// panel.</summary>
    public const string DockGroupItem = "Dock.GroupItem";

    /// <summary>"New group beside this one": a dock submenu that gives the panel a new group on one side of its
    /// own.</summary>
    public const string DockNewGroup = "Dock.NewGroup";

    /// <summary>"New group at the dock's edge": a dock submenu that gives the panel a new group along an edge of the
    /// dock.</summary>
    public const string DockNewGroupAtEdge = "Dock.NewGroupAtEdge";

    /// <summary>"At the start": the side where text starts, in a dock's new-group submenus.</summary>
    public const string DockAtStart = "Dock.AtStart";

    /// <summary>"At the end": the side where text ends, in a dock's new-group submenus.</summary>
    public const string DockAtEnd = "Dock.AtEnd";

    /// <summary>"Above": above the panel's own group, in a dock's menu.</summary>
    public const string DockAbove = "Dock.Above";

    /// <summary>"Below": below the panel's own group, in a dock's menu.</summary>
    public const string DockBelow = "Dock.Below";

    /// <summary>"At the top": the dock's top edge, in a dock's menu.</summary>
    public const string DockAtTop = "Dock.AtTop";

    /// <summary>"At the bottom": the dock's bottom edge, in a dock's menu.</summary>
    public const string DockAtBottom = "Dock.AtBottom";

    /// <summary>"Close": a dock menu item that closes the panel.</summary>
    public const string DockClose = "Dock.Close";

    /// <summary>"{0} moved to panel group {1}.": said after a dock's menu moves a panel; {0} is its title and {1} the
    /// number of its group.</summary>
    public const string DockMoved = "Dock.Moved";

    /// <summary>"Size of {0}": names the menu button on a dock's separator, where {0} is the title of the panel
    /// showing before it, and the one on a slid-out panel's inner edge, where it is that panel's title.</summary>
    public const string DockSizeMenu = "Dock.SizeMenu";

    /// <summary>"Make {0} larger": a dock separator's menu item that grows the part before it by 10%, and the item
    /// on a slid-out panel's inner edge that grows the panel by 10% of the dock.</summary>
    public const string DockLarger = "Dock.Larger";

    /// <summary>"Make {0} smaller": a dock separator's menu item that shrinks the part before it by 10%, and the
    /// item on a slid-out panel's inner edge that shrinks the panel by 10% of the dock.</summary>
    public const string DockSmaller = "Dock.Smaller";

    /// <summary>"Maximize": a dock menu item that has the panel's group fill the dock.</summary>
    public const string DockMaximize = "Dock.Maximize";

    /// <summary>"Restore": a dock menu item, and the name of the button, that show every group again.</summary>
    public const string DockRestore = "Dock.Restore";

    /// <summary>"Panel group {0} fills the dock.": said when a dock's group is maximized; {0} is its number.</summary>
    public const string DockMaximized = "Dock.Maximized";

    /// <summary>"All panel groups show again.": said when a dock's maximized group is restored.</summary>
    public const string DockRestored = "Dock.Restored";

    /// <summary>"Floating panel group {0}": names the tab list of a dock's floating window; {0} is its number.
    /// </summary>
    public const string DockFloatingGroup = "Dock.FloatingGroup";

    /// <summary>"Float": a dock menu item that takes a panel out of its group, or out of a window it shares, into a
    /// floating window of its own.</summary>
    public const string DockFloat = "Dock.Float";

    /// <summary>"Dock": a dock menu item that docks a floating panel.</summary>
    public const string DockDock = "Dock.Dock";

    /// <summary>"{0} floats in a window.": said when a dock's panel ends up in a floating window; {0} is its title.
    /// </summary>
    public const string DockFloated = "Dock.Floated";

    /// <summary>"Open in new window": a dock menu item that opens a panel in a browser window of its own.</summary>
    public const string DockPopOut = "Dock.PopOut";

    /// <summary>"Go to tab": the dock submenu that lists a group's tabs, to show one.</summary>
    public const string DockGoToTab = "Dock.GoToTab";

    /// <summary>"Return to the dock": the button in a dock panel's own browser window that brings the panel back.
    /// </summary>
    public const string DockReturn = "Dock.Return";

    /// <summary>"{0} opened in a new window.": said when a dock's panel opens in a browser window of its own; {0} is
    /// its title.</summary>
    public const string DockPoppedOut = "Dock.PoppedOut";

    /// <summary>"{0} is back in the dock.": said when a dock's panel comes back from its own browser window; {0} is
    /// its title.</summary>
    public const string DockReturned = "Dock.Returned";

    /// <summary>"The browser blocked the new window for {0}.": said when the browser refuses to open a window for a
    /// dock's panel; {0} is its title.</summary>
    public const string DockPopOutBlocked = "Dock.PopOutBlocked";

    /// <summary>"The new window for {0} closed before the panel was ready. Try again.": said when a dock panel's
    /// window closed because the dock didn't ask for it within ten seconds; {0} is the panel's title.</summary>
    public const string DockPopOutLapsed = "Dock.PopOutLapsed";

    /// <summary>"The page lost its connection to the server. This panel works again when the page reconnects.":
    /// shown in a dock panel's own browser window, over the panel, while the connection is lost.</summary>
    public const string DockConnectionLost = "Dock.ConnectionLost";

    /// <summary>"{0} isn't open right now. This window shows it again when it is.": shown in a dock panel's own
    /// browser window that stays open after the app took the panel away; {0} is the panel's title.</summary>
    public const string DockEmptyWindow = "Dock.EmptyWindow";

    /// <summary>"Panels in their own windows": names the row of buttons a dock keeps for the panels that show in
    /// browser windows of their own.</summary>
    public const string DockAway = "Dock.Away";

    /// <summary>"In its own browser window": describes the button a dock keeps for a panel that shows in a browser
    /// window of its own.</summary>
    public const string DockAwayHint = "Dock.AwayHint";

    /// <summary>"Show its window": a dock menu item that brings a panel's own browser window to the front.
    /// </summary>
    public const string DockShowWindow = "Dock.ShowWindow";

    /// <summary>"Opens in its own browser window": describes the tab, and the other buttons, of a dock's panel that
    /// opens in a browser window of its own when it is pressed.</summary>
    public const string DockOpensInWindow = "Dock.OpensInWindow";

    /// <summary>"Keep in the dock": a dock menu item that has such a panel stay in the dock instead.</summary>
    public const string DockKeepDocked = "Dock.KeepDocked";

    /// <summary>"Auto-hide": a dock submenu that puts a panel away on a strip along an edge of the dock.</summary>
    public const string DockAutoHide = "Dock.AutoHide";

    /// <summary>"Auto-hidden panels ({0})": names a strip of a dock's auto-hidden panels; {0} is the words of its
    /// edge, such as "At the start".</summary>
    public const string DockStrip = "Dock.Strip";

    /// <summary>"Auto-hidden panel": names the tab list of a dock's auto-hidden panel that is slid out.</summary>
    public const string DockRevealedGroup = "Dock.RevealedGroup";

    /// <summary>"{0} is auto-hidden.": said when a dock's panel is put away on a strip; {0} is its title.</summary>
    public const string DockAutoHidden = "Dock.AutoHidden";

    /// <summary>"Move the {0} window": names the button that moves a dock's floating window; {0} is the title of
    /// its showing panel.</summary>
    public const string DockMoveWindow = "Dock.MoveWindow";

    /// <summary>"Arrow keys move the window.": describes that button to screen readers.</summary>
    public const string DockMoveWindowHint = "Dock.MoveWindowHint";

    /// <summary>"Resize the {0} window": names the grip that resizes a dock's floating window; {0} is the title
    /// of its showing panel.</summary>
    public const string DockResizeWindow = "Dock.ResizeWindow";

    /// <summary>"Arrow keys resize the window.": describes that grip to screen readers.</summary>
    public const string DockResizeWindowHint = "Dock.ResizeWindowHint";

    /// <summary>"The window is {0}% across and {1}% down.": said when a dock's floating window has moved; {0} and
    /// {1} are how far across and down the dock it starts, in percent.</summary>
    public const string DockMovedWindow = "Dock.MovedWindow";

    /// <summary>"The window is {0}% wide and {1}% tall.": said when a dock's floating window has been resized; {0}
    /// and {1} are its width and height in percent of the dock.</summary>
    public const string DockResizedWindow = "Dock.ResizedWindow";

    /// <summary>"Left": a dock menu item that moves a floating window toward the left of the screen.</summary>
    public const string DockLeft = "Dock.Left";

    /// <summary>"Right": a dock menu item that moves a floating window toward the right of the screen.</summary>
    public const string DockRight = "Dock.Right";

    /// <summary>"Up": a dock menu item that moves a floating window up.</summary>
    public const string DockUp = "Dock.Up";

    /// <summary>"Down": a dock menu item that moves a floating window down.</summary>
    public const string DockDown = "Dock.Down";

    /// <summary>"Wider": a dock menu item that makes a floating window wider.</summary>
    public const string DockWider = "Dock.Wider";

    /// <summary>"Narrower": a dock menu item that makes a floating window narrower.</summary>
    public const string DockNarrower = "Dock.Narrower";

    /// <summary>"Taller": a dock menu item that makes a floating window taller.</summary>
    public const string DockTaller = "Dock.Taller";

    /// <summary>"Shorter": a dock menu item that makes a floating window shorter.</summary>
    public const string DockShorter = "Dock.Shorter";

    /// <summary>"Resize {0}": names a splitter's separator; {0} is the pane before it.</summary>
    public const string SplitterResize = "Splitter.Resize";

    /// <summary>"pane {0}": stands in for a pane's label in a separator's name and its grip menu when the pane has
    /// none; {0} is its number.</summary>
    public const string SplitterPane = "Splitter.Pane";

    /// <summary>"Size of {0}": names the menu on a splitter's grip; {0} is the pane before it.</summary>
    public const string SplitterMenu = "Splitter.Menu";

    /// <summary>"Make {0} larger": a grip menu item that grows the pane before the grip by 10%.</summary>
    public const string SplitterLarger = "Splitter.Larger";

    /// <summary>"Make {0} smaller": a grip menu item that shrinks the pane before the grip by 10%.</summary>
    public const string SplitterSmaller = "Splitter.Smaller";

    /// <summary>"Collapse {0}": a grip menu item that collapses a collapsible pane.</summary>
    public const string SplitterCollapse = "Splitter.Collapse";

    /// <summary>"Restore {0}": a grip menu item that restores a collapsed pane.</summary>
    public const string SplitterRestore = "Splitter.Restore";

    /// <summary>"Something went wrong": the title of an empty state whose status is
    /// <see cref="EmptyStateStatus.Error"/>.</summary>
    public const string EmptyStateError = "EmptyState.Error";

    /// <summary>"You don't have access to this page": the title of an empty state whose status is
    /// <see cref="EmptyStateStatus.Forbidden"/>.</summary>
    public const string EmptyStateForbidden = "EmptyState.Forbidden";

    /// <summary>"Page not found": the title of an empty state whose status is
    /// <see cref="EmptyStateStatus.NotFound"/>.</summary>
    public const string EmptyStateNotFound = "EmptyState.NotFound";

    /// <summary>"Done": the title of an empty state whose status is <see cref="EmptyStateStatus.Success"/>.</summary>
    public const string EmptyStateSuccess = "EmptyState.Success";

    /// <summary>"Back": the button of a stepper's navigation that goes to the step before.</summary>
    public const string StepperBack = "Stepper.Back";

    /// <summary>"Completed": tells screen readers a step of a stepper is done.</summary>
    public const string StepperCompleted = "Stepper.Completed";

    /// <summary>"Current step: {0}": announced as a stepper moves to another step; {0} is the step's title.</summary>
    public const string StepperCurrent = "Stepper.Current";

    /// <summary>"Finish": the button of a stepper's navigation on its last step.</summary>
    public const string StepperFinish = "Stepper.Finish";

    /// <summary>"Progress": names a stepper's list of steps.</summary>
    public const string StepperLabel = "Stepper.Label";

    /// <summary>"Next": the button of a stepper's navigation that goes to the step after.</summary>
    public const string StepperNext = "Stepper.Next";

    /// <summary>"Optional": shown under the title of a step that can be skipped.</summary>
    public const string StepperOptional = "Stepper.Optional";

    /// <summary>"OK": the confirm button of a <see cref="TbPopconfirm"/>.</summary>
    public const string PopconfirmConfirm = "Popconfirm.Confirm";

    /// <summary>"Cancel": the cancel button of a <see cref="TbPopconfirm"/>.</summary>
    public const string PopconfirmCancel = "Popconfirm.Cancel";

    /// <summary>"Ribbon commands": names the button that collapses a <see cref="TbRibbon"/> to its tabs and shows
    /// its commands again.</summary>
    public const string RibbonCollapse = "Ribbon.Collapse";

    /// <summary>"{0}: {1} tab available": announces a ribbon tab that appeared for a context; {0} is the context,
    /// such as "Table tools", and {1} the tab's title.</summary>
    public const string RibbonContextTab = "Ribbon.ContextTab";

    /// <summary>"{0}: {1} tabs available": announces several ribbon tabs that appeared for one context; {0} is the
    /// context and {1} the tabs' titles, separated by commas.</summary>
    public const string RibbonContextTabs = "Ribbon.ContextTabs";

    /// <summary>"Key tip: {0}": describes a ribbon control that a key tip reaches; {0} is the keys to press in
    /// order, separated by commas, such as "Alt, H, B".</summary>
    public const string RibbonKeyTip = "Ribbon.KeyTip";

    /// <summary>"On this page": names a table of contents' navigation landmark.</summary>
    public const string TableOfContentsNavigation = "TableOfContents.Navigation";

    /// <summary>"Add tab": names the add button that follows a tab list.</summary>
    public const string TabsAdd = "Tabs.Add";

    /// <summary>"Press Delete to close": describes a tab that can be closed, since nothing else says how.</summary>
    public const string TabsCloseHint = "Tabs.CloseHint";

    /// <summary>"Close {0}": names the button that closes the selected tab, or the showing panel of a dock's group; {0}
    /// is the tab's name or the panel's title.</summary>
    public const string TabsCloseNamed = "Tabs.CloseNamed";

    /// <summary>"Alt+Shift and the arrow keys move this tab.": describes a tab that can be moved.</summary>
    public const string TabsMoveHint = "Tabs.MoveHint";

    /// <summary>"Scroll to earlier tabs": names the button that scrolls an overflowing tab row toward its start.
    /// </summary>
    public const string TabsScrollStart = "Tabs.ScrollStart";

    /// <summary>"Scroll to later tabs": names the button that scrolls an overflowing tab row toward its end.</summary>
    public const string TabsScrollEnd = "Tabs.ScrollEnd";

    /// <summary>"Enter adds a tag. Left Arrow moves to the tags.": describes a tag input's text box to screen
    /// readers. Right-to-left languages should say Right Arrow.</summary>
    public const string TagInputHint = "TagInput.Hint";

    /// <summary>"Remove {0}": names a tag's remove button; {0} is the tag.</summary>
    public const string TagInputRemove = "TagInput.Remove";

    /// <summary>"{0} added": announced when a tag is added; {0} is the tag.</summary>
    public const string TagInputAdded = "TagInput.Added";

    /// <summary>"{0} removed": announced when a tag is removed; {0} is the tag, or every tag its clear button removed.
    /// </summary>
    public const string TagInputRemoved = "TagInput.Removed";

    /// <summary>"Clear": names a tag input's button that removes every tag.</summary>
    public const string TagInputClear = "TagInput.Clear";

    /// <summary>"{0} is already added.": shown when the typed tag is already there; {0} is the tag.</summary>
    public const string TagInputDuplicate = "TagInput.Duplicate";

    /// <summary>"You can add up to {0} tags.": shown when a tag is typed once the limit is reached; {0} is the limit.
    /// Asked for through <see cref="ITbLocalizer.Plural"/>, with <see cref="TagInputTooManyOne"/> as its one-form.
    /// </summary>
    public const string TagInputTooMany = "TagInput.TooMany";

    /// <summary>"You can add only one tag.": shown when a tag is typed once a limit of one is reached; {0}, if used, is
    /// the limit.</summary>
    public const string TagInputTooManyOne = "TagInput.TooManyOne";

    /// <summary>"Clear": names a text field's clear button.</summary>
    public const string TextFieldClear = "TextField.Clear";

    /// <summary>"{0} can be at most {1} characters.": the error for a text field's value that is longer than its
    /// MaxLength; {0} is the field's label and {1} the limit. Asked for through <see cref="ITbLocalizer.Plural"/>, with
    /// <see cref="TextFieldTooLongOne"/> as its one-form.</summary>
    public const string TextFieldTooLong = "TextField.TooLong";

    /// <summary>"{0} can be at most {1} character.": the same error for a limit of one; {0} is the field's label and
    /// {1} the limit.</summary>
    public const string TextFieldTooLongOne = "TextField.TooLongOne";

    /// <summary>"{0} characters": what screen readers hear for a text field's counter without a limit; {0} is how many
    /// characters the field holds. Asked for through <see cref="ITbLocalizer.Plural"/>, with
    /// <see cref="TextFieldCountOne"/> as its one-form.</summary>
    public const string TextFieldCount = "TextField.Count";

    /// <summary>"{0} character": the same for one character; {0} is the count.</summary>
    public const string TextFieldCountOne = "TextField.CountOne";

    /// <summary>"{0} of {1} characters": what screen readers hear for a text field's counter with a limit; {0} is how
    /// many characters the field holds and {1} the limit. Asked for through <see cref="ITbLocalizer.Plural"/> with the
    /// limit, with <see cref="TextFieldCountOfLimitOne"/> as its one-form.</summary>
    public const string TextFieldCountOfLimit = "TextField.CountOfLimit";

    /// <summary>"{0} of {1} character": the same for a limit of one.</summary>
    public const string TextFieldCountOfLimitOne = "TextField.CountOfLimitOne";

    /// <summary>"{0} characters left.": announced as a text field with a counter and a limit nears it; {0} is how many
    /// characters are left. Asked for through <see cref="ITbLocalizer.Plural"/>, with
    /// <see cref="TextFieldCharactersLeftOne"/> as its one-form.</summary>
    public const string TextFieldCharactersLeft = "TextField.CharactersLeft";

    /// <summary>"{0} character left.": the same for one character; {0} is the count.</summary>
    public const string TextFieldCharactersLeftOne = "TextField.CharactersLeftOne";

    /// <summary>"Show password": names a password field's button that shows and hides the password; the button is
    /// pressed while the password shows.</summary>
    public const string TextFieldShowPassword = "TextField.ShowPassword";

    /// <summary>"{0} isn't complete. Enter it as {1}.": shown when a masked text field has empty slots; {0} is the
    /// field's label and {1} the mask filled in, such as "(123) 456-7890".</summary>
    public const string TextFieldMaskIncomplete = "TextField.MaskIncomplete";

    /// <summary>"Enter it as {0}.": describes a masked text field while no error message shows; {0} is the mask
    /// filled in, such as "(123) 456-7890".</summary>
    public const string TextFieldMaskFormat = "TextField.MaskFormat";

    /// <summary>"{0} or {1}": joins the filled-in patterns of a text field with several masks, such as "12345 or
    /// A1B 2C3", for <see cref="TextFieldMaskFormat"/> and <see cref="TextFieldMaskIncomplete"/>; with three or more,
    /// {0} is the ones joined so far.</summary>
    public const string TextFieldMaskOr = "TextField.MaskOr";

    /// <summary>"Formatting": names a rich text editor's toolbar.</summary>
    public const string RichTextEditorToolbar = "RichTextEditor.Toolbar";

    /// <summary>"Undo": names a rich text editor's Undo button.</summary>
    public const string RichTextEditorUndo = "RichTextEditor.Undo";

    /// <summary>"Redo": names a rich text editor's Redo button.</summary>
    public const string RichTextEditorRedo = "RichTextEditor.Redo";

    /// <summary>"Bold": names a rich text editor's bold button.</summary>
    public const string RichTextEditorBold = "RichTextEditor.Bold";

    /// <summary>"Italic": names a rich text editor's italic button.</summary>
    public const string RichTextEditorItalic = "RichTextEditor.Italic";

    /// <summary>"Underline": names a rich text editor's underline button.</summary>
    public const string RichTextEditorUnderline = "RichTextEditor.Underline";

    /// <summary>"Strikethrough": names a rich text editor's strikethrough button.</summary>
    public const string RichTextEditorStrikethrough = "RichTextEditor.Strikethrough";

    /// <summary>"Subscript": names a rich text editor's subscript button.</summary>
    public const string RichTextEditorSubscript = "RichTextEditor.Subscript";

    /// <summary>"Superscript": names a rich text editor's superscript button.</summary>
    public const string RichTextEditorSuperscript = "RichTextEditor.Superscript";

    /// <summary>"Code": names a rich text editor's inline code button, and a block of code that scrolls in a chat's
    /// Markdown message or a Markdown editor's preview.</summary>
    public const string RichTextEditorCode = "RichTextEditor.Code";

    /// <summary>"Text color": names a rich text editor's text color menu.</summary>
    public const string RichTextEditorTextColor = "RichTextEditor.TextColor";

    /// <summary>"Default": the text color menu's item that takes the color off.</summary>
    public const string RichTextEditorDefaultColor = "RichTextEditor.DefaultColor";

    /// <summary>"Primary": names the primary tone's color in a rich text editor's text color menu.</summary>
    public const string RichTextEditorColorPrimary = "RichTextEditor.ColorPrimary";

    /// <summary>"Secondary": names the secondary tone's color in a rich text editor's text color menu.</summary>
    public const string RichTextEditorColorSecondary = "RichTextEditor.ColorSecondary";

    /// <summary>"Gray": names the neutral tone's color in a rich text editor's text color menu.</summary>
    public const string RichTextEditorColorNeutral = "RichTextEditor.ColorNeutral";

    /// <summary>"Green": names the success tone's color in a rich text editor's text color menu.</summary>
    public const string RichTextEditorColorSuccess = "RichTextEditor.ColorSuccess";

    /// <summary>"Amber": names the warning tone's color in a rich text editor's text color menu.</summary>
    public const string RichTextEditorColorWarning = "RichTextEditor.ColorWarning";

    /// <summary>"Red": names the danger tone's color in a rich text editor's text color menu.</summary>
    public const string RichTextEditorColorDanger = "RichTextEditor.ColorDanger";

    /// <summary>"Blue": names the info tone's color in a rich text editor's text color menu.</summary>
    public const string RichTextEditorColorInfo = "RichTextEditor.ColorInfo";

    /// <summary>"Highlight": names a rich text editor's highlight button.</summary>
    public const string RichTextEditorHighlight = "RichTextEditor.Highlight";

    /// <summary>"Paragraph": names a rich text editor's slash command for a plain paragraph, and is read out as a block
    /// is turned back into one.</summary>
    public const string RichTextEditorParagraph = "RichTextEditor.Paragraph";

    /// <summary>"Heading 1": names a rich text editor's top-level heading button.</summary>
    public const string RichTextEditorHeading1 = "RichTextEditor.Heading1";

    /// <summary>"Heading 2": names a rich text editor's second-level heading button.</summary>
    public const string RichTextEditorHeading2 = "RichTextEditor.Heading2";

    /// <summary>"Heading 3": names a rich text editor's third-level heading button.</summary>
    public const string RichTextEditorHeading3 = "RichTextEditor.Heading3";

    /// <summary>"Quote": names a rich text editor's block quote button.</summary>
    public const string RichTextEditorQuote = "RichTextEditor.Quote";

    /// <summary>"Bulleted list": names a rich text editor's bulleted list button.</summary>
    public const string RichTextEditorBulletedList = "RichTextEditor.BulletedList";

    /// <summary>"Numbered list": names a rich text editor's numbered list button.</summary>
    public const string RichTextEditorNumberedList = "RichTextEditor.NumberedList";

    /// <summary>"Code block": names a rich text editor's code block button.</summary>
    public const string RichTextEditorCodeBlock = "RichTextEditor.CodeBlock";

    /// <summary>"Outdent": names a rich text editor's outdent button.</summary>
    public const string RichTextEditorOutdent = "RichTextEditor.Outdent";

    /// <summary>"Indent": names a rich text editor's indent button.</summary>
    public const string RichTextEditorIndent = "RichTextEditor.Indent";

    /// <summary>"Horizontal line": names a rich text editor's button that inserts a rule.</summary>
    public const string RichTextEditorHorizontalRule = "RichTextEditor.HorizontalRule";

    /// <summary>"Align start": names a rich text editor's button that lines paragraphs up at the text's start edge.
    /// </summary>
    public const string RichTextEditorAlignStart = "RichTextEditor.AlignStart";

    /// <summary>"Align center": names a rich text editor's button that centers paragraphs.</summary>
    public const string RichTextEditorAlignCenter = "RichTextEditor.AlignCenter";

    /// <summary>"Align end": names a rich text editor's button that lines paragraphs up at the text's end edge.
    /// </summary>
    public const string RichTextEditorAlignEnd = "RichTextEditor.AlignEnd";

    /// <summary>"Justify": names a rich text editor's button that stretches paragraphs' lines to both edges.</summary>
    public const string RichTextEditorJustify = "RichTextEditor.Justify";

    /// <summary>"Left-to-right": names a rich text editor's button that makes paragraphs run left to right.</summary>
    public const string RichTextEditorLeftToRight = "RichTextEditor.LeftToRight";

    /// <summary>"Right-to-left": names a rich text editor's button that makes paragraphs run right to left.</summary>
    public const string RichTextEditorRightToLeft = "RichTextEditor.RightToLeft";

    /// <summary>"Language": names a rich text editor's language menu.</summary>
    public const string RichTextEditorLanguage = "RichTextEditor.Language";

    /// <summary>"Default": the language menu's item that takes a language off.</summary>
    public const string RichTextEditorDefaultLanguage = "RichTextEditor.DefaultLanguage";

    /// <summary>"Language: {0}": read out as a language is chosen from a rich text editor's language menu; {0} is its
    /// name.</summary>
    public const string RichTextEditorLanguageChosen = "RichTextEditor.LanguageChosen";

    /// <summary>"Page break": names a rich text editor's button that inserts a page break, and each page break in
    /// the text.</summary>
    public const string RichTextEditorPageBreak = "RichTextEditor.PageBreak";

    /// <summary>"Clear formatting": names a rich text editor's button that takes the formats off the selection.
    /// </summary>
    public const string RichTextEditorClearFormatting = "RichTextEditor.ClearFormatting";

    /// <summary>"{0} on": read out as a rich text editor's format is turned on; {0} is its button's name.</summary>
    public const string RichTextEditorFormatOn = "RichTextEditor.FormatOn";

    /// <summary>"{0} off": read out as a rich text editor's format is turned off; {0} is its button's name.</summary>
    public const string RichTextEditorFormatOff = "RichTextEditor.FormatOff";

    /// <summary>"Formatting cleared": read out as the formats are taken off a rich text editor's text.</summary>
    public const string RichTextEditorFormattingCleared = "RichTextEditor.FormattingCleared";

    /// <summary>"HTML source": names a rich text editor's button that shows its value's HTML to edit.</summary>
    public const string RichTextEditorSource = "RichTextEditor.Source";

    /// <summary>"Find and replace": names a rich text editor's find and replace button and its bar.</summary>
    public const string RichTextEditorFindAndReplace = "RichTextEditor.FindAndReplace";

    /// <summary>"Print": names a rich text editor's button that prints its text.</summary>
    public const string RichTextEditorPrint = "RichTextEditor.Print";

    /// <summary>"Find": names the field for the text to find in a rich text editor.</summary>
    public const string RichTextEditorFind = "RichTextEditor.Find";

    /// <summary>"{0} of {1}": says which match a rich text editor's find bar is on, of how many.</summary>
    public const string RichTextEditorFindCount = "RichTextEditor.FindCount";

    /// <summary>"No results": says that the text to find isn't in a rich text editor.</summary>
    public const string RichTextEditorFindNoResults = "RichTextEditor.FindNoResults";

    /// <summary>"In a list or table, press Escape, then Tab, to leave the editor.": describes a rich text editor's
    /// editing area, since Tab indents in a list and moves between cells in a table.</summary>
    public const string RichTextEditorLeave = "RichTextEditor.Leave";

    /// <summary>"Previous match": names the button that goes to the previous match in a rich text editor.</summary>
    public const string RichTextEditorFindPrevious = "RichTextEditor.FindPrevious";

    /// <summary>"Next match": names the button that goes to the next match in a rich text editor.</summary>
    public const string RichTextEditorFindNext = "RichTextEditor.FindNext";

    /// <summary>"Match case": names the button that makes a rich text editor's search tell capital letters from
    /// small ones.</summary>
    public const string RichTextEditorMatchCase = "RichTextEditor.MatchCase";

    /// <summary>"Whole word": names the button that makes a rich text editor's search find whole words only.</summary>
    public const string RichTextEditorWholeWord = "RichTextEditor.WholeWord";

    /// <summary>"Close": names the button that closes a rich text editor's find bar.</summary>
    public const string RichTextEditorCloseFind = "RichTextEditor.CloseFind";

    /// <summary>"Replace with": names the field for the text that replaces a match in a rich text editor.</summary>
    public const string RichTextEditorReplaceWith = "RichTextEditor.ReplaceWith";

    /// <summary>"Replace": names the button that replaces the current match in a rich text editor.</summary>
    public const string RichTextEditorReplace = "RichTextEditor.Replace";

    /// <summary>"Replace all": names the button that replaces every match in a rich text editor.</summary>
    public const string RichTextEditorReplaceAll = "RichTextEditor.ReplaceAll";

    /// <summary>"Replaced {0}": says how many matches a rich text editor replaced.</summary>
    public const string RichTextEditorReplaced = "RichTextEditor.Replaced";

    /// <summary>"Selection formatting": names the toolbar that shows over selected text in a rich text
    /// editor.</summary>
    public const string RichTextEditorFloatingToolbar = "RichTextEditor.FloatingToolbar";

    /// <summary>"Link": names a rich text editor's link button.</summary>
    public const string RichTextEditorLink = "RichTextEditor.Link";

    /// <summary>"Add link": titles a rich text editor's link dialog for text without a link.</summary>
    public const string RichTextEditorAddLink = "RichTextEditor.AddLink";

    /// <summary>"Edit link": titles a rich text editor's link dialog for a link.</summary>
    public const string RichTextEditorEditLink = "RichTextEditor.EditLink";

    /// <summary>"Text": labels the link dialog's field for the text to insert.</summary>
    public const string RichTextEditorLinkText = "RichTextEditor.LinkText";

    /// <summary>"Link": labels the link dialog's field for the URL.</summary>
    public const string RichTextEditorLinkAddress = "RichTextEditor.LinkAddress";

    /// <summary>"This kind of link isn't allowed here. Allowed: {0}": shown for a URL whose scheme isn't allowed; {0}
    /// lists the allowed schemes, such as "https:, mailto:".</summary>
    public const string RichTextEditorLinkNotAllowed = "RichTextEditor.LinkNotAllowed";

    /// <summary>"Use a link within this site.": shown for a URL with a scheme where only relative links are allowed.
    /// </summary>
    public const string RichTextEditorRelativeLinkOnly = "RichTextEditor.RelativeLinkOnly";

    /// <summary>"Apply": the link dialog's button that sets the link, and the image dialog's for an image already in
    /// the text.</summary>
    public const string RichTextEditorApplyLink = "RichTextEditor.ApplyLink";

    /// <summary>"Remove link": the link dialog's button that takes the link off the text.</summary>
    public const string RichTextEditorRemoveLink = "RichTextEditor.RemoveLink";

    /// <summary>"Open link": the link dialog's link to the URL, which opens in a new tab.</summary>
    public const string RichTextEditorOpenLink = "RichTextEditor.OpenLink";

    /// <summary>"Image": the rich text editor's button that inserts an image.</summary>
    public const string RichTextEditorImage = "RichTextEditor.Image";

    /// <summary>"Insert image": the title of the dialog that inserts an image.</summary>
    public const string RichTextEditorInsertImage = "RichTextEditor.InsertImage";

    /// <summary>"Edit image": the image dialog's title for an image already in the text.</summary>
    public const string RichTextEditorEditImage = "RichTextEditor.EditImage";

    /// <summary>"Choose a file only if you want to replace the image.": the help under the image dialog's file picker
    /// for an image already in the text.</summary>
    public const string RichTextEditorReplaceImageHelp = "RichTextEditor.ReplaceImageHelp";

    /// <summary>"Image file": labels the image dialog's file picker.</summary>
    public const string RichTextEditorImageFile = "RichTextEditor.ImageFile";

    /// <summary>"Alt text": labels the image dialog's field for the image's alt text.</summary>
    public const string RichTextEditorImageAlt = "RichTextEditor.ImageAlt";

    /// <summary>"Describes the image for people who can't see it.": the help under the image dialog's alt text
    /// field.</summary>
    public const string RichTextEditorImageAltHelp = "RichTextEditor.ImageAltHelp";

    /// <summary>"Decorative": labels the image dialog's checkbox for an image with no alt text.</summary>
    public const string RichTextEditorImageDecorative = "RichTextEditor.ImageDecorative";

    /// <summary>"It adds nothing the text doesn't say, so screen readers skip it.": the help under the image dialog's
    /// Decorative checkbox.</summary>
    public const string RichTextEditorImageDecorativeHelp = "RichTextEditor.ImageDecorativeHelp";

    /// <summary>"Insert": the image dialog's button that stores the image and puts it in.</summary>
    public const string RichTextEditorApplyImage = "RichTextEditor.ApplyImage";

    /// <summary>"The image couldn't be stored. Try again.": shown in the image dialog when the app's upload
    /// fails.</summary>
    public const string RichTextEditorImageFailed = "RichTextEditor.ImageFailed";

    /// <summary>"The image's address isn't one this editor allows.": shown in the image dialog when the app's upload
    /// returns an address the editor's ImageSchemes don't allow.</summary>
    public const string RichTextEditorImageNotAllowed = "RichTextEditor.ImageNotAllowed";

    /// <summary>"Table": the button that puts a table in, and the box of a table that scrolls in a chat's Markdown
    /// message or a Markdown editor's preview.</summary>
    public const string RichTextEditorTable = "RichTextEditor.Table";

    /// <summary>"Table options": the menu button with commands for the table the caret is in.</summary>
    public const string RichTextEditorTableMenu = "RichTextEditor.TableMenu";

    /// <summary>"Add row above": the table menu's command that adds a row above the caret's row.</summary>
    public const string RichTextEditorAddRowAbove = "RichTextEditor.AddRowAbove";

    /// <summary>"Add row below": the table menu's command that adds a row below the caret's row.</summary>
    public const string RichTextEditorAddRowBelow = "RichTextEditor.AddRowBelow";

    /// <summary>"Add column left": the table menu's command that adds a column left of the caret's column.</summary>
    public const string RichTextEditorAddColumnLeft = "RichTextEditor.AddColumnLeft";

    /// <summary>"Add column right": the table menu's command that adds a column right of the caret's column.</summary>
    public const string RichTextEditorAddColumnRight = "RichTextEditor.AddColumnRight";

    /// <summary>"Delete row": the table menu's command that deletes the caret's row.</summary>
    public const string RichTextEditorDeleteRow = "RichTextEditor.DeleteRow";

    /// <summary>"Delete column": the table menu's command that deletes the caret's column.</summary>
    public const string RichTextEditorDeleteColumn = "RichTextEditor.DeleteColumn";

    /// <summary>"Delete table": the table menu's command that deletes the table.</summary>
    public const string RichTextEditorDeleteTable = "RichTextEditor.DeleteTable";

    /// <summary>"Header row": the table menu's checkbox that makes the first row the table's header row.</summary>
    public const string RichTextEditorHeaderRow = "RichTextEditor.HeaderRow";

    /// <summary>"Next": a tour step's button to the next step.</summary>
    public const string TourNext = "Tour.Next";

    /// <summary>"Back": a tour step's button to the step before.</summary>
    public const string TourBack = "Tour.Back";

    /// <summary>"Done": the last tour step's button, which ends the tour.</summary>
    public const string TourDone = "Tour.Done";

    /// <summary>"Skip tour": a tour step's button that ends the tour early.</summary>
    public const string TourSkip = "Tour.Skip";

    /// <summary>"{0} of {1}": shows which tour step shows; {0} is its number and {1} the number of steps.</summary>
    public const string TourPosition = "Tour.Position";

    /// <summary>"Today": the scheduler's button that shows the period with today.</summary>
    public const string SchedulerToday = "Scheduler.Today";

    /// <summary>"Previous day": names the scheduler's button that shows the day before, in the day view.</summary>
    public const string SchedulerPreviousDay = "Scheduler.PreviousDay";

    /// <summary>"Next day": names the scheduler's button that shows the day after, in the day view.</summary>
    public const string SchedulerNextDay = "Scheduler.NextDay";

    /// <summary>"Previous week": names the scheduler's button that shows the week before, in the week and work week
    /// views.</summary>
    public const string SchedulerPreviousWeek = "Scheduler.PreviousWeek";

    /// <summary>"Next week": names the scheduler's button that shows the week after, in the week and work week
    /// views.</summary>
    public const string SchedulerNextWeek = "Scheduler.NextWeek";

    /// <summary>"Previous month": names the scheduler's button that shows the month before, in the month view.
    /// </summary>
    public const string SchedulerPreviousMonth = "Scheduler.PreviousMonth";

    /// <summary>"Next month": names the scheduler's button that shows the month after, in the month view.</summary>
    public const string SchedulerNextMonth = "Scheduler.NextMonth";

    /// <summary>"Day": the scheduler's day view button.</summary>
    public const string SchedulerDay = "Scheduler.Day";

    /// <summary>"Week": the scheduler's week view button.</summary>
    public const string SchedulerWeek = "Scheduler.Week";

    /// <summary>"Work week": the scheduler's work week view button.</summary>
    public const string SchedulerWorkWeek = "Scheduler.WorkWeek";

    /// <summary>"Month": the scheduler's month view button.</summary>
    public const string SchedulerMonth = "Scheduler.Month";

    /// <summary>"Agenda": the scheduler's agenda view button.</summary>
    public const string SchedulerAgenda = "Scheduler.Agenda";

    /// <summary>"Show as a list": the button a narrow scheduler week, work week or month shows to switch to the
    /// agenda.</summary>
    public const string SchedulerShowAgenda = "Scheduler.ShowAgenda";

    /// <summary>"No events": what the scheduler's agenda says when the period has no events.</summary>
    public const string SchedulerNoEvents = "Scheduler.NoEvents";

    /// <summary>"View": names the scheduler's group of view buttons.</summary>
    public const string SchedulerViews = "Scheduler.Views";

    /// <summary>"All day": the header of the scheduler's row of all-day cells.</summary>
    public const string SchedulerAllDay = "Scheduler.AllDay";

    /// <summary>"{0}, all day": names an all-day event in the scheduler; {0} is its text.</summary>
    public const string SchedulerAllDayItem = "Scheduler.AllDayItem";

    /// <summary>"no such time": ends the name of a scheduler slot in an hour the clocks skip.</summary>
    public const string SchedulerNoSuchTime = "Scheduler.NoSuchTime";

    /// <summary>"{0} events": ends the name of a scheduler slot where events start; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="SchedulerEventsOne"/> as its one-form.</summary>
    public const string SchedulerEvents = "Scheduler.Events";

    /// <summary>"1 event": ends the name of a scheduler slot where one event starts; {0}, if used, is the count.</summary>
    public const string SchedulerEventsOne = "Scheduler.EventsOne";

    /// <summary>"+{0} more": the button under a scheduler month day's events that lists them all; {0} is how many of
    /// them don't show.</summary>
    public const string SchedulerMore = "Scheduler.More";

    /// <summary>"+{0}": the shorter text of the "+N more" button in a timeline slot, which is too narrow for
    /// <see cref="SchedulerMore"/>'s text; that text stays the button's name. {0} is how many events don't show.
    /// Translate it as part of <see cref="SchedulerMore"/>'s text, so the button's name contains what it
    /// shows.</summary>
    public const string SchedulerMoreCount = "Scheduler.MoreCount";

    /// <summary>"{0} to {1}": a range of times or dates in the scheduler; {0} is its start and {1} its end.</summary>
    public const string SchedulerRange = "Scheduler.Range";

    /// <summary>"{0}, {1}": joins the parts of a scheduler slot's or event's name; {0} and {1} are the parts.</summary>
    public const string SchedulerJoin = "Scheduler.Join";

    /// <summary>"UTC{0}": names the scheduler's zone in the grid's corner and after a time in an hour the clocks
    /// repeat, when the app has no abbreviation for it; {0} is the offset, such as "−5", or nothing at UTC itself.</summary>
    public const string SchedulerZone = "Scheduler.Zone";

    /// <summary>"{0} picked up. The arrow keys move it, Enter drops it and Escape puts it back.": said as Space picks
    /// up a scheduler event to move it from the keyboard; {0} is its text.</summary>
    public const string SchedulerPickedUp = "Scheduler.PickedUp";

    /// <summary>"Shift with Up or Down Arrow moves its end.": added to <see cref="SchedulerPickedUp"/> when the
    /// picked-up scheduler event can be resized.</summary>
    public const string SchedulerResizeKeys = "Scheduler.ResizeKeys";

    /// <summary>"{0} put back.": said when Escape, Tab or a refused drop puts a picked-up scheduler event back; {0} is
    /// its text.</summary>
    public const string SchedulerPutBack = "Scheduler.PutBack";

    /// <summary>"{0} moved to {1}.": said after a scheduler event moves or is resized; {0} is its text and {1} its new
    /// time.</summary>
    public const string SchedulerMoved = "Scheduler.Moved";

    /// <summary>"Change time…": the scheduler event menu's item that opens a dialog to type a new start and
    /// end.</summary>
    public const string SchedulerChangeTime = "Scheduler.ChangeTime";

    /// <summary>"Change the time of {0}": the title of a scheduler event's change time dialog; {0} is the event's
    /// text.</summary>
    public const string SchedulerChangeTimeTitle = "Scheduler.ChangeTimeTitle";

    /// <summary>"Save": the button that saves a scheduler event's change time dialog.</summary>
    public const string SchedulerChangeTimeSave = "Scheduler.ChangeTimeSave";

    /// <summary>"Start": labels the start field of a scheduler event's change time dialog.</summary>
    public const string SchedulerStart = "Scheduler.Start";

    /// <summary>"End": labels the end field of a scheduler event's change time dialog.</summary>
    public const string SchedulerEnd = "Scheduler.End";

    /// <summary>"First day": labels the first day field of an all-day scheduler event's change time dialog.</summary>
    public const string SchedulerFirstDay = "Scheduler.FirstDay";

    /// <summary>"Last day": labels the last day field of an all-day scheduler event's change time dialog.</summary>
    public const string SchedulerLastDay = "Scheduler.LastDay";

    /// <summary>"The end must come after the start.": the error a scheduler event's change time dialog shows when the
    /// end isn't after the start.</summary>
    public const string SchedulerEndBeforeStart = "Scheduler.EndBeforeStart";

    /// <summary>"Event actions": names the menu a scheduler event opens on right-click, long press, Shift+F10 or the
    /// context menu key.</summary>
    public const string SchedulerEventActions = "Scheduler.EventActions";

    /// <summary>"Calendar actions": names the menu a scheduler's events and slots open when the app gives the slots one
    /// too.</summary>
    public const string SchedulerCalendarActions = "Scheduler.CalendarActions";

    /// <summary>"Space picks it up to move it, and Shift+F10 opens its menu.": describes the keys of a scheduler event
    /// that can be moved.</summary>
    public const string SchedulerMoveHint = "Scheduler.MoveHint";

    /// <summary>"Shift+F10 opens its menu.": describes the keys of a scheduler event that has a menu but can't be
    /// picked up, such as one in the agenda.</summary>
    public const string SchedulerMenuHint = "Scheduler.MenuHint";

    /// <summary>"On a day or time, Shift+F10 opens its menu.": describes a scheduler's grid when its slots have a
    /// menu.</summary>
    public const string SchedulerSlotMenuHint = "Scheduler.SlotMenuHint";

    /// <summary>"The event can't move to that time.": the error a scheduler event's change time dialog shows when the
    /// app's CanMove refuses the time without a reason.</summary>
    public const string SchedulerCantMove = "Scheduler.CantMove";

    /// <summary>"Timeline": the button of a scheduler's timeline view.</summary>
    public const string SchedulerTimeline = "Scheduler.Timeline";

    /// <summary>"Resource": heads the column of resource names in a scheduler's timeline, and labels the resource field
    /// of its change time dialog.</summary>
    public const string SchedulerResource = "Scheduler.Resource";

    /// <summary>"Previous period": names the button that shows the days before in a scheduler's timeline that shows
    /// neither 1 nor 7 days.</summary>
    public const string SchedulerPreviousPeriod = "Scheduler.PreviousPeriod";

    /// <summary>"Next period": names the button that shows the days after in a scheduler's timeline that shows neither
    /// 1 nor 7 days.</summary>
    public const string SchedulerNextPeriod = "Scheduler.NextPeriod";

    /// <summary>"Shift with Left or Right Arrow moves its end.": added to what a scheduler says as an event that can be
    /// resized is picked up in the timeline.</summary>
    public const string SchedulerResizeAlongKeys = "Scheduler.ResizeAlongKeys";

    /// <summary>"repeats": ends the name of a scheduler event that belongs to a recurring series.</summary>
    public const string SchedulerRepeats = "Scheduler.Repeats";

    /// <summary>"Change {0}": the title of the dialog that asks which events of a series a scheduler's move changes;
    /// {0} is the event's text.</summary>
    public const string SchedulerScopeTitle = "Scheduler.ScopeTitle";

    /// <summary>"Events to change": names that dialog's group of choices.</summary>
    public const string SchedulerScope = "Scheduler.Scope";

    /// <summary>"This event": the choice that changes only the event moved.</summary>
    public const string SchedulerThisEvent = "Scheduler.ThisEvent";

    /// <summary>"This and following events": the choice that changes the event moved and the series' later
    /// events.</summary>
    public const string SchedulerThisAndFollowing = "Scheduler.ThisAndFollowing";

    /// <summary>"All events": the choice that changes every event of the series.</summary>
    public const string SchedulerAllEvents = "Scheduler.AllEvents";

    /// <summary>"Couldn't load the events.": shown and announced when a scheduler's <c>DataProvider</c> fails.</summary>
    public const string SchedulerLoadFailed = "Scheduler.LoadFailed";

    /// <summary>"Retry": names the button that loads a scheduler's events again after a failure.</summary>
    public const string SchedulerRetry = "Scheduler.Retry";

    /// <summary>"Repeats": labels a recurrence editor's choice of how often the event repeats.</summary>
    public const string RecurrenceEditorFrequency = "RecurrenceEditor.Frequency";

    /// <summary>"Doesn't repeat": the recurrence editor's choice of no rule.</summary>
    public const string RecurrenceEditorNone = "RecurrenceEditor.None";

    /// <summary>"Daily": the recurrence editor's choice of a daily rule.</summary>
    public const string RecurrenceEditorDaily = "RecurrenceEditor.Daily";

    /// <summary>"Weekly": the recurrence editor's choice of a weekly rule.</summary>
    public const string RecurrenceEditorWeekly = "RecurrenceEditor.Weekly";

    /// <summary>"Monthly": the recurrence editor's choice of a monthly rule.</summary>
    public const string RecurrenceEditorMonthly = "RecurrenceEditor.Monthly";

    /// <summary>"Yearly": the recurrence editor's choice of a yearly rule.</summary>
    public const string RecurrenceEditorYearly = "RecurrenceEditor.Yearly";

    /// <summary>"Every": labels the recurrence editor's field for how many days, weeks, months or years lie between
    /// occurrences.</summary>
    public const string RecurrenceEditorInterval = "RecurrenceEditor.Interval";

    /// <summary>"days": the unit after that field for a daily rule. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="RecurrenceEditorDaysOne"/> as its one-form.</summary>
    public const string RecurrenceEditorDays = "RecurrenceEditor.Days";

    /// <summary>"day": the unit after that field for a daily rule every day.</summary>
    public const string RecurrenceEditorDaysOne = "RecurrenceEditor.DaysOne";

    /// <summary>"weeks": the unit after that field for a weekly rule. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="RecurrenceEditorWeeksOne"/> as its one-form.</summary>
    public const string RecurrenceEditorWeeks = "RecurrenceEditor.Weeks";

    /// <summary>"week": the unit after that field for a weekly rule every week.</summary>
    public const string RecurrenceEditorWeeksOne = "RecurrenceEditor.WeeksOne";

    /// <summary>"months": the unit after that field for a monthly rule. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="RecurrenceEditorMonthsOne"/> as its one-form.</summary>
    public const string RecurrenceEditorMonths = "RecurrenceEditor.Months";

    /// <summary>"month": the unit after that field for a monthly rule every month.</summary>
    public const string RecurrenceEditorMonthsOne = "RecurrenceEditor.MonthsOne";

    /// <summary>"years": the unit after that field for a yearly rule. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="RecurrenceEditorYearsOne"/> as its one-form.</summary>
    public const string RecurrenceEditorYears = "RecurrenceEditor.Years";

    /// <summary>"year": the unit after that field for a yearly rule every year.</summary>
    public const string RecurrenceEditorYearsOne = "RecurrenceEditor.YearsOne";

    /// <summary>"Repeat on": names the recurrence editor's weekday buttons, and its choice of a monthly rule's day or
    /// weekday.</summary>
    public const string RecurrenceEditorOn = "RecurrenceEditor.On";

    /// <summary>"A day of the month": the choice of a monthly rule on a day of the month, such as the 15th.</summary>
    public const string RecurrenceEditorDayOfMonth = "RecurrenceEditor.DayOfMonth";

    /// <summary>"A weekday of the month": the choice of a monthly rule on a weekday of the month, such as the third
    /// Tuesday.</summary>
    public const string RecurrenceEditorWeekdayOfMonth = "RecurrenceEditor.WeekdayOfMonth";

    /// <summary>"Day": labels the recurrence editor's choice of the day of the month.</summary>
    public const string RecurrenceEditorDay = "RecurrenceEditor.Day";

    /// <summary>"Last day": the choice of the month's last day.</summary>
    public const string RecurrenceEditorLastDay = "RecurrenceEditor.LastDay";

    /// <summary>"Week": labels the recurrence editor's choice of which of the month's weekdays, such as the third.
    /// </summary>
    public const string RecurrenceEditorWeek = "RecurrenceEditor.Week";

    /// <summary>"First": the choice of the month's first such weekday.</summary>
    public const string RecurrenceEditorFirst = "RecurrenceEditor.First";

    /// <summary>"Second": the choice of the month's second such weekday.</summary>
    public const string RecurrenceEditorSecond = "RecurrenceEditor.Second";

    /// <summary>"Third": the choice of the month's third such weekday.</summary>
    public const string RecurrenceEditorThird = "RecurrenceEditor.Third";

    /// <summary>"Fourth": the choice of the month's fourth such weekday.</summary>
    public const string RecurrenceEditorFourth = "RecurrenceEditor.Fourth";

    /// <summary>"Last": the choice of the month's last such weekday.</summary>
    public const string RecurrenceEditorLast = "RecurrenceEditor.Last";

    /// <summary>"Weekday": labels the recurrence editor's choice of the weekday of a monthly rule.</summary>
    public const string RecurrenceEditorWeekday = "RecurrenceEditor.Weekday";

    /// <summary>"Ends": names the recurrence editor's choices of when the series ends.</summary>
    public const string RecurrenceEditorEnds = "RecurrenceEditor.Ends";

    /// <summary>"Never": the choice of a series with no end.</summary>
    public const string RecurrenceEditorNever = "RecurrenceEditor.Never";

    /// <summary>"After a number of times": the choice of a series that ends after a count of occurrences.</summary>
    public const string RecurrenceEditorAfter = "RecurrenceEditor.After";

    /// <summary>"On a date": the choice of a series that ends on a date.</summary>
    public const string RecurrenceEditorOnDate = "RecurrenceEditor.OnDate";

    /// <summary>"Number of times": labels the recurrence editor's field for how many occurrences the series has.
    /// </summary>
    public const string RecurrenceEditorCount = "RecurrenceEditor.Count";

    /// <summary>"End date": labels the recurrence editor's field for the last date an occurrence may fall on.
    /// </summary>
    public const string RecurrenceEditorUntil = "RecurrenceEditor.Until";

    /// <summary>"The end date must be {0} or later.": the recurrence editor's error for a rule that ends before the
    /// series starts; {0} is the start date.</summary>
    public const string RecurrenceEditorUntilAtLeast = "RecurrenceEditor.UntilAtLeast";

    /// <summary>"The repeat rule can't be read.": the recurrence editor's error for a value that isn't an RRULE it
    /// reads.</summary>
    public const string RecurrenceEditorUnreadable = "RecurrenceEditor.Unreadable";

    /// <summary>"This rule has parts the editor can't show. Changing it here removes them.": the note a recurrence
    /// editor shows for a rule it can show only in part.</summary>
    public const string RecurrenceEditorUnsupported = "RecurrenceEditor.Unsupported";

    /// <summary>"({0})": the seconds left shown after a button's text while its <c>Cooldown</c> runs; {0} is how
    /// many.</summary>
    public const string ButtonCooldownLeft = "Button.CooldownLeft";

    /// <summary>"Available again in {0} seconds": describes a button whose <c>Cooldown</c> has started, and is read
    /// out once; {0} is how many. Asked for through <see cref="ITbLocalizer.Plural"/>, with
    /// <see cref="ButtonCooldownOne"/> as its one-form.</summary>
    public const string ButtonCooldown = "Button.Cooldown";

    /// <summary>"Available again in 1 second": describes a button whose one-second <c>Cooldown</c> has started; {0},
    /// if used, is the count.</summary>
    public const string ButtonCooldownOne = "Button.CooldownOne";

    /// <summary>"Dictate": the name of the button that fills a field from speech.</summary>
    public const string SpeechToTextLabel = "SpeechToText.Label";

    /// <summary>"Listening": said when the dictation button starts listening.</summary>
    public const string SpeechToTextListening = "SpeechToText.Listening";

    /// <summary>"Stopped listening": said when the dictation button stops listening.</summary>
    public const string SpeechToTextStopped = "SpeechToText.Stopped";

    /// <summary>"Recognizing speech": said while the app's own recognizer turns a dictation button's recording into text.</summary>
    public const string SpeechToTextRecognizing = "SpeechToText.Recognizing";

    /// <summary>"The microphone isn't allowed.": shown and said when the person or the browser doesn't allow the microphone and the app doesn't handle a dictation button's errors.</summary>
    public const string SpeechToTextNotAllowed = "SpeechToText.NotAllowed";

    /// <summary>"Nothing was heard.": shown and said when nothing was said before the browser gave up waiting, or the app's own recognizer found no words, and the app doesn't handle a dictation button's errors.</summary>
    public const string SpeechToTextNoSpeech = "SpeechToText.NoSpeech";

    /// <summary>"No microphone was found.": shown and said when no microphone was found or it couldn't be used, and the app doesn't handle a dictation button's errors.</summary>
    public const string SpeechToTextNoMicrophone = "SpeechToText.NoMicrophone";

    /// <summary>"Speech recognition couldn't be reached.": shown and said when the browser's recognition service couldn't be reached and the app doesn't handle a dictation button's errors.</summary>
    public const string SpeechToTextNetwork = "SpeechToText.Network";

    /// <summary>"Speech recognition failed.": shown and said when recognition failed for another reason and the app doesn't handle a dictation button's errors.</summary>
    public const string SpeechToTextOther = "SpeechToText.Other";

    /// <summary>"Smart paste": the button that fills a form from text on the clipboard.</summary>
    public const string SmartPasteLabel = "SmartPaste.Label";

    /// <summary>"Paste text to fill the form": the title of the box that asks for the text when the clipboard can't be
    /// read.</summary>
    public const string SmartPasteTitle = "SmartPaste.Title";

    /// <summary>"Text to fill from": the label of that box's text area.</summary>
    public const string SmartPasteText = "SmartPaste.Text";

    /// <summary>"Fill": that box's button that fills the form.</summary>
    public const string SmartPasteFill = "SmartPaste.Fill";

    /// <summary>"Cancel": that box's button that closes it without filling.</summary>
    public const string SmartPasteCancel = "SmartPaste.Cancel";

    /// <summary>"Filling the form": shown and said while the model reads the text.</summary>
    public const string SmartPasteFilling = "SmartPaste.Filling";

    /// <summary>"Filled {0} fields": shown and said once fields are filled; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>, with <see cref="SmartPasteFilledOne"/> as its one-form.</summary>
    public const string SmartPasteFilled = "SmartPaste.Filled";

    /// <summary>"Filled 1 field": shown and said once one field is filled; {0}, if used, is the count.</summary>
    public const string SmartPasteFilledOne = "SmartPaste.FilledOne";

    /// <summary>"Found nothing to fill": shown and said when the text held no value for any field.</summary>
    public const string SmartPasteNothing = "SmartPaste.Nothing";

    /// <summary>"Couldn't fill the form": shown and said when the model failed.</summary>
    public const string SmartPasteFailed = "SmartPaste.Failed";

    /// <summary>"Loading {0}": shown and said while an async content region's first load is slow; {0} is its
    /// <see cref="TbAsyncContent.Label"/>, such as "groups".</summary>
    public const string AsyncContentLoading = "AsyncContent.Loading";

    /// <summary>"Unable to load {0}.": shown and said when an async content region's load fails; {0} is its
    /// <see cref="TbAsyncContent.Label"/>.</summary>
    public const string AsyncContentLoadFailed = "AsyncContent.LoadFailed";

    /// <summary>"Retry": the button that loads an async content region again after a failure.</summary>
    public const string AsyncContentRetry = "AsyncContent.Retry";

    /// <summary>"Something went wrong.": shown in place of an error boundary's content once it catches an error.
    /// </summary>
    public const string ErrorBoundaryMessage = "ErrorBoundary.Message";

    /// <summary>"Retry": the button that shows an error boundary's content again after an error.</summary>
    public const string ErrorBoundaryRetry = "ErrorBoundary.Retry";

    /// <summary>"Back to top": the name of the button that takes a scrolled page back to its top.</summary>
    public const string BackToTopLabel = "BackToTop.Label";

    /// <summary>"Edit": the start of the name of an in-place editor's button that shows its value and starts editing
    /// it, before the label and the value.</summary>
    public const string InPlaceEditorEdit = "InPlaceEditor.Edit";

    /// <summary>"Save": an in-place editor's button that saves the edit.</summary>
    public const string InPlaceEditorSave = "InPlaceEditor.Save";

    /// <summary>"Cancel": an in-place editor's button that throws the edit away.</summary>
    public const string InPlaceEditorCancel = "InPlaceEditor.Cancel";

    /// <summary>"Couldn't save. Try again.": shown and read out when the app fails to save an in-place editor's draft.
    /// </summary>
    public const string InPlaceEditorSaveFailed = "InPlaceEditor.SaveFailed";

    /// <summary>"Preview": names a markdown editor's Preview button and the preview it shows.</summary>
    public const string MarkdownEditorPreview = "MarkdownEditor.Preview";

    /// <summary>"Theme": names a theme picker.</summary>
    public const string ThemePicker = "Theme.Picker";

    /// <summary>"Color mode": names the theme picker's group of modes when its palettes or densities sit beside it.
    /// </summary>
    public const string ThemeColorMode = "Theme.ColorMode";

    /// <summary>"Light": names the theme picker's light choice.</summary>
    public const string ThemeLight = "Theme.Light";

    /// <summary>"Dark": names the theme picker's dark choice.</summary>
    public const string ThemeDark = "Theme.Dark";

    /// <summary>"Match the device": names the theme picker's choice that follows the device's setting.</summary>
    public const string ThemeSystem = "Theme.System";

    /// <summary>"Palette": names the theme picker's group of palettes.</summary>
    public const string ThemePalette = "Theme.Palette";

    /// <summary>"Density": names the theme picker's group of densities.</summary>
    public const string ThemeDensity = "Theme.Density";

    /// <summary>"Comfortable": names the theme picker's choice of the comfortable density.</summary>
    public const string ThemeComfortable = "Theme.Comfortable";

    /// <summary>"Compact": names the theme picker's choice of the compact density.</summary>
    public const string ThemeCompact = "Theme.Compact";

    /// <summary>"{0} available, press F8.": read out after a toast's message when it has an action; {0} is the
    /// action's text.</summary>
    public const string ToastActionAvailable = "Toast.ActionAvailable";

    /// <summary>"{0} and {1} available, press F8.": read out after a toast's message when it has two actions; {0} and
    /// {1} are their texts.</summary>
    public const string ToastActionsAvailable = "Toast.ActionsAvailable";

    /// <summary>"Close": names a toast's close button.</summary>
    public const string ToastDismiss = "Toast.Dismiss";

    /// <summary>"Notifications": names the region the toasts appear in.</summary>
    public const string ToastRegion = "Toast.Region";

    /// <summary>"More": names a toolbar's overflow menu.</summary>
    public const string ToolbarMore = "Toolbar.More";

    /// <summary>"Loading…": shown while a data grid loads its rows.</summary>
    public const string DataGridLoading = "DataGrid.Loading";

    /// <summary>"Couldn't load the rows.": shown when a data grid's rows fail to load.</summary>
    public const string DataGridLoadFailed = "DataGrid.LoadFailed";

    /// <summary>"Couldn't export the rows.": read out when a data grid's export fails.</summary>
    public const string DataGridExportFailed = "DataGrid.ExportFailed";

    /// <summary>"Retry": names the button that loads a data grid's rows again after a failure.</summary>
    public const string DataGridRetry = "DataGrid.Retry";

    /// <summary>"Nothing to show.": shown by a data grid with no rows.</summary>
    public const string DataGridEmpty = "DataGrid.Empty";

    /// <summary>"Select all rows": names the header's checkbox that selects a data grid's rows.</summary>
    public const string DataGridSelectAll = "DataGrid.SelectAll";

    /// <summary>"Select": names the column of a data grid's selection buttons.</summary>
    public const string DataGridSelect = "DataGrid.Select";

    /// <summary>"Select {0}": names a row's selection box; {0} is the row's label.</summary>
    public const string DataGridSelectRow = "DataGrid.SelectRow";

    /// <summary>"Details": names the column of a data grid that holds each row's details button.</summary>
    public const string DataGridDetails = "DataGrid.Details";

    /// <summary>"Details for {0}": names a row's button that opens and closes its details; {0} is the row's label.
    /// </summary>
    public const string DataGridDetailsFor = "DataGrid.DetailsFor";

    /// <summary>"Delete": names the column of a data grid that holds each row's Delete button.</summary>
    public const string DataGridDelete = "DataGrid.Delete";

    /// <summary>"Delete {0}": names a data grid row's Delete button; {0} is the row's label.</summary>
    public const string DataGridDeleteRow = "DataGrid.DeleteRow";

    /// <summary>"{0} deleted.": said once a data grid row is deleted; {0} is the row's label.</summary>
    public const string DataGridRowDeleted = "DataGrid.RowDeleted";

    /// <summary>"{0} marked for deletion.": said once a row of a data grid that edits in batches is marked deleted; {0}
    /// is the row's label.</summary>
    public const string DataGridRowMarkedDeleted = "DataGrid.RowMarkedDeleted";

    /// <summary>"{0} restored.": said once a data grid row marked deleted is restored; {0} is the row's label.
    /// </summary>
    public const string DataGridRowRestored = "DataGrid.RowRestored";

    /// <summary>"Marked for deletion": tells screen readers a cell's row is marked deleted in a data grid that edits
    /// in batches.</summary>
    public const string DataGridMarkedDeleted = "DataGrid.MarkedDeleted";

    /// <summary>"Add row": the text of a data grid's button that adds a row.</summary>
    public const string DataGridAddRow = "DataGrid.AddRow";

    /// <summary>"Edit {0}": titles the dialog that edits a data grid row in form mode; {0} is the row's label.
    /// </summary>
    public const string DataGridEditRow = "DataGrid.EditRow";

    /// <summary>"new row": names the row the user is adding within a data grid's other names, as in "Save new row".
    /// </summary>
    public const string DataGridNewRow = "DataGrid.NewRow";

    /// <summary>"Row added.": said once a row the user added to a data grid is saved.</summary>
    public const string DataGridRowAdded = "DataGrid.RowAdded";

    /// <summary>"Row added. The current filters hide it.": said instead of <see cref="DataGridRowAdded"/> when the
    /// grid's filters, search or query hide the saved row.</summary>
    public const string DataGridRowAddedHidden = "DataGrid.RowAddedHidden";

    /// <summary>"New row removed.": said once a row added to a data grid that edits in batches is deleted before it's
    /// saved.</summary>
    public const string DataGridNewRowRemoved = "DataGrid.NewRowRemoved";

    /// <summary>"Changed": tells screen readers a batch grid's cell holds a change not yet saved.</summary>
    public const string DataGridChanged = "DataGrid.Changed";

    /// <summary>"Unsaved changes: {0}": says how many changes a batch grid holds; {0} is the count.</summary>
    public const string DataGridUnsavedChanges = "DataGrid.UnsavedChanges";

    /// <summary>"Save changes": the button that saves a batch grid's changes.</summary>
    public const string DataGridSaveChanges = "DataGrid.SaveChanges";

    /// <summary>"Discard changes": the button that drops a batch grid's changes.</summary>
    public const string DataGridDiscardChanges = "DataGrid.DiscardChanges";

    /// <summary>"Changes saved": read out once a batch grid's changes are saved.</summary>
    public const string DataGridChangesSaved = "DataGrid.ChangesSaved";

    /// <summary>"Rows under {0}": names a tree grid row's button that shows and hides its child rows; {0} is the row's
    /// label.</summary>
    public const string DataGridRowsUnder = "DataGrid.RowsUnder";

    /// <summary>"Export": names the data grid's menu that downloads its rows as a file.</summary>
    public const string DataGridExport = "DataGrid.Export";

    /// <summary>"CSV": the Export menu's item that downloads the rows as a CSV file.</summary>
    public const string DataGridExportCsv = "DataGrid.ExportCsv";

    /// <summary>"Excel": the Export menu's item that downloads the rows as an Excel workbook.</summary>
    public const string DataGridExportExcel = "DataGrid.ExportExcel";

    /// <summary>"PDF": the Export menu's item that downloads the rows as a PDF.</summary>
    public const string DataGridExportPdf = "DataGrid.ExportPdf";

    /// <summary>"Selected rows only": the data grid's Export menu checkbox that limits the download to the selected
    /// rows.</summary>
    public const string DataGridExportSelected = "DataGrid.ExportSelected";

    /// <summary>"Order": names the column of a data grid whose rows can be moved, which holds each row's move
    /// handle.</summary>
    public const string DataGridOrder = "DataGrid.Order";

    /// <summary>"Rows can't move while they're sorted, filtered or grouped.": why a data grid's move handles are
    /// off.</summary>
    public const string DataGridMovesOff = "DataGrid.MovesOff";

    /// <summary>"Up and Down move it past its neighbors, and Alt+Shift with the side arrows moves it into the row
    /// above or out one level. Enter opens a menu of moves.": describes the move handle of a tree grid's row.
    /// </summary>
    public const string DataGridTreeMoveHint = "DataGrid.TreeMoveHint";

    /// <summary>"{0}–{1} of {2}": the rows a data grid's page shows; {0} and {1} are the first and last, {2} the
    /// count of all rows.</summary>
    public const string DataGridRange = "DataGrid.Range";

    /// <summary>"{0}–{1} of many": the rows a data grid's page shows when its provider doesn't count them and more
    /// follow; {0} and {1} are the first and last.</summary>
    public const string DataGridRangeOfMany = "DataGrid.RangeOfMany";

    /// <summary>"Pages of {0}": names a data grid's pages; {0} is the grid's name.</summary>
    public const string DataGridPages = "DataGrid.Pages";

    /// <summary>"Rows per page": names a data grid's list of page sizes.</summary>
    public const string DataGridPageSize = "DataGrid.PageSize";

    /// <summary>"Filter {0}": names a data grid's filter for a column; {0} is the column.</summary>
    public const string DataGridFilter = "DataGrid.Filter";

    /// <summary>"Filter {0}, on": names a data grid's filter menu button while its column is filtered; {0} is the
    /// column.</summary>
    public const string DataGridFilterOn = "DataGrid.FilterOn";

    /// <summary>"Any": shown in a data grid's text, number and choice fields in the filter row while they filter
    /// nothing.</summary>
    public const string DataGridFilterAny = "DataGrid.FilterAny";

    /// <summary>"Yes": how true reads in a data grid's yes-or-no cells and filter, in a query builder's yes-or-no
    /// conditions, and in the list a property grid or <c>TbModelFields</c> shows for a <c>bool?</c>.</summary>
    public const string DataGridFilterYes = "DataGrid.FilterYes";

    /// <summary>"No": how false reads in a data grid's yes-or-no cells and filter, in a query builder's yes-or-no
    /// conditions, and in the list a property grid or <c>TbModelFields</c> shows for a <c>bool?</c>.</summary>
    public const string DataGridFilterNo = "DataGrid.FilterNo";

    /// <summary>"Blank": the choice in a data grid's filters for the rows without a value.</summary>
    public const string DataGridFilterBlank = "DataGrid.FilterBlank";

    /// <summary>"Not blank": the choice in a data grid's date filters for the rows with any date.</summary>
    public const string DataGridFilterNotBlank = "DataGrid.FilterNotBlank";

    /// <summary>"Apply": the button that applies a data grid's filter menu.</summary>
    public const string DataGridFilterApply = "DataGrid.FilterApply";

    /// <summary>"Clear": the button that clears a data grid column's filter.</summary>
    public const string DataGridFilterClear = "DataGrid.FilterClear";

    /// <summary>"Condition": names the list of conditions in a data grid's filter menu.</summary>
    public const string DataGridFilterCondition = "DataGrid.FilterCondition";

    /// <summary>"Value": names the value field in a data grid's filter menu.</summary>
    public const string DataGridFilterValue = "DataGrid.FilterValue";

    /// <summary>"Match": names the choice of how a data grid's filter menu joins its two conditions.</summary>
    public const string DataGridFilterMatch = "DataGrid.FilterMatch";

    /// <summary>"And": the choice that a row must meet both of a data grid filter menu's conditions.</summary>
    public const string DataGridFilterAnd = "DataGrid.FilterAnd";

    /// <summary>"Or": the choice that a row may meet either of a data grid filter menu's conditions.</summary>
    public const string DataGridFilterOr = "DataGrid.FilterOr";

    /// <summary>"Second condition": names the second list of conditions in a data grid's filter menu.</summary>
    public const string DataGridFilterSecondCondition = "DataGrid.FilterSecondCondition";

    /// <summary>"Second value": names the second value field in a data grid's filter menu.</summary>
    public const string DataGridFilterSecondValue = "DataGrid.FilterSecondValue";

    /// <summary>"Add a condition": the button that adds a second condition to a data grid's filter menu.</summary>
    public const string DataGridFilterAddCondition = "DataGrid.FilterAddCondition";

    /// <summary>"Remove the second condition": the button that takes the second condition out of a data grid's
    /// filter menu.</summary>
    public const string DataGridFilterRemoveCondition = "DataGrid.FilterRemoveCondition";

    /// <summary>"Contains": the condition that the column's text contains the filter's value.</summary>
    public const string DataGridFilterContains = "DataGrid.FilterContains";

    /// <summary>"Doesn't contain": the condition that the column's text doesn't contain the filter's value.</summary>
    public const string DataGridFilterDoesNotContain = "DataGrid.FilterDoesNotContain";

    /// <summary>"Starts with": the condition that the column's text starts with the filter's value.</summary>
    public const string DataGridFilterStartsWith = "DataGrid.FilterStartsWith";

    /// <summary>"Ends with": the condition that the column's text ends with the filter's value.</summary>
    public const string DataGridFilterEndsWith = "DataGrid.FilterEndsWith";

    /// <summary>"Is": the condition that the column's value equals the filter's value.</summary>
    public const string DataGridFilterEqualTo = "DataGrid.FilterEqualTo";

    /// <summary>"Isn't": the condition that the column's value differs from the filter's value.</summary>
    public const string DataGridFilterNotEqualTo = "DataGrid.FilterNotEqualTo";

    /// <summary>"Less than": the condition that the column's value is less than the filter's value.</summary>
    public const string DataGridFilterLessThan = "DataGrid.FilterLessThan";

    /// <summary>"At most": the condition that the column's value is at most the filter's value.</summary>
    public const string DataGridFilterAtMost = "DataGrid.FilterAtMost";

    /// <summary>"More than": the condition that the column's value is more than the filter's value.</summary>
    public const string DataGridFilterGreaterThan = "DataGrid.FilterGreaterThan";

    /// <summary>"At least": the condition that the column's value is at least the filter's value.</summary>
    public const string DataGridFilterAtLeast = "DataGrid.FilterAtLeast";

    /// <summary>"Between": the condition that the column's value is from one value to another, both included.
    /// </summary>
    public const string DataGridFilterBetween = "DataGrid.FilterBetween";

    /// <summary>"To": names the field for the end of a Between condition's range in a data grid's filter menu or a
    /// query builder's condition.</summary>
    public const string DataGridFilterTo = "DataGrid.FilterTo";

    /// <summary>"Second to": names the field for the end of the second condition's range in a data grid's filter
    /// menu.</summary>
    public const string DataGridFilterSecondTo = "DataGrid.FilterSecondTo";

    /// <summary>"Is empty": the condition that the column has no value.</summary>
    public const string DataGridFilterIsEmpty = "DataGrid.FilterIsEmpty";

    /// <summary>"Isn't empty": the condition that the column has a value.</summary>
    public const string DataGridFilterIsNotEmpty = "DataGrid.FilterIsNotEmpty";

    /// <summary>"Rows shown: {0}.": read out when a data grid's filters or search change; {0} is how many rows meet them.
    /// </summary>
    public const string DataGridRowsShown = "DataGrid.RowsShown";

    /// <summary>"Rows shown: at least {0}.": read out when a data grid's filters or search change, its provider doesn't count
    /// the rows that meet them and more follow the page; {0} is how many show so far.</summary>
    public const string DataGridRowsShownAtLeast = "DataGrid.RowsShownAtLeast";

    /// <summary>"{0} can't hold that value.": shown when an edited data grid cell's value doesn't fit its field, such
    /// as a number too large; {0} is the column.</summary>
    public const string DataGridEditInvalid = "DataGrid.EditInvalid";

    /// <summary>"Cells pasted: {0}": said once cells pasted into a data grid are kept as changes; {0} is how many.
    /// </summary>
    public const string DataGridPasted = "DataGrid.Pasted";

    /// <summary>"Nothing was pasted: {0}": said when a cell pasted into a data grid can't hold its value; {0} says
    /// why, such as "Price can't hold that value."</summary>
    public const string DataGridPasteRejected = "DataGrid.PasteRejected";

    /// <summary>"Paste one cell at a time.": why nothing was pasted into a data grid that edits a cell at a time, when
    /// the text holds more than one cell.</summary>
    public const string DataGridPasteOneCell = "DataGrid.PasteOneCell";

    /// <summary>"Cells filled: {0}": said once Ctrl+D fills a data grid's selected range down from its first row; {0}
    /// is how many cells.</summary>
    public const string DataGridFilled = "DataGrid.Filled";

    /// <summary>"Nothing was filled: {0}": said when a cell Ctrl+D would fill can't hold the value; {0} says why, such
    /// as "Price can't hold that value."</summary>
    public const string DataGridFillRejected = "DataGrid.FillRejected";

    /// <summary>"Undid the change to {0} in {1}": said when Ctrl+Z undoes a change to one data grid cell; {0} is the
    /// column and {1} the row.</summary>
    public const string DataGridUndid = "DataGrid.Undid";

    /// <summary>"Undid the change to {0} cells": said when Ctrl+Z undoes a paste or fill that changed several data
    /// grid cells; {0} is how many.</summary>
    public const string DataGridUndidCells = "DataGrid.UndidCells";

    /// <summary>"Redid the change to {0} in {1}": said when Ctrl+Y or Ctrl+Shift+Z redoes a change to one data
    /// grid cell; {0} is the column and {1} the row.</summary>
    public const string DataGridRedid = "DataGrid.Redid";

    /// <summary>"Redid the change to {0} cells": said when Ctrl+Y or Ctrl+Shift+Z redoes a paste or fill that
    /// changed several data grid cells; {0} is how many.</summary>
    public const string DataGridRedidCells = "DataGrid.RedidCells";

    /// <summary>"Copied {0} by {1}": said once a data grid copies a range of cells; {0} is how many rows and {1} how
    /// many columns.</summary>
    public const string DataGridCopied = "DataGrid.Copied";

    /// <summary>"{0} selected": said when one change selects or unselects several data grid rows, such as Ctrl+A; {0}
    /// is how many rows are selected now.</summary>
    public const string DataGridSelectedCount = "DataGrid.SelectedCount";

    /// <summary>"All matching rows selected": said when a data grid's header checkbox or Ctrl+A selects every matching
    /// row and its provider hasn't counted them.</summary>
    public const string DataGridAllMatchingSelected = "DataGrid.AllMatchingSelected";

    /// <summary>"Save": the button that saves a data grid row's edit.</summary>
    public const string DataGridSave = "DataGrid.Save";

    /// <summary>"Save {0}": names the button that saves a data grid row's edit; {0} is the row's label.</summary>
    public const string DataGridSaveRow = "DataGrid.SaveRow";

    /// <summary>"Cancel": the button that cancels a data grid row's edit.</summary>
    public const string DataGridCancel = "DataGrid.Cancel";

    /// <summary>"Cancel editing {0}": names the button that cancels a data grid row's edit; {0} is the row's label.
    /// </summary>
    public const string DataGridCancelRow = "DataGrid.CancelRow";

    /// <summary>"Group by": labels the list of columns a data grid's rows can be grouped by.</summary>
    public const string DataGridGroupBy = "DataGrid.GroupBy";

    /// <summary>"Search": names a data grid's search field.</summary>
    public const string DataGridSearch = "DataGrid.Search";

    /// <summary>"Options for {0}": names a data grid column's menu; {0} is the column.</summary>
    public const string DataGridColumnMenu = "DataGrid.ColumnMenu";

    /// <summary>"Actions for {0}": names a row's group of actions in a data grid's action column; {0} is the row.
    /// </summary>
    public const string DataGridRowActions = "DataGrid.RowActions";

    /// <summary>"More actions for {0}": names the menu that holds a row's actions that don't fit in its cell; {0} is
    /// the row.</summary>
    public const string DataGridMoreRowActions = "DataGrid.MoreRowActions";

    /// <summary>"{0} {1}": names a row's action, such as "Edit Hike 5"; {0} is the action and {1} the row.</summary>
    public const string DataGridRowAction = "DataGrid.RowAction";

    /// <summary>"Move {0} earlier": a column menu item that moves the column one place toward the start of the row;
    /// {0} is the column.</summary>
    public const string DataGridEarlier = "DataGrid.Earlier";

    /// <summary>"Move {0} later": a column menu item that moves the column one place toward the end of the row; {0} is
    /// the column.</summary>
    public const string DataGridLater = "DataGrid.Later";

    /// <summary>"{0} moved to column {1} of {2}": read out after a column moves from its menu; {0} is the column, {1}
    /// its new place, counting from 1, and {2} how many columns there are.</summary>
    public const string DataGridColumnMoved = "DataGrid.ColumnMoved";

    /// <summary>"Columns": names the menu above a data grid that shows and hides its columns.</summary>
    public const string DataGridColumns = "DataGrid.Columns";

    /// <summary>"Hide {0}": a column menu item that hides the column; {0} is the column.</summary>
    public const string DataGridHide = "DataGrid.Hide";

    /// <summary>"Sort {0} ascending": a column menu item that sorts by the column alone; {0} is the column.</summary>
    public const string DataGridSortAscending = "DataGrid.SortAscending";

    /// <summary>"Sort {0} descending": a column menu item that sorts by the column alone; {0} is the column.</summary>
    public const string DataGridSortDescending = "DataGrid.SortDescending";

    /// <summary>"Clear the sort on {0}": a column menu item that takes the column out of the sort; {0} is the column.
    /// </summary>
    public const string DataGridClearSort = "DataGrid.ClearSort";

    /// <summary>"Group by {0}": a column menu item that groups the rows by the column; {0} is the column.</summary>
    public const string DataGridGroupByColumn = "DataGrid.GroupByColumn";

    /// <summary>"Stop grouping by {0}": a column menu item that stops grouping by the column; {0} is the column.
    /// </summary>
    public const string DataGridStopGrouping = "DataGrid.StopGrouping";

    /// <summary>"Grouped by {0}": read out once a column menu groups the rows by the column; {0} is the column.
    /// </summary>
    public const string DataGridGroupedBy = "DataGrid.GroupedBy";

    /// <summary>"No longer grouped by {0}": read out once a column menu stops grouping by the column; {0} is the column.
    /// </summary>
    public const string DataGridUngroupedBy = "DataGrid.UngroupedBy";

    /// <summary>"Pin {0} to the start": a column menu item that pins the column to the start; {0} is the column.
    /// </summary>
    public const string DataGridPinStart = "DataGrid.PinStart";

    /// <summary>"Pin {0} to the end": a column menu item that pins the column to the end; {0} is the column.</summary>
    public const string DataGridPinEnd = "DataGrid.PinEnd";

    /// <summary>"Unpin {0}": a column menu item that unpins the column; {0} is the column.</summary>
    public const string DataGridUnpin = "DataGrid.Unpin";

    /// <summary>"{0} pinned to the start": read out once a column menu pins the column; {0} is the column.</summary>
    public const string DataGridPinnedStart = "DataGrid.PinnedStart";

    /// <summary>"{0} pinned to the end": read out once a column menu pins the column; {0} is the column.</summary>
    public const string DataGridPinnedEnd = "DataGrid.PinnedEnd";

    /// <summary>"{0} unpinned": read out once a column menu unpins the column; {0} is the column.</summary>
    public const string DataGridUnpinned = "DataGrid.Unpinned";

    /// <summary>"{0} hidden": read out after a column is hidden from its own menu; {0} is the column.</summary>
    public const string DataGridColumnHidden = "DataGrid.ColumnHidden";

    /// <summary>"Totals": names a data grid's totals row for screen readers.</summary>
    public const string DataGridTotals = "DataGrid.Totals";

    /// <summary>"Totals for {0}": names a group's totals row for screen readers; {0} is the group's heading.</summary>
    public const string DataGridGroupTotals = "DataGrid.GroupTotals";

    /// <summary>"Sum": names a column's total in a data grid's totals row when it adds up the values.</summary>
    public const string DataGridSum = "DataGrid.Sum";

    /// <summary>"Average": names a column's total in a data grid's totals row when it is the mean of the values.
    /// </summary>
    public const string DataGridAverage = "DataGrid.Average";

    /// <summary>"Count": names a column's total in a data grid's totals row when it counts the rows with a value.
    /// </summary>
    public const string DataGridCount = "DataGrid.Count";

    /// <summary>"Min": names a column's total in a data grid's totals row when it is the smallest value.</summary>
    public const string DataGridMin = "DataGrid.Min";

    /// <summary>"Max": names a column's total in a data grid's totals row when it is the largest value.</summary>
    public const string DataGridMax = "DataGrid.Max";

    /// <summary>"Resize {0}": a column menu item that starts resizing the column with Left and Right; {0} is the
    /// column.</summary>
    public const string DataGridResize = "DataGrid.Resize";

    /// <summary>"Resizing {0}, {1} pixels. Left and Right change the width, Enter keeps it, Escape cancels.": read out
    /// as a column starts resizing with the keys; {0} is the column and {1} its width.</summary>
    public const string DataGridResizing = "DataGrid.Resizing";

    /// <summary>"{0} pixels": read out at each step of a resize with the keys; {0} is the column's width.</summary>
    public const string DataGridResizeWidth = "DataGrid.ResizeWidth";

    /// <summary>"{0} is {1} pixels": read out when a width resized with the keys is kept; {0} is the column and {1}
    /// its width.</summary>
    public const string DataGridResizeKept = "DataGrid.ResizeKept";

    /// <summary>"Resize canceled": read out when Escape cancels a resize with the keys.</summary>
    public const string DataGridResizeCanceled = "DataGrid.ResizeCanceled";

    /// <summary>"Make {0} wider": a column menu item that widens the column; {0} is the column.</summary>
    public const string DataGridWider = "DataGrid.Wider";

    /// <summary>"Make {0} narrower": a column menu item that narrows the column; {0} is the column.</summary>
    public const string DataGridNarrower = "DataGrid.Narrower";

    /// <summary>"Reset column widths": a column menu item that gives every column back the width it started with.
    /// </summary>
    public const string DataGridResetWidths = "DataGrid.ResetWidths";

    /// <summary>"Fit {0} to its content": a column menu item that fits the column to its heading, the rows drawn and
    /// its totals;
    /// {0} is the column.</summary>
    public const string DataGridFitToContent = "DataGrid.FitToContent";

    /// <summary>"{0} fitted to its content": read out once a column menu fits the column; {0} is the column.</summary>
    public const string DataGridFittedToContent = "DataGrid.FittedToContent";

    /// <summary>"{0}: {1}": a group's heading; {0} is the column and {1} the group's value.</summary>
    public const string DataGridGroupHeading = "DataGrid.GroupHeading";

    /// <summary>"Rows: {0}": how many rows a group holds; {0} is the count.</summary>
    public const string DataGridGroupCount = "DataGrid.GroupCount";

    /// <summary>"None": the value of a group whose rows have no value in its column.</summary>
    public const string DataGridGroupNone = "DataGrid.GroupNone";

    /// <summary>"Sorted by {0}, ascending.": read out when a column sorts its rows smallest first; {0} is the column.
    /// </summary>
    public const string DataGridSortedAscending = "DataGrid.SortedAscending";

    /// <summary>"Sorted by {0}, descending.": read out when a column sorts its rows largest first; {0} is the column.
    /// </summary>
    public const string DataGridSortedDescending = "DataGrid.SortedDescending";

    /// <summary>"No longer sorted by {0}.": read out when a column stops sorting the rows; {0} is the column.
    /// </summary>
    public const string DataGridUnsorted = "DataGrid.Unsorted";

    /// <summary>"sort {0} of {1}, {2}": tells which of several sorts a column is; {0} is its place, {1} the count and
    /// {2} its direction.</summary>
    public const string DataGridSortPosition = "DataGrid.SortPosition";

    /// <summary>"ascending": a sort from smallest to largest.</summary>
    public const string DataGridAscending = "DataGrid.Ascending";

    /// <summary>"descending": a sort from largest to smallest.</summary>
    public const string DataGridDescending = "DataGrid.Descending";

    /// <summary>"Loading…": shown while a tree row loads its children.</summary>
    public const string TreeViewLoading = "TreeView.Loading";

    /// <summary>"Couldn't load these items.": shown when a tree row's children fail to load.</summary>
    public const string TreeViewLoadFailed = "TreeView.LoadFailed";

    /// <summary>"{0} selected": said when one change selects or unselects several tree rows, such as Ctrl+A; {0} is
    /// how many rows are selected now.</summary>
    public const string TreeViewSelectedCount = "TreeView.SelectedCount";

    /// <summary>"Retry": names the button that loads a failed tree row's children again.</summary>
    public const string TreeViewRetry = "TreeView.Retry";

    /// <summary>"Nothing to show.": shown by a tree with no rows.</summary>
    public const string TreeViewEmpty = "TreeView.Empty";

    /// <summary>"Couldn't load the items.": shown and announced when a virtual list's provider fails.</summary>
    public const string VirtualListLoadFailed = "VirtualList.LoadFailed";

    /// <summary>"Retry": names the button that loads a virtual list's items again after a failure.</summary>
    public const string VirtualListRetry = "VirtualList.Retry";

    /// <summary>"Alt+Shift and the arrow keys move this item.": describes a tree row that can be moved.</summary>
    public const string TreeViewMoveHint = "TreeView.MoveHint";

    /// <summary>"{0} moved before {1}.": said after a tree move, with what moved and its new neighbor.</summary>
    public const string TreeViewMovedBefore = "TreeView.MovedBefore";

    /// <summary>"{0} moved after {1}.": said after a tree move, with what moved and its new neighbor.</summary>
    public const string TreeViewMovedAfter = "TreeView.MovedAfter";

    /// <summary>"{0} moved into {1}.": said after a tree move, with what moved and its new parent.</summary>
    public const string TreeViewMovedInside = "TreeView.MovedInside";

    /// <summary>"{0} items": names several tree rows moved together; {0} is how many. Asked for through
    /// <see cref="ITbLocalizer.Plural"/>; one row is named by its text instead.</summary>
    public const string TreeViewItemCount = "TreeView.ItemCount";

    /// <summary>"Move {0}": the name of the handle that drags or moves an item of a sortable list, a grid row or a tree
    /// row, with the item's text.</summary>
    public const string SortableHandle = "Sortable.Handle";

    /// <summary>"Arrow keys move it, and Home and End move it to the start or end. Enter opens a menu of moves.":
    /// describes a move handle.</summary>
    public const string SortableHint = "Sortable.Hint";

    /// <summary>"Move up": a move handle's menu item that moves its item one place toward the start, and a transfer
    /// list's button that moves the marked items up.</summary>
    public const string SortableMoveUp = "Sortable.MoveUp";

    /// <summary>"Move down": a move handle's menu item that moves its item one place toward the end, and a transfer
    /// list's button that moves the marked items down.</summary>
    public const string SortableMoveDown = "Sortable.MoveDown";

    /// <summary>"Move to the start": a menu item of a move handle or a reorderable tab that moves it first.</summary>
    public const string SortableMoveToStart = "Sortable.MoveToStart";

    /// <summary>"Move to the end": a menu item of a move handle or a reorderable tab that moves it last.</summary>
    public const string SortableMoveToEnd = "Sortable.MoveToEnd";

    /// <summary>"{0} moved to position {1} of {2}.": said after an item of a sortable list, a grid row or a transfer
    /// list's chosen item moves, with its text, new position and the number of items.</summary>
    public const string SortableMoved = "Sortable.Moved";

    /// <summary>"Up and Down move it, and Home and End move it to the start or end. Left and Right move it to the
    /// previous or next list. Enter opens a menu of moves.": describes the move handle of a sortable list that shares a
    /// group.</summary>
    public const string SortableGroupHint = "Sortable.GroupHint";

    /// <summary>"Left and Right move it, and Home and End move it to the start or end. Up and Down move it to the
    /// previous or next list. Enter opens a menu of moves.": describes the move handle of a sortable list laid out in a
    /// row that shares a group.</summary>
    public const string SortableRowGroupHint = "Sortable.RowGroupHint";

    /// <summary>"Left and Right move it, and Home and End move it to the start or end. Enter opens a menu of moves.":
    /// describes the move handle of a sortable list laid out in a row.</summary>
    public const string SortableRowHint = "Sortable.RowHint";

    /// <summary>"Move to {0}": a move handle's menu item that moves its item to the end of another list in its group,
    /// with that list's name.</summary>
    public const string SortableMoveToList = "Sortable.MoveToList";

    /// <summary>"{0} moved to {3}, position {1} of {2}.": said after an item moves to another sortable list, with its
    /// text, new position, the number of items in that list and the list's name.</summary>
    public const string SortableMovedToList = "Sortable.MovedToList";

    /// <summary>"Enter opens a menu of moves.": describes the move handle of the item a drop zone holds.</summary>
    public const string DropZoneHint = "DropZone.Hint";

    /// <summary>"{0} moved to {1}.": said after an item moves into a drop zone, with its text and the zone's name.
    /// </summary>
    public const string DropZoneMoved = "DropZone.Moved";

    /// <summary>"An item can't move into itself.": why a tree move into an item's own branch is refused.</summary>
    public const string TreeViewCantMoveIntoItself = "TreeView.CantMoveIntoItself";

    /// <summary>"Move into the item above": a tree row's move handle menu item that moves the row into the row above
    /// it.</summary>
    public const string TreeViewMoveIn = "TreeView.MoveIn";

    /// <summary>"Move out one level": a tree row's move handle menu item that moves the row out of its parent.
    /// </summary>
    public const string TreeViewMoveOut = "TreeView.MoveOut";

    /// <summary>"Rename {0}": names the text box a tree row's text turns into while it's renamed, with the row's
    /// text.</summary>
    public const string TreeViewRename = "TreeView.Rename";

    /// <summary>"{0} renamed to {1}.": said after a tree row is renamed, with its old and new text.</summary>
    public const string TreeViewRenamed = "TreeView.Renamed";

    /// <summary>"F2 renames this item.": describes a tree row that can be renamed.</summary>
    public const string TreeViewRenameHint = "TreeView.RenameHint";

    /// <summary>"{0} moved to {2}, before {1}.": said after an item from another list moves into a tree, with the
    /// item, its new neighbor and the tree's name.</summary>
    public const string TreeViewMovedToListBefore = "TreeView.MovedToListBefore";

    /// <summary>"{0} moved to {2}, after {1}.": said after an item from another list moves into a tree, with the item,
    /// its new neighbor and the tree's name.</summary>
    public const string TreeViewMovedToListAfter = "TreeView.MovedToListAfter";

    /// <summary>"{0} moved to {2}, into {1}.": said after an item from another list moves into a tree, with the item,
    /// its new parent and the tree's name.</summary>
    public const string TreeViewMovedToListInside = "TreeView.MovedToListInside";

    /// <summary>"Filter": names a tree select's filter box and is its placeholder.</summary>
    public const string TreeSelectFilter = "TreeSelect.Filter";

    /// <summary>"Clear": names a tree select's clear button.</summary>
    public const string TreeSelectClear = "TreeSelect.Clear";

    /// <summary>"{0} more": ends a multi tree select's field when it lists only some of the checked items; {0} is how
    /// many it leaves out.</summary>
    public const string TreeSelectMore = "TreeSelect.More";

    /// <summary>"Zoom in": names a viewport's button that zooms in.</summary>
    public const string ViewportZoomIn = "Viewport.ZoomIn";

    /// <summary>"Zoom out": names a viewport's button that zooms out.</summary>
    public const string ViewportZoomOut = "Viewport.ZoomOut";

    /// <summary>"Zoom {0}": names a viewport's zoom menu, and is read out as the keys, the buttons or the menu zoom; {0} is the zoom,
    /// such as "125%".</summary>
    public const string ViewportZoom = "Viewport.Zoom";

    /// <summary>"Fit width": the zoom menu item that fits a viewport's content to its width.</summary>
    public const string ViewportFitWidth = "Viewport.FitWidth";

    /// <summary>"Fit page": the zoom menu item that fits a viewport's whole content in view.</summary>
    public const string ViewportFitPage = "Viewport.FitPage";

    /// <summary>"Actual size": the zoom menu item that shows a viewport's content at 100%.</summary>
    public const string ViewportActualSize = "Viewport.ActualSize";

    // Each Plural key's one-form, which the default Plural gives for a count of 1.
    private static readonly FrozenDictionary<string, string> OneForms = new Dictionary<string, string>
    {
        [CodeFieldIncomplete] = CodeFieldIncompleteOne,
        [TextFieldTooLong] = TextFieldTooLongOne,
        [TextFieldCount] = TextFieldCountOne,
        [TextFieldCountOfLimit] = TextFieldCountOfLimitOne,
        [TextFieldCharactersLeft] = TextFieldCharactersLeftOne,
        [CodeFieldDigits] = CodeFieldDigitsOne,
        [CodeFieldCharacters] = CodeFieldCharactersOne,
        [FileUploadChosen] = FileUploadChosenOne,
        [ButtonCooldown] = ButtonCooldownOne,
        [FileUploadTooMany] = FileUploadTooManyOne,
        [RatingStars] = RatingStar,
        [PropertyGridItemCount] = PropertyGridItemCountOne,
        [TagInputTooMany] = TagInputTooManyOne,
        [DateRangePickerTooShort] = DateRangePickerTooShortOne,
        [DateRangePickerTooLong] = DateRangePickerTooLongOne,
        [MultiSelectLimitReached] = MultiSelectLimitReachedOne,
        [SmartPasteFilled] = SmartPasteFilledOne,
        [TimestampMinutesAgo] = TimestampMinutesAgoOne,
        [TimestampInMinutes] = TimestampInMinutesOne,
        [TimestampHoursAgo] = TimestampHoursAgoOne,
        [TimestampInHours] = TimestampInHoursOne,
        [TimestampDaysAgo] = TimestampDaysAgoOne,
        [TimestampInDays] = TimestampInDaysOne,
        [TimestampMonthsAgo] = TimestampMonthsAgoOne,
        [TimestampInMonths] = TimestampInMonthsOne,
        [TimestampYearsAgo] = TimestampYearsAgoOne,
        [TimestampInYears] = TimestampInYearsOne,
        [CountdownSeconds] = CountdownSecondsOne,
        [CountdownMinutes] = CountdownMinutesOne,
        [DurationFieldDays] = DurationFieldDaysOne,
        [DurationFieldHours] = DurationFieldHoursOne,
        [DurationFieldMinutes] = DurationFieldMinutesOne,
        [DurationFieldSeconds] = DurationFieldSecondsOne,
        [SchedulerEvents] = SchedulerEventsOne,
        [RecurrenceEditorDays] = RecurrenceEditorDaysOne,
        [RecurrenceEditorWeeks] = RecurrenceEditorWeeksOne,
        [RecurrenceEditorMonths] = RecurrenceEditorMonthsOne,
        [RecurrenceEditorYears] = RecurrenceEditorYearsOne,
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<string, string> EnglishText = new Dictionary<string, string>
    {
        [AlertClose] = "Close",
        [BannerLabel] = "Notice",
        [BannerClose] = "Close",
        [CarouselPrevious] = "Previous slide",
        [CarouselNext] = "Next slide",
        [CarouselSlide] = "Slide {0}",
        [CarouselSlideOf] = "{0} of {1}",
        [CarouselStop] = "Stop slide rotation",
        [CarouselStart] = "Start slide rotation",
        [CarouselPicker] = "Choose slide to display",
        [ChartTable] = "Data table",
        [ChartEmpty] = "No data",
        [ChartAllHidden] = "Every series is hidden",
        [ChartHidden] = "(hidden)",
        [ChartSummary] = "{0}: {1}",
        [ChartPoint] = "{0}, {1}: {2}, {3} of {4}",
        [ChartNoValue] = "No value",
        [ChartSeriesOnAxis] = "{0} ({1})",
        [ChartBars] = "Bar chart",
        [ChartLines] = "Line chart",
        [ChartAreas] = "Area chart",
        [ChartScatter] = "Scatter chart",
        [ChartReferenceLine] = "{0}: {1}",
        [ChartReferenceBand] = "{0}: {1} to {2}",
        [ChartZoomIn] = "Zoom in",
        [ChartZoomOut] = "Zoom out",
        [ChartMoveBack] = "Move back",
        [ChartMoveForward] = "Move forward",
        [ChartShowAll] = "Show all",
        [ChartView] = "Showing {0} to {1}",
        [ChartBarsAndLines] = "Bar and line chart",
        [ChartPie] = "Pie chart",
        [ChartDonut] = "Donut chart",
        [ChartSlice] = "{0}: {1}, {2} of {3}",
        [ChartValueAndShare] = "{0} ({1})",
        [ChartValue] = "Value",
        [ChartShare] = "Share",
        [GaugeNoValue] = "No value",
        [GaugeValueInRange] = "{0}, {1}",
        [GaugeValueWithTarget] = "{0}, target {1}",
        [StatisticUp] = "up {0} {1}",
        [StatisticDown] = "down {0} {1}",
        [StatisticNoChange] = "no change {1}",
        [StatisticLoading] = "Loading…",
        [ChatMessage] = "Message",
        [ChatSend] = "Send",
        [ChatStop] = "Stop",
        [ChatSending] = "Sending…",
        [ChatSent] = "Sent",
        [ChatNotSent] = "Not sent",
        [ChatRetry] = "Retry",
        [ChatSendFailed] = "A message wasn't sent.",
        [ChatSuggestions] = "Suggestions",
        [ChatAttach] = "Attach files",
        [ChatAttachments] = "Attachments",
        [ChatTyping] = "{0} is typing…",
        [ChatTypingMany] = "{0} and {1} are typing…",
        [ChatNewest] = "Newest messages",
        [ChatMessages] = "Messages",
        [AiPromptGenerate] = "Generate",
        [AiPromptStop] = "Stop",
        [AiPromptSuggestions] = "Suggestions",
        [AiPromptResponses] = "Responses",
        [AiPromptCopy] = "Copy",
        [AiPromptRetry] = "Retry",
        [AiPromptInsert] = "Insert",
        [AiPromptGenerating] = "Generating a response",
        [AiPromptDone] = "Response ready",
        [AiPromptStopped] = "Response stopped",
        [AiPromptFailed] = "Couldn't generate a response. Try again.",
        [AiPromptCopied] = "Copied",
        [AiPromptAccept] = "Accept",
        [AiPromptReject] = "Reject",
        [AiPromptOriginal] = "Original",
        [AiPromptSuggested] = "Suggested",
        [KanbanCount] = "{0} of {1}",
        [KanbanFull] = "{0} is full: its limit is {1}.",
        [KanbanAtMinimum] = "{0} can't go under its minimum of {1}.",
        [KanbanUnder] = "Under the minimum of {0}",
        [KanbanOverLimit] = "{0} is over its limit of {1}.",
        [KanbanUnderMinimum] = "{0} is under its minimum of {1}.",
        [KanbanSelect] = "Select {0}",
        [KanbanSelected] = "{0} selected.",
        [KanbanDeselected] = "{0} deselected.",
        [KanbanCards] = "Cards in {0}",
        [CascaderMore] = "{0}, more choices",
        [CascaderResults] = "Results: {0}",
        [CascaderNoResults] = "No matches",
        [CascaderEmpty] = "Nothing to choose from",
        [CascaderClear] = "Clear",
        [MentionInputSuggestions] = "Suggestions: {0}",
        [MentionInputSearchFailed] = "Couldn't load suggestions.",
        [LightboxPrevious] = "Previous image",
        [LightboxNext] = "Next image",
        [LightboxZoomIn] = "Zoom in",
        [LightboxZoomOut] = "Zoom out",
        [LightboxFit] = "Fit to window",
        [LightboxRotateLeft] = "Rotate left",
        [LightboxRotateRight] = "Rotate right",
        [LightboxPosition] = "{0} of {1}",
        [LightboxShown] = "{0}, {1} of {2}",
        [LightboxLoading] = "Loading image…",
        [LightboxLoadFailed] = "Couldn't load this image.",
        [LightboxZoom] = "{0}%",
        [AppShellMenu] = "Navigation",
        [AppShellNavigation] = "Main",
        [AppShellAside] = "Side panel",
        [AppShellSkipToContent] = "Skip to content",
        [AutocompleteClear] = "Clear",
        [AutocompleteSearching] = "Searching…",
        [AutocompleteNoResults] = "No matches",
        [AutocompleteSearchFailed] = "Couldn't load suggestions.",
        [AutocompleteTypeToSearch] = "Type to search",
        [AutocompleteResults] = "Suggestions: {0}",
        [AutocompleteUse] = "Use “{0}”",
        [AvatarGroupMore] = "{0} more",
        [BreadcrumbsNavigation] = "Breadcrumb",
        [BreadcrumbsMore] = "More steps",
        [ChipRemove] = "Remove",
        [ChipRemoveNamed] = "Remove {0}",
        [CommandPaletteLabel] = "Command palette",
        [CommandPalettePlaceholder] = "Type a command or search",
        [CommandPaletteNoResults] = "No matching commands",
        [CommandPaletteResults] = "Results: {0}",
        [CommandPaletteSearchFailed] = "Couldn't load search results.",
        [CommandPaletteShortcut] = "Search commands",
        [HotkeysHelpTitle] = "Keyboard shortcuts",
        [HotkeysHelpShow] = "Show keyboard shortcuts",
        [HotkeysHelpGeneral] = "General",
        [HotkeysHelpKeys] = "Keys",
        [HotkeysHelpAction] = "Action",
        [HotkeysHelpOr] = "or",
        [LeaveGuardTitle] = "Leave this page?",
        [LeaveGuardMessage] = "Changes you made won't be saved.",
        [LeaveGuardLeave] = "Leave",
        [LeaveGuardStay] = "Stay",
        [ColorPickerOpen] = "Choose a color",
        [ColorPickerEyedropper] = "Pick a color from the screen",
        [ColorPickerClear] = "Clear",
        [ColorPickerSwatches] = "Swatches",
        [ColorPickerHue] = "Hue",
        [ColorPickerSaturation] = "Saturation",
        [ColorPickerBrightness] = "Brightness",
        [ColorPickerAlpha] = "Opacity",
        [ColorPickerRed] = "Red",
        [ColorPickerGreen] = "Green",
        [ColorPickerBlue] = "Blue",
        [ColorPickerBadColor] = "Enter a color as #RRGGBB.",
        [ColorPickerNotInPalette] = "Choose one of the palette's colors.",
        [CalendarPreviousMonth] = "Previous month",
        [CalendarNextMonth] = "Next month",
        [CalendarPreviousYear] = "Previous year",
        [CalendarNextYear] = "Next year",
        [CalendarPreviousDecade] = "Previous decade",
        [CalendarNextDecade] = "Next decade",
        [CalendarChooseMonth] = "{0}, choose a month",
        [CalendarChooseYear] = "{0}, choose a year",
        [CalendarWeekShort] = "Wk",
        [CalendarWeek] = "Week",
        [CalendarWeekNumber] = "Week {0}",
        [CalendarSelected] = "selected",
        [CalendarRangeCanceled] = "New range canceled.",
        [DatePickerOpen] = "Choose a date",
        [DatePickerClear] = "Clear",
        [DatePickerBadDate] = "Enter the date as {0}.",
        [DateHintDay] = "D",
        [DateHintMonth] = "M",
        [DateHintYear] = "Y",
        [EmptyValue] = "Not set",
        [TimestampZone] = "UTC{0}",
        [TimestampJustNow] = "just now",
        [TimestampMinutesAgo] = "{0} minutes ago",
        [TimestampMinutesAgoOne] = "1 minute ago",
        [TimestampInMinutes] = "in {0} minutes",
        [TimestampInMinutesOne] = "in 1 minute",
        [TimestampHoursAgo] = "{0} hours ago",
        [TimestampHoursAgoOne] = "1 hour ago",
        [TimestampInHours] = "in {0} hours",
        [TimestampInHoursOne] = "in 1 hour",
        [TimestampDaysAgo] = "{0} days ago",
        [TimestampDaysAgoOne] = "1 day ago",
        [TimestampInDays] = "in {0} days",
        [TimestampInDaysOne] = "in 1 day",
        [TimestampMonthsAgo] = "{0} months ago",
        [TimestampMonthsAgoOne] = "1 month ago",
        [TimestampInMonths] = "in {0} months",
        [TimestampInMonthsOne] = "in 1 month",
        [TimestampYearsAgo] = "{0} years ago",
        [TimestampYearsAgoOne] = "1 year ago",
        [TimestampInYears] = "in {0} years",
        [TimestampInYearsOne] = "in 1 year",
        [CountdownGoNow] = "Go now",
        [CountdownStay] = "Stay on this page",
        [CountdownStayed] = "Stayed on this page",
        [CountdownSeconds] = "{0} seconds",
        [CountdownSecondsOne] = "1 second",
        [CountdownMinutes] = "{0} minutes",
        [CountdownMinutesOne] = "1 minute",
        [ValidationSummaryTitle] = "Fix these to continue",
        [CopyButtonCopy] = "Copy",
        [CopyButtonCopied] = "Copied",
        [CopyButtonFailed] = "Couldn't copy",
        [DatePickerUnavailable] = "{0} can't be chosen.",
        [TimePickerOutOfRange] = "Choose a time from {0} to {1}.",
        [TimePickerAtLeast] = "Choose {0} or later.",
        [TimePickerAtMost] = "Choose {0} or earlier.",
        [TimePickerUnavailable] = "{0} can't be chosen.",
        [TimePickerOpen] = "Choose a time",
        [TimePickerClear] = "Clear",
        [DateTimePickerDate] = "Date",
        [DateTimePickerTime] = "Time",
        [DateTimePickerOutOfRange] = "Choose a date and time from {0} to {1}.",
        [DateRangePickerStart] = "Start date",
        [DateRangePickerEnd] = "End date",
        [DateRangePickerInRange] = "in range",
        [DateRangePickerOpen] = "Choose dates",
        [DateRangePickerPreviousMonth] = "Previous month",
        [DateRangePickerNextMonth] = "Next month",
        [DateRangePickerPresets] = "Presets",
        [DateRangePickerClear] = "Clear",
        [DateRangePickerChooseEnd] = "Now choose the end date.",
        [DateRangePickerChosen] = "{0} to {1}",
        [DateRangePickerBadStart] = "Enter the start date as {0}.",
        [DateRangePickerBadEnd] = "Enter the end date as {0}.",
        [DateRangePickerUnavailable] = "{0} can't be chosen.",
        [DateRangePickerTooShort] = "The range must be at least {0} days long.",
        [DateRangePickerTooLong] = "The range must be at most {0} days long.",
        [DateRangePickerTooShortOne] = "The range must be at least 1 day long.",
        [DateRangePickerTooLongOne] = "The range must be at most 1 day long.",
        [DateRangePickerEndBeforeStart] = "The end date is before the start date.",
        [DialogClose] = "Close",
        [DialogMinimize] = "Minimize",
        [DialogMaximize] = "Maximize",
        [DialogRestore] = "Restore",
        [DialogMove] = "Move",
        [DialogMoveHint] = "Arrow keys move the dialog.",
        [DialogResize] = "Resize",
        [DialogResizeHint] = "Arrow keys resize the dialog.",
        [DialogPositionCenter] = "Center",
        [DialogPositionTop] = "Top",
        [DialogPositionBottom] = "Bottom",
        [DialogPositionStart] = "Start",
        [DialogPositionEnd] = "End",
        [DialogPositionTopStart] = "Top start",
        [DialogPositionTopEnd] = "Top end",
        [DialogPositionBottomStart] = "Bottom start",
        [DialogPositionBottomEnd] = "Bottom end",
        [DialogSizeSmall] = "Small",
        [DialogSizeMedium] = "Medium",
        [DialogSizeLarge] = "Large",
        [DialogSizeExtraLarge] = "Extra large",
        [DialogConfirm] = "OK",
        [DialogCancel] = "Cancel",
        [FieldInvalid] = "{0} isn't valid.",
        [FieldRequired] = "{0} is required.",
        [FieldRequiredMark] = "required",
        [FieldChecking] = "Checking…",
        [FieldCheckFailed] = "Couldn't check {0}. Try again.",
        [FieldUnnamed] = "The field",
        [FileUploadZone] = "Drop files here, or click to choose them.",
        [FileUploadChoose] = "Choose files",
        [FileUploadZoneFolder] = "Drop a folder here, or click to choose one.",
        [FileUploadChooseFolder] = "Choose a folder",
        [FileUploadRemove] = "Remove {0}",
        [FileUploadClear] = "Clear",
        [FileUploadChosen] = "{0} files chosen.",
        [FileUploadChosenOne] = "1 file chosen.",
        [FileUploadWrongType] = "{0} isn't one of {1}.",
        [FileUploadTooLarge] = "{0} is larger than {1}.",
        [FileUploadAlreadyListed] = "{0} is already in the list.",
        [FileUploadBytes] = "{0} B",
        [FileUploadKilobytes] = "{0} KB",
        [FileUploadMegabytes] = "{0} MB",
        [FileUploadGigabytes] = "{0} GB",
        [FileUploadTooMany] = "Choose at most {0} files.",
        [FileUploadTooManyOne] = "Choose only one file.",
        [FileUploadUpload] = "Upload",
        [FileUploadUploading] = "Uploading {0}",
        [FileUploadCancel] = "Cancel uploading {0}",
        [FileUploadRetry] = "Retry {0}",
        [FileUploadUploaded] = "Uploaded",
        [FileUploadFailed] = "Couldn't upload",
        [FileUploadCanceled] = "Canceled",
        [FileUploadFileUploaded] = "{0} uploaded.",
        [FileUploadFileFailed] = "{0} didn't upload.",
        [LabelInfo] = "Information about {0}",
        [ListBoxEmpty] = "Nothing to choose from",
        [ListBoxSelectedCount] = "{0} selected",
        [TransferListAvailable] = "Available",
        [TransferListChosen] = "Chosen",
        [TransferListMove] = "Move to {0}",
        [TransferListMoveAll] = "Move all to {0}",
        [TransferListMoved] = "Moved {0} to {1}",
        [CodeFieldIncomplete] = "{0} needs all {1} characters.",
        [CodeFieldIncompleteOne] = "{0} needs its 1 character.",
        [CodeFieldDigits] = "{0} digits",
        [CodeFieldDigitsOne] = "1 digit",
        [CodeFieldCharacters] = "{0} characters",
        [CodeFieldCharactersOne] = "1 character",
        [TransferListFilter] = "Filter {0}",
        [PropertyGridSearch] = "Search properties",
        [PropertyGridItemCount] = "{0} items",
        [PropertyGridItemCountOne] = "{0} item",
        [NewTabHint] = "opens in a new tab",
        [HasErrors] = "Has errors",
        [NumberFieldDecrease] = "Decrease",
        [NumberFieldIncrease] = "Increase",
        [NumberFieldClear] = "Clear",
        [NumberFieldNotANumber] = "{0} must be a number.",
        [NumberFieldRange] = "{0} must be from {1} to {2}.",
        [NumberFieldAtLeast] = "{0} must be at least {1}.",
        [NumberFieldAtMost] = "{0} must be at most {1}.",
        [DurationFieldNotADuration] = "{0} must be a duration, such as {1}.",
        [DurationFieldRange] = "{0} must be from {1} to {2}.",
        [DurationFieldAtLeast] = "{0} must be at least {1}.",
        [DurationFieldAtMost] = "{0} must be at most {1}.",
        [DurationFieldClear] = "Clear",
        [DurationFieldDaysShort] = "{0} d",
        [DurationFieldHoursShort] = "{0} h",
        [DurationFieldMinutesShort] = "{0} min",
        [DurationFieldSecondsShort] = "{0} s",
        [DurationFieldDays] = "{0} days",
        [DurationFieldDaysOne] = "1 day",
        [DurationFieldHours] = "{0} hours",
        [DurationFieldHoursOne] = "1 hour",
        [DurationFieldMinutes] = "{0} minutes",
        [DurationFieldMinutesOne] = "1 minute",
        [DurationFieldSeconds] = "{0} seconds",
        [DurationFieldSecondsOne] = "1 second",
        [DurationFieldDayWords] = "d|day|days",
        [DurationFieldHourWords] = "h|hr|hrs|hour|hours",
        [DurationFieldMinuteWords] = "m|min|mins|minute|minutes",
        [DurationFieldSecondWords] = "s|sec|secs|second|seconds",
        [MultiSelectRemoved] = "{0} removed",
        [MultiSelectSelectAll] = "Select all",
        [MultiSelectLimitReached] = "You can choose up to {0}.",
        [MultiSelectLimitReachedOne] = "You can choose only one.",
        [MultiSelectMore] = "{0} more",
        [MultiSelectAdd] = "Add “{0}”",
        [MultiSelectAdded] = "{0} added",
        [PaginationNavigation] = "Pagination",
        [PaginationPage] = "Page {0}",
        [PaginationPageBox] = "Page",
        [PaginationOf] = "of {0}",
        [PaginationPrevious] = "Previous page",
        [PaginationNext] = "Next page",
        [PaginationFirst] = "First page",
        [PaginationLast] = "Last page",
        [PaginationRange] = "{0}–{1} of {2}",
        [PaginationPageSize] = "Items per page",
        [PaginationPageOf] = "Page {0} of {1}",
        [PaginationChangeOpensPage] = "Changing this opens another page.",
        [PdfViewerLabel] = "PDF viewer",
        [PdfViewerToolbar] = "PDF viewer controls",
        [PdfViewerPreviousPage] = "Previous page",
        [PdfViewerNextPage] = "Next page",
        [PdfViewerPageOf] = "Page {0} of {1}",
        [PdfViewerPageFailed] = "Page {0} couldn't be shown.",
        [PdfViewerRetry] = "Retry",
        [PdfViewerNoDocument] = "No document",
        [PdfViewerLoading] = "Loading…",
        [PdfViewerOpenFailed] = "Couldn't open the document",
        [PdfViewerZoomOut] = "Zoom out",
        [PdfViewerZoomIn] = "Zoom in",
        [PdfViewerFitWidth] = "Fit width",
        [PdfViewerFitPage] = "Fit page",
        [PdfViewerRotate] = "Rotate clockwise",
        [PdfViewerPageView] = "Page view",
        [PdfViewerOnePage] = "One page",
        [PdfViewerTwoPages] = "Two pages",
        [PdfViewerTwoPagesWithCover] = "Two pages, separate cover",
        [PdfViewerDarkPages] = "Dark pages",
        [PdfViewerOpenDocument] = "Open the PDF",
        [PdfViewerRegions] = "Regions on page {0}",
        [PdfViewerRegion] = "Region {0} on page {1}",
        [PdfViewerRegionMoved] = "{0} moved to {1}, {2}",
        [PdfViewerRegionResized] = "{0} resized to {1} by {2}",
        [PdfViewerSearchResult] = "{0} of {1}",
        [PdfViewerNoMatches] = "No matches",
        [PdfViewerSearch] = "Find in document",
        [PdfViewerPreviousMatch] = "Previous match",
        [PdfViewerNextMatch] = "Next match",
        [PdfViewerMatchCase] = "Match case",
        [PdfViewerWholeWord] = "Whole word",
        [PdfViewerCloseSearch] = "Close",
        [PdfViewerPage] = "Page",
        [PdfViewerPageCount] = "of {0}",
        [PdfViewerZoom] = "Zoom",
        [PdfViewerOpen] = "Open a PDF",
        [PdfViewerDownload] = "Download",
        [PdfViewerPrint] = "Print",
        [PdfViewerPasswordTitle] = "Password needed",
        [PdfViewerPasswordDescription] = "This document is protected. Enter its password to open it.",
        [PdfViewerPassword] = "Password",
        [PdfViewerPasswordIncorrect] = "That password isn't right.",
        [PdfViewerPasswordSubmit] = "Open",
        [PdfViewerLink] = "Link to {0}",
        [PdfViewerPageLink] = "Go to page {0}",
        [PdfViewerSidePanel] = "Pages and outline",
        [PdfViewerPages] = "Pages",
        [PdfViewerOutline] = "Outline",
        [PdfViewerNoOutline] = "This document has no outline.",
        [PdfViewerNote] = "Note",
        [PdfViewerNoteBy] = "Note by {0}",
        [PdfViewerDraw] = "Draw a region",
        [PdfViewerKeyboardDraw] = "Drawing a region on page {0}. Arrow keys move it, Shift with arrow keys resizes it, "
            + "Enter keeps it and Escape cancels.",
        [PdfViewerNewRegion] = "New region",
        [PdfViewerKeyboardDrawCanceled] = "Drawing canceled",
        [PdfViewerKeyboardDrawKept] = "Region drawn",
        [PdfViewerPlacing] = "Click where it goes, or press Escape to cancel.",
        [PdfViewerFullScreen] = "Full screen",
        [PdfViewerFullScreenOn] = "Full screen on",
        [PdfViewerFullScreenOff] = "Full screen off",
        [PdfViewerProperties] = "Document properties",
        [PdfViewerDocumentTitle] = "Title",
        [PdfViewerDocumentAuthor] = "Author",
        [PdfViewerDocumentSubject] = "Subject",
        [PdfViewerDocumentKeywords] = "Keywords",
        [PdfViewerDocumentCreated] = "Created",
        [PdfViewerDocumentModified] = "Modified",
        [PdfViewerDocumentCreator] = "Application",
        [PdfViewerDocumentProducer] = "PDF producer",
        [PdfViewerDocumentPdfVersion] = "PDF version",
        [PdfViewerDocumentPageCount] = "Number of pages",
        [PdfViewerDocumentFileSize] = "File size",
        [PdfViewerAttachments] = "Attachments",
        [PdfViewerLayers] = "Layers",
        [PdfViewerOtherLayers] = "Other layers",
        [PdfViewerResetLayers] = "Reset layers",
        [PdfViewerLayersReset] = "Layers reset",
        [PdfViewerResults] = "Results",
        [PdfViewerDownloadAttachment] = "Download {0}",
        [RangeSliderStart] = "Minimum",
        [RangeSliderEnd] = "Maximum",
        [MultiSliderThumb] = "Value {0}",
        [RatingStar] = "1 star",
        [RatingStars] = "{0} stars",
        [RatingDisplayRated] = "Rated {0} out of {1}",
        [SignaturePadUndo] = "Undo",
        [SignaturePadClear] = "Clear",
        [SignaturePadTypeName] = "Type your name",
        [SignaturePadTypedName] = "Your full name",
        [SignaturePadFullScreen] = "Full screen",
        [SignaturePadDone] = "Done",
        [SignaturePadBlank] = "{0}, nothing drawn",
        [SignaturePadDrawn] = "{0}, signed",
        [SelectFilter] = "Filter",
        [SelectNoResults] = "No matches",
        [SelectResults] = "Results: {0}",
        [SelectEmpty] = "Nothing to choose from",
        [SelectClear] = "Clear",
        [DockGroup] = "Panel group {0}",
        [DockResize] = "Resize {0}",
        [DockCloseHint] = "Press Delete to close",
        [DockModified] = "Unsaved changes",
        [DockMenu] = "Options for {0}",
        [DockTabMenu] = "Tab options",
        [DockMoveTabBack] = "Move tab back",
        [DockMoveTabForward] = "Move tab forward",
        [DockMoveToGroup] = "Move to group",
        [DockGroupItem] = "Group {0}: {1}",
        [DockNewGroup] = "New group beside this one",
        [DockNewGroupAtEdge] = "New group at the dock's edge",
        [DockAtStart] = "At the start",
        [DockAtEnd] = "At the end",
        [DockAbove] = "Above",
        [DockBelow] = "Below",
        [DockAtTop] = "At the top",
        [DockAtBottom] = "At the bottom",
        [DockClose] = "Close",
        [DockMoved] = "{0} moved to panel group {1}.",
        [DockSizeMenu] = "Size of {0}",
        [DockLarger] = "Make {0} larger",
        [DockSmaller] = "Make {0} smaller",
        [DockMaximize] = "Maximize",
        [DockRestore] = "Restore",
        [DockMaximized] = "Panel group {0} fills the dock.",
        [DockRestored] = "All panel groups show again.",
        [DockFloatingGroup] = "Floating panel group {0}",
        [DockFloat] = "Float",
        [DockDock] = "Dock",
        [DockFloated] = "{0} floats in a window.",
        [DockPopOut] = "Open in new window",
        [DockGoToTab] = "Go to tab",
        [DockReturn] = "Return to the dock",
        [DockPoppedOut] = "{0} opened in a new window.",
        [DockReturned] = "{0} is back in the dock.",
        [DockPopOutBlocked] = "The browser blocked the new window for {0}.",
        [DockPopOutLapsed] = "The new window for {0} closed before the panel was ready. Try again.",
        [DockConnectionLost] = "The page lost its connection to the server. This panel works again when the page "
            + "reconnects.",
        [DockEmptyWindow] = "{0} isn't open right now. This window shows it again when it is.",
        [DockAway] = "Panels in their own windows",
        [DockAwayHint] = "In its own browser window",
        [DockShowWindow] = "Show its window",
        [DockOpensInWindow] = "Opens in its own browser window",
        [DockKeepDocked] = "Keep in the dock",
        [DockAutoHide] = "Auto-hide",
        [DockStrip] = "Auto-hidden panels ({0})",
        [DockRevealedGroup] = "Auto-hidden panel",
        [DockAutoHidden] = "{0} is auto-hidden.",
        [DockMoveWindow] = "Move the {0} window",
        [DockMoveWindowHint] = "Arrow keys move the window.",
        [DockResizeWindow] = "Resize the {0} window",
        [DockResizeWindowHint] = "Arrow keys resize the window.",
        [DockMovedWindow] = "The window is {0}% across and {1}% down.",
        [DockResizedWindow] = "The window is {0}% wide and {1}% tall.",
        [DockLeft] = "Left",
        [DockRight] = "Right",
        [DockUp] = "Up",
        [DockDown] = "Down",
        [DockWider] = "Wider",
        [DockNarrower] = "Narrower",
        [DockTaller] = "Taller",
        [DockShorter] = "Shorter",
        [SplitterResize] = "Resize {0}",
        [SplitterPane] = "pane {0}",
        [SplitterMenu] = "Size of {0}",
        [SplitterLarger] = "Make {0} larger",
        [SplitterSmaller] = "Make {0} smaller",
        [SplitterCollapse] = "Collapse {0}",
        [SplitterRestore] = "Restore {0}",
        [EmptyStateError] = "Something went wrong",
        [EmptyStateForbidden] = "You don't have access to this page",
        [EmptyStateNotFound] = "Page not found",
        [EmptyStateSuccess] = "Done",
        [StepperBack] = "Back",
        [StepperCompleted] = "Completed",
        [StepperCurrent] = "Current step: {0}",
        [StepperFinish] = "Finish",
        [StepperLabel] = "Progress",
        [StepperNext] = "Next",
        [StepperOptional] = "Optional",
        [PopconfirmConfirm] = "OK",
        [PopconfirmCancel] = "Cancel",
        [RibbonCollapse] = "Ribbon commands",
        [RibbonContextTab] = "{0}: {1} tab available",
        [RibbonContextTabs] = "{0}: {1} tabs available",
        [RibbonKeyTip] = "Key tip: {0}",
        [TableOfContentsNavigation] = "On this page",
        [TabsAdd] = "Add tab",
        [TabsCloseHint] = "Press Delete to close",
        [TabsCloseNamed] = "Close {0}",
        [TabsMoveHint] = "Alt+Shift and the arrow keys move this tab.",
        [TabsScrollStart] = "Scroll to earlier tabs",
        [TabsScrollEnd] = "Scroll to later tabs",
        [TagInputHint] = "Enter adds a tag. Left Arrow moves to the tags.",
        [TagInputRemove] = "Remove {0}",
        [TagInputAdded] = "{0} added",
        [TagInputRemoved] = "{0} removed",
        [TagInputClear] = "Clear",
        [TagInputDuplicate] = "{0} is already added.",
        [TagInputTooMany] = "You can add up to {0} tags.",
        [TagInputTooManyOne] = "You can add only one tag.",
        [TextFieldClear] = "Clear",
        [TextFieldShowPassword] = "Show password",
        [TextFieldTooLong] = "{0} can be at most {1} characters.",
        [TextFieldTooLongOne] = "{0} can be at most {1} character.",
        [TextFieldCount] = "{0} characters",
        [TextFieldCountOne] = "{0} character",
        [TextFieldCountOfLimit] = "{0} of {1} characters",
        [TextFieldCountOfLimitOne] = "{0} of {1} character",
        [TextFieldCharactersLeft] = "{0} characters left.",
        [TextFieldCharactersLeftOne] = "{0} character left.",
        [TextFieldMaskIncomplete] = "{0} isn't complete. Enter it as {1}.",
        [TextFieldMaskFormat] = "Enter it as {0}.",
        [TextFieldMaskOr] = "{0} or {1}",
        [RichTextEditorToolbar] = "Formatting",
        [RichTextEditorUndo] = "Undo",
        [RichTextEditorRedo] = "Redo",
        [RichTextEditorBold] = "Bold",
        [RichTextEditorItalic] = "Italic",
        [RichTextEditorUnderline] = "Underline",
        [RichTextEditorStrikethrough] = "Strikethrough",
        [RichTextEditorSubscript] = "Subscript",
        [RichTextEditorSuperscript] = "Superscript",
        [RichTextEditorCode] = "Code",
        [RichTextEditorHighlight] = "Highlight",
        [RichTextEditorParagraph] = "Paragraph",
        [RichTextEditorTextColor] = "Text color",
        [RichTextEditorDefaultColor] = "Default",
        [RichTextEditorColorPrimary] = "Primary",
        [RichTextEditorColorSecondary] = "Secondary",
        [RichTextEditorColorNeutral] = "Gray",
        [RichTextEditorColorSuccess] = "Green",
        [RichTextEditorColorWarning] = "Amber",
        [RichTextEditorColorDanger] = "Red",
        [RichTextEditorColorInfo] = "Blue",
        [RichTextEditorHeading1] = "Heading 1",
        [RichTextEditorHeading2] = "Heading 2",
        [RichTextEditorHeading3] = "Heading 3",
        [RichTextEditorQuote] = "Quote",
        [RichTextEditorBulletedList] = "Bulleted list",
        [RichTextEditorNumberedList] = "Numbered list",
        [RichTextEditorCodeBlock] = "Code block",
        [RichTextEditorOutdent] = "Outdent",
        [RichTextEditorIndent] = "Indent",
        [RichTextEditorHorizontalRule] = "Horizontal line",
        [RichTextEditorAlignStart] = "Align start",
        [RichTextEditorAlignCenter] = "Align center",
        [RichTextEditorAlignEnd] = "Align end",
        [RichTextEditorJustify] = "Justify",
        [RichTextEditorLeftToRight] = "Left-to-right",
        [RichTextEditorRightToLeft] = "Right-to-left",
        [RichTextEditorLanguage] = "Language",
        [RichTextEditorDefaultLanguage] = "Default",
        [RichTextEditorLanguageChosen] = "Language: {0}",
        [RichTextEditorPageBreak] = "Page break",
        [RichTextEditorClearFormatting] = "Clear formatting",
        [RichTextEditorFormatOn] = "{0} on",
        [RichTextEditorFormatOff] = "{0} off",
        [RichTextEditorFormattingCleared] = "Formatting cleared",
        [RichTextEditorSource] = "HTML source",
        [RichTextEditorFindAndReplace] = "Find and replace",
        [RichTextEditorPrint] = "Print",
        [RichTextEditorFind] = "Find",
        [RichTextEditorFindCount] = "{0} of {1}",
        [RichTextEditorFindNoResults] = "No results",
        [RichTextEditorLeave] = "In a list or table, press Escape, then Tab, to leave the editor.",
        [RichTextEditorFindPrevious] = "Previous match",
        [RichTextEditorFindNext] = "Next match",
        [RichTextEditorMatchCase] = "Match case",
        [RichTextEditorWholeWord] = "Whole word",
        [RichTextEditorCloseFind] = "Close",
        [RichTextEditorReplaceWith] = "Replace with",
        [RichTextEditorReplace] = "Replace",
        [RichTextEditorReplaceAll] = "Replace all",
        [RichTextEditorReplaced] = "Replaced {0}",
        [RichTextEditorFloatingToolbar] = "Selection formatting",
        [RichTextEditorLink] = "Link",
        [RichTextEditorAddLink] = "Add link",
        [RichTextEditorEditLink] = "Edit link",
        [RichTextEditorLinkText] = "Text",
        [RichTextEditorLinkAddress] = "Link",
        [RichTextEditorLinkNotAllowed] = "This kind of link isn't allowed here. Allowed: {0}",
        [RichTextEditorRelativeLinkOnly] = "Use a link within this site.",
        [RichTextEditorApplyLink] = "Apply",
        [RichTextEditorRemoveLink] = "Remove link",
        [RichTextEditorOpenLink] = "Open link",
        [RichTextEditorImage] = "Image",
        [RichTextEditorInsertImage] = "Insert image",
        [RichTextEditorEditImage] = "Edit image",
        [RichTextEditorReplaceImageHelp] = "Choose a file only if you want to replace the image.",
        [RichTextEditorImageFile] = "Image file",
        [RichTextEditorImageAlt] = "Alt text",
        [RichTextEditorImageAltHelp] = "Describes the image for people who can't see it.",
        [RichTextEditorImageDecorative] = "Decorative",
        [RichTextEditorImageDecorativeHelp] = "It adds nothing the text doesn't say, so screen readers skip it.",
        [RichTextEditorApplyImage] = "Insert",
        [RichTextEditorImageFailed] = "The image couldn't be stored. Try again.",
        [RichTextEditorImageNotAllowed] = "The image's address isn't one this editor allows.",
        [RichTextEditorTable] = "Table",
        [RichTextEditorTableMenu] = "Table options",
        [RichTextEditorAddRowAbove] = "Add row above",
        [RichTextEditorAddRowBelow] = "Add row below",
        [RichTextEditorAddColumnLeft] = "Add column left",
        [RichTextEditorAddColumnRight] = "Add column right",
        [RichTextEditorDeleteRow] = "Delete row",
        [RichTextEditorDeleteColumn] = "Delete column",
        [RichTextEditorDeleteTable] = "Delete table",
        [RichTextEditorHeaderRow] = "Header row",
        [MarkdownEditorPreview] = "Preview",
        [TourNext] = "Next",
        [TourBack] = "Back",
        [TourDone] = "Done",
        [TourSkip] = "Skip tour",
        [TourPosition] = "{0} of {1}",
        [SchedulerToday] = "Today",
        [SchedulerPreviousDay] = "Previous day",
        [SchedulerNextDay] = "Next day",
        [SchedulerPreviousWeek] = "Previous week",
        [SchedulerNextWeek] = "Next week",
        [SchedulerPreviousMonth] = "Previous month",
        [SchedulerNextMonth] = "Next month",
        [SchedulerDay] = "Day",
        [SchedulerWeek] = "Week",
        [SchedulerWorkWeek] = "Work week",
        [SchedulerMonth] = "Month",
        [SchedulerAgenda] = "Agenda",
        [SchedulerShowAgenda] = "Show as a list",
        [SchedulerNoEvents] = "No events",
        [SchedulerViews] = "View",
        [SchedulerAllDay] = "All day",
        [SchedulerAllDayItem] = "{0}, all day",
        [SchedulerNoSuchTime] = "no such time",
        [SchedulerEvents] = "{0} events",
        [SchedulerEventsOne] = "1 event",
        [SchedulerMore] = "+{0} more",
        [SchedulerMoreCount] = "+{0}",
        [SchedulerRange] = "{0} to {1}",
        [SchedulerJoin] = "{0}, {1}",
        [SchedulerZone] = "UTC{0}",
        [SchedulerPickedUp] = "{0} picked up. The arrow keys move it, Enter drops it and Escape puts it back.",
        [SchedulerResizeKeys] = "Shift with Up or Down Arrow moves its end.",
        [SchedulerPutBack] = "{0} put back.",
        [SchedulerMoved] = "{0} moved to {1}.",
        [SchedulerChangeTime] = "Change time…",
        [SchedulerChangeTimeTitle] = "Change the time of {0}",
        [SchedulerChangeTimeSave] = "Save",
        [SchedulerStart] = "Start",
        [SchedulerEnd] = "End",
        [SchedulerFirstDay] = "First day",
        [SchedulerLastDay] = "Last day",
        [SchedulerEndBeforeStart] = "The end must come after the start.",
        [SchedulerEventActions] = "Event actions",
        [SchedulerCalendarActions] = "Calendar actions",
        [SchedulerMoveHint] = "Space picks it up to move it, and Shift+F10 opens its menu.",
        [SchedulerMenuHint] = "Shift+F10 opens its menu.",
        [SchedulerSlotMenuHint] = "On a day or time, Shift+F10 opens its menu.",
        [SchedulerCantMove] = "The event can't move to that time.",
        [SchedulerTimeline] = "Timeline",
        [SchedulerResource] = "Resource",
        [SchedulerPreviousPeriod] = "Previous period",
        [SchedulerNextPeriod] = "Next period",
        [SchedulerResizeAlongKeys] = "Shift with Left or Right Arrow moves its end.",
        [SchedulerRepeats] = "repeats",
        [SchedulerScopeTitle] = "Change {0}",
        [SchedulerScope] = "Events to change",
        [SchedulerThisEvent] = "This event",
        [SchedulerThisAndFollowing] = "This and following events",
        [SchedulerAllEvents] = "All events",
        [SchedulerLoadFailed] = "Couldn't load the events.",
        [SchedulerRetry] = "Retry",
        [RecurrenceEditorFrequency] = "Repeats",
        [RecurrenceEditorNone] = "Doesn't repeat",
        [RecurrenceEditorDaily] = "Daily",
        [RecurrenceEditorWeekly] = "Weekly",
        [RecurrenceEditorMonthly] = "Monthly",
        [RecurrenceEditorYearly] = "Yearly",
        [RecurrenceEditorInterval] = "Every",
        [RecurrenceEditorDays] = "days",
        [RecurrenceEditorDaysOne] = "day",
        [RecurrenceEditorWeeks] = "weeks",
        [RecurrenceEditorWeeksOne] = "week",
        [RecurrenceEditorMonths] = "months",
        [RecurrenceEditorMonthsOne] = "month",
        [RecurrenceEditorYears] = "years",
        [RecurrenceEditorYearsOne] = "year",
        [RecurrenceEditorOn] = "Repeat on",
        [RecurrenceEditorDayOfMonth] = "A day of the month",
        [RecurrenceEditorWeekdayOfMonth] = "A weekday of the month",
        [RecurrenceEditorDay] = "Day",
        [RecurrenceEditorLastDay] = "Last day",
        [RecurrenceEditorWeek] = "Week",
        [RecurrenceEditorFirst] = "First",
        [RecurrenceEditorSecond] = "Second",
        [RecurrenceEditorThird] = "Third",
        [RecurrenceEditorFourth] = "Fourth",
        [RecurrenceEditorLast] = "Last",
        [RecurrenceEditorWeekday] = "Weekday",
        [RecurrenceEditorEnds] = "Ends",
        [RecurrenceEditorNever] = "Never",
        [RecurrenceEditorAfter] = "After a number of times",
        [RecurrenceEditorOnDate] = "On a date",
        [RecurrenceEditorCount] = "Number of times",
        [RecurrenceEditorUntil] = "End date",
        [RecurrenceEditorUntilAtLeast] = "The end date must be {0} or later.",
        [RecurrenceEditorUnreadable] = "The repeat rule can't be read.",
        [RecurrenceEditorUnsupported] = "This rule has parts the editor can't show. Changing it here removes them.",
        [ButtonCooldownLeft] = "({0})",
        [ButtonCooldown] = "Available again in {0} seconds",
        [ButtonCooldownOne] = "Available again in 1 second",
        [SpeechToTextLabel] = "Dictate",
        [SpeechToTextListening] = "Listening",
        [SpeechToTextStopped] = "Stopped listening",
        [SpeechToTextRecognizing] = "Recognizing speech",
        [SpeechToTextNotAllowed] = "The microphone isn't allowed.",
        [SpeechToTextNoSpeech] = "Nothing was heard.",
        [SpeechToTextNoMicrophone] = "No microphone was found.",
        [SpeechToTextNetwork] = "Speech recognition couldn't be reached.",
        [SpeechToTextOther] = "Speech recognition failed.",
        [SmartPasteLabel] = "Smart paste",
        [SmartPasteTitle] = "Paste text to fill the form",
        [SmartPasteText] = "Text to fill from",
        [SmartPasteFill] = "Fill",
        [SmartPasteCancel] = "Cancel",
        [SmartPasteFilling] = "Filling the form",
        [SmartPasteFilled] = "Filled {0} fields",
        [SmartPasteFilledOne] = "Filled 1 field",
        [SmartPasteNothing] = "Found nothing to fill",
        [SmartPasteFailed] = "Couldn't fill the form",
        [AsyncContentLoading] = "Loading {0}",
        [AsyncContentLoadFailed] = "Unable to load {0}.",
        [AsyncContentRetry] = "Retry",
        [ErrorBoundaryMessage] = "Something went wrong.",
        [ErrorBoundaryRetry] = "Retry",
        [BackToTopLabel] = "Back to top",
        [InPlaceEditorEdit] = "Edit",
        [InPlaceEditorSave] = "Save",
        [InPlaceEditorCancel] = "Cancel",
        [InPlaceEditorSaveFailed] = "Couldn't save. Try again.",
        [ThemePicker] = "Theme",
        [ThemeColorMode] = "Color mode",
        [ThemeLight] = "Light",
        [ThemeDark] = "Dark",
        [ThemeSystem] = "Match the device",
        [ThemePalette] = "Palette",
        [ThemeDensity] = "Density",
        [ThemeComfortable] = "Comfortable",
        [ThemeCompact] = "Compact",
        [ToastActionAvailable] = "{0} available, press F8.",
        [ToastActionsAvailable] = "{0} and {1} available, press F8.",
        [ToastDismiss] = "Close",
        [ToastRegion] = "Notifications",
        [ToolbarMore] = "More",
        [DataGridLoading] = "Loading…",
        [DataGridLoadFailed] = "Couldn't load the rows.",
        [DataGridExportFailed] = "Couldn't export the rows.",
        [DataGridRetry] = "Retry",
        [DataGridEmpty] = "Nothing to show.",
        [DataGridSelectAll] = "Select all rows",
        [DataGridSelect] = "Select",
        [DataGridSelectRow] = "Select {0}",
        [DataGridDetails] = "Details",
        [DataGridDetailsFor] = "Details for {0}",
        [DataGridDelete] = "Delete",
        [DataGridDeleteRow] = "Delete {0}",
        [DataGridRowDeleted] = "{0} deleted.",
        [DataGridRowMarkedDeleted] = "{0} marked for deletion.",
        [DataGridRowRestored] = "{0} restored.",
        [DataGridMarkedDeleted] = "Marked for deletion",
        [DataGridAddRow] = "Add row",
        [DataGridEditRow] = "Edit {0}",
        [DataGridNewRow] = "new row",
        [DataGridRowAdded] = "Row added.",
        [DataGridRowAddedHidden] = "Row added. The current filters hide it.",
        [DataGridNewRowRemoved] = "New row removed.",
        [DataGridChanged] = "Changed",
        [DataGridUnsavedChanges] = "Unsaved changes: {0}",
        [DataGridSaveChanges] = "Save changes",
        [DataGridDiscardChanges] = "Discard changes",
        [DataGridChangesSaved] = "Changes saved",
        [DataGridRowsUnder] = "Rows under {0}",
        [DataGridExport] = "Export",
        [DataGridExportCsv] = "CSV",
        [DataGridExportExcel] = "Excel",
        [DataGridExportPdf] = "PDF",
        [DataGridExportSelected] = "Selected rows only",
        [DataGridOrder] = "Order",
        [DataGridMovesOff] = "Rows can't move while they're sorted, filtered or grouped.",
        [DataGridTreeMoveHint] = "Up and Down move it past its neighbors, and Alt+Shift with the side arrows moves "
            + "it into the row above or out one level. Enter opens a menu of moves.",
        [DataGridRange] = "{0}–{1} of {2}",
        [DataGridRangeOfMany] = "{0}–{1} of many",
        [DataGridPages] = "Pages of {0}",
        [DataGridPageSize] = "Rows per page",
        [DataGridFilter] = "Filter {0}",
        [DataGridFilterOn] = "Filter {0}, on",
        [DataGridFilterAny] = "Any",
        [DataGridFilterYes] = "Yes",
        [DataGridFilterNo] = "No",
        [DataGridFilterBlank] = "Blank",
        [DataGridFilterNotBlank] = "Not blank",
        [DataGridRowsShown] = "Rows shown: {0}.",
        [DataGridRowsShownAtLeast] = "Rows shown: at least {0}.",
        [DataGridEditInvalid] = "{0} can't hold that value.",
        [DataGridPasted] = "Cells pasted: {0}",
        [DataGridPasteRejected] = "Nothing was pasted: {0}",
        [DataGridPasteOneCell] = "Paste one cell at a time.",
        [DataGridFilled] = "Cells filled: {0}",
        [DataGridFillRejected] = "Nothing was filled: {0}",
        [DataGridUndid] = "Undid the change to {0} in {1}",
        [DataGridUndidCells] = "Undid the change to {0} cells",
        [DataGridRedid] = "Redid the change to {0} in {1}",
        [DataGridRedidCells] = "Redid the change to {0} cells",
        [DataGridCopied] = "Copied {0} by {1}",
        [DataGridSelectedCount] = "{0} selected",
        [DataGridAllMatchingSelected] = "All matching rows selected",
        [DataGridSave] = "Save",
        [DataGridSaveRow] = "Save {0}",
        [DataGridCancel] = "Cancel",
        [DataGridCancelRow] = "Cancel editing {0}",
        [DataGridGroupBy] = "Group by",
        [DataGridSearch] = "Search",
        [DataGridColumnMenu] = "Options for {0}",
        [DataGridRowActions] = "Actions for {0}",
        [DataGridMoreRowActions] = "More actions for {0}",
        [DataGridRowAction] = "{0} {1}",
        [DataGridEarlier] = "Move {0} earlier",
        [DataGridLater] = "Move {0} later",
        [DataGridColumnMoved] = "{0} moved to column {1} of {2}",
        [DataGridColumns] = "Columns",
        [DataGridHide] = "Hide {0}",
        [DataGridSortAscending] = "Sort {0} ascending",
        [DataGridSortDescending] = "Sort {0} descending",
        [DataGridClearSort] = "Clear the sort on {0}",
        [DataGridGroupByColumn] = "Group by {0}",
        [DataGridStopGrouping] = "Stop grouping by {0}",
        [DataGridGroupedBy] = "Grouped by {0}",
        [DataGridUngroupedBy] = "No longer grouped by {0}",
        [DataGridPinStart] = "Pin {0} to the start",
        [DataGridPinEnd] = "Pin {0} to the end",
        [DataGridUnpin] = "Unpin {0}",
        [DataGridPinnedStart] = "{0} pinned to the start",
        [DataGridPinnedEnd] = "{0} pinned to the end",
        [DataGridUnpinned] = "{0} unpinned",
        [DataGridColumnHidden] = "{0} hidden",
        [DataGridTotals] = "Totals",
        [DataGridGroupTotals] = "Totals for {0}",
        [DataGridSum] = "Sum",
        [DataGridAverage] = "Average",
        [DataGridCount] = "Count",
        [DataGridMin] = "Min",
        [DataGridMax] = "Max",
        [DataGridResize] = "Resize {0}",
        [DataGridResizing] = "Resizing {0}, {1} pixels. Left and Right change the width, Enter keeps it, Escape "
            + "cancels.",
        [DataGridResizeWidth] = "{0} pixels",
        [DataGridResizeKept] = "{0} is {1} pixels",
        [DataGridResizeCanceled] = "Resize canceled",
        [DataGridWider] = "Make {0} wider",
        [DataGridNarrower] = "Make {0} narrower",
        [DataGridResetWidths] = "Reset column widths",
        [DataGridFitToContent] = "Fit {0} to its content",
        [DataGridFittedToContent] = "{0} fitted to its content",
        [DataGridGroupHeading] = "{0}: {1}",
        [DataGridGroupCount] = "Rows: {0}",
        [DataGridGroupNone] = "None",
        [DataGridFilterApply] = "Apply",
        [DataGridFilterClear] = "Clear",
        [DataGridFilterCondition] = "Condition",
        [DataGridFilterValue] = "Value",
        [DataGridFilterMatch] = "Match",
        [DataGridFilterAnd] = "And",
        [DataGridFilterOr] = "Or",
        [DataGridFilterSecondCondition] = "Second condition",
        [DataGridFilterSecondValue] = "Second value",
        [DataGridFilterAddCondition] = "Add a condition",
        [DataGridFilterRemoveCondition] = "Remove the second condition",
        [DataGridFilterContains] = "Contains",
        [DataGridFilterDoesNotContain] = "Doesn't contain",
        [DataGridFilterStartsWith] = "Starts with",
        [DataGridFilterEndsWith] = "Ends with",
        [DataGridFilterEqualTo] = "Is",
        [DataGridFilterNotEqualTo] = "Isn't",
        [DataGridFilterLessThan] = "Less than",
        [DataGridFilterAtMost] = "At most",
        [DataGridFilterGreaterThan] = "More than",
        [DataGridFilterAtLeast] = "At least",
        [DataGridFilterIsEmpty] = "Is empty",
        [DataGridFilterIsNotEmpty] = "Isn't empty",
        [DataGridFilterBetween] = "Between",
        [DataGridFilterTo] = "To",
        [DataGridFilterSecondTo] = "Second to",
        [DataGridSortedAscending] = "Sorted by {0}, ascending.",
        [DataGridSortedDescending] = "Sorted by {0}, descending.",
        [DataGridUnsorted] = "No longer sorted by {0}.",
        [DataGridSortPosition] = "sort {0} of {1}, {2}",
        [DataGridAscending] = "ascending",
        [DataGridDescending] = "descending",
        [TreeViewLoading] = "Loading…",
        [TreeViewLoadFailed] = "Couldn't load these items.",
        [TreeViewSelectedCount] = "{0} selected",
        [TreeViewRetry] = "Retry",
        [TreeViewEmpty] = "Nothing to show.",
        [VirtualListLoadFailed] = "Couldn't load the items.",
        [VirtualListRetry] = "Retry",
        [TreeViewMoveHint] = "Alt+Shift and the arrow keys move this item.",
        [TreeViewMovedBefore] = "{0} moved before {1}.",
        [TreeViewMovedAfter] = "{0} moved after {1}.",
        [TreeViewMovedInside] = "{0} moved into {1}.",
        [TreeViewItemCount] = "{0} items",
        [TreeViewCantMoveIntoItself] = "An item can't move into itself.",
        [TreeViewMoveIn] = "Move into the item above",
        [TreeViewMoveOut] = "Move out one level",
        [TreeViewRename] = "Rename {0}",
        [TreeViewRenamed] = "{0} renamed to {1}.",
        [TreeViewRenameHint] = "F2 renames this item.",
        [TreeViewMovedToListBefore] = "{0} moved to {2}, before {1}.",
        [TreeViewMovedToListAfter] = "{0} moved to {2}, after {1}.",
        [TreeViewMovedToListInside] = "{0} moved to {2}, into {1}.",
        [TreeSelectFilter] = "Filter",
        [TreeSelectClear] = "Clear",
        [TreeSelectMore] = "{0} more",
        [QueryBuilderMatch] = "Match",
        [QueryBuilderAll] = "All of these",
        [QueryBuilderAny] = "Any of these",
        [QueryBuilderNot] = "Not",
        [QueryBuilderField] = "Field",
        [QueryBuilderComparison] = "Comparison",
        [QueryBuilderCondition] = "Condition {0}",
        [QueryBuilderGroup] = "Group {0}",
        [QueryBuilderAddCondition] = "Add condition",
        [QueryBuilderAddGroup] = "Add group",
        [QueryBuilderRemoveCondition] = "Remove condition {0}",
        [QueryBuilderRemoveGroup] = "Remove group {0}",
        [QueryBuilderMissingField] = "The field “{0}” isn't available.",
        [QueryBuilderIsAnyOf] = "Is any of",
        [QueryBuilderIsNoneOf] = "Is none of",
        [QueryBuilderBefore] = "Before",
        [QueryBuilderOnOrBefore] = "On or before",
        [QueryBuilderAfter] = "After",
        [QueryBuilderOnOrAfter] = "On or after",
        [ViewportZoomIn] = "Zoom in",
        [ViewportZoomOut] = "Zoom out",
        [ViewportZoom] = "Zoom {0}",
        [ViewportFitWidth] = "Fit width",
        [ViewportFitPage] = "Fit page",
        [ViewportActualSize] = "Actual size",
        [SortableHandle] = "Move {0}",
        [SortableHint] =
            "Arrow keys move it, and Home and End move it to the start or end. Enter opens a menu of moves.",
        [SortableMoveUp] = "Move up",
        [SortableMoveDown] = "Move down",
        [SortableMoveToStart] = "Move to the start",
        [SortableMoveToEnd] = "Move to the end",
        [SortableMoved] = "{0} moved to position {1} of {2}.",
        [SortableGroupHint] = "Up and Down move it, and Home and End move it to the start or end. Left and Right move "
            + "it to the previous or next list. Enter opens a menu of moves.",
        [SortableRowGroupHint] = "Left and Right move it, and Home and End move it to the start or end. Up and Down "
            + "move it to the previous or next list. Enter opens a menu of moves.",
        [SortableRowHint] =
            "Left and Right move it, and Home and End move it to the start or end. Enter opens a menu of moves.",
        [SortableMoveToList] = "Move to {0}",
        [SortableMovedToList] = "{0} moved to {3}, position {1} of {2}.",
        [DropZoneHint] = "Enter opens a menu of moves.",
        [DropZoneMoved] = "{0} moved to {1}.",
    }.ToFrozenDictionary();

    /// <summary>The key of <paramref name="key"/>'s one-form, such as <see cref="FileUploadChosenOne"/> for
    /// <see cref="FileUploadChosen"/>, or <paramref name="key"/> itself when it has none. An
    /// <see cref="ITbLocalizer"/> with its own <see cref="ITbLocalizer.Plural"/> can fall back on it.</summary>
    public static string OneFormOf(string key) => OneForms.TryGetValue(key, out var one) ? one : key;

    /// <summary>The English text for <paramref name="key"/>, for a localizer of your own to fall back on.</summary>
    /// <exception cref="KeyNotFoundException">The key isn't one of these.</exception>
    public static string English(string key) => EnglishText.TryGetValue(key, out var text) ? text
        : throw new KeyNotFoundException($"{key} isn't a Trailblazor string; the keys are in {nameof(TbStrings)}.");
}
