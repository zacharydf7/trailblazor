# PDF viewer

Pattern: [Listbox](https://www.w3.org/WAI/ARIA/apg/patterns/listbox/) for the regions on a page; the viewer itself is a named region with a scrolling area that takes focus

Familiar apps: Adobe Acrobat Reader, the PDF viewers built into Chrome, Edge and Firefox, Preview on macOS

A test named after a `*.spec.ts` or `*.test.ts` file comes from the script's own suites in `src/pdf-viewer-core/test`.

## Keyboard

- [x] The scrolling area is a tab stop, with its focus ring inside it, so arrow keys scroll a page zoomed past the viewer. `options.spec.ts arrowKey_ShouldScrollZoomedPage_WhenViewportHasFocus`, `options.spec.ts viewport_ShouldShowFocusRingInsideItself_WhenReachedByTab`
- [x] A page's regions are one tab stop: the selected region, or else the first in focus order, or in reading order. `regions.spec.ts regionList_ShouldBeOneTabStopAtFirstRegionInReadingOrder_WhenNothingIsSelected`, `regions.spec.ts regionList_ShouldPutTabStopOnSelectedRegion_WhenFocusIsOutsideIt`, `regions.spec.ts regionList_ShouldBeOneTabStopAtFirstRegionInFocusOrder_WhenRegionsHaveOne`
- [x] Arrow keys move focus between regions without selecting, in reading order or the regions' focus order, and skip regions the user can't reach; Home and End go to the first and last. `regions.spec.ts arrowKeys_ShouldMoveFocusInReadingOrderWithoutSelecting_WhenPressed`, `regions.spec.ts arrowKeys_ShouldMoveFocusInFocusOrder_WhenRegionsHaveOne`, `regions.spec.ts arrowKeys_ShouldSkipRegionsUserCannotReach_WhenMovingFocus`
- [x] Space or Enter selects the focused region, and with `SelectOnFocus` focus alone selects it. `keyboard-editing.ts`, `regions.spec.ts focus_ShouldSelectRegion_WhenSelectOnFocusIsOn`
- [x] Alt with an arrow key moves the focused region one page unit as displayed, at any rotation; adding Shift resizes it, and adding Ctrl takes the large step. The keys and steps are options. `regions.spec.ts altArrowKey_ShouldSelectAndMoveFocusedRegion_WhenPressed`, `regions.spec.ts altShiftArrowKey_ShouldResizeFocusedRegion_WhenPressed`, `regions.spec.ts altArrowKey_ShouldMoveRegionAsDisplayed_WhenPageIsRotated`, `regions.spec.ts altArrowKey_ShouldMoveByConfiguredSteps_WhenStepsAndModifiersAreSet`
- [x] Arrow keys pressed while Alt stays down are one change, reported when Alt is released or something else interrupts. `regions.spec.ts altArrowKeys_ShouldReportOneNudge_WhenPressedWhileAltIsHeld`, `regions.spec.ts altArrowKeys_ShouldReportRun_WhenWindowLosesFocusWhileAltIsHeld`
- [x] With `KeyboardScope`, the same keys move the selected region while focus is in the app's element, or nowhere. `regions.spec.ts altArrowKey_ShouldMoveSelectedRegion_WhenPressedWithFocusInScope`, `regions.spec.ts altArrowKey_ShouldMoveSelectedRegion_WhenNothingHasFocus`
- [x] Delete removes the focused region unless it's locked, or asks the app through `OnDeleteRequested`. Focus moves to the next region, then the previous one, then the page. `regions.spec.ts deleteKey_ShouldRemoveFocusedRegion_WhenNotLocked`, `regions.spec.ts deleteKey_ShouldMoveFocusToNextRegion_WhenFocusedRegionIsRemoved`, `regions.spec.ts deleteKey_ShouldMoveFocusToPage_WhenOnlyRegionIsRemoved`, `regions.spec.ts deleteKey_ShouldDoNothing_WhenLocked`, `regions.spec.ts deleteKey_ShouldAskBeforeRemovingRegion_WhenPressed`
- [x] Escape clears the selection, and during a drag or a drawing it puts the region back or discards the draft. `regions.spec.ts escapeKey_ShouldClearSelection_WhenRegionIsFocused`, `dense-pages.spec.ts escape_ShouldRestoreRegion_WhenPressedDuringMove`, `dense-pages.spec.ts escape_ShouldDiscardDraft_WhenPressedDuringDraw`
- [x] With `KeyboardEditing` off, only the focus and selection keys work, and the others reach the app. `options.spec.ts keys_ShouldReachHostAndChangeNothing_WhenKeyboardEditingIsOff`, `keyboard-editing.test.ts keyAction_ShouldStillMoveFocusAndSelect_WhenKeyboardEditingIsOff`
- [x] Keys the viewer doesn't use reach the app. `regions.spec.ts otherKeys_ShouldReachHost_WhenRegionIsFocused`
- [ ] Drawing a new region with the keyboard, the alternative to dragging that WCAG 2.5.7 asks for. #913

## Pointer

- [x] Ctrl with the wheel zooms around the pointer, unless `WheelZoom` is off; the wheel alone scrolls. `options.spec.ts controlWheel_ShouldZoomAndKeepPointOverPointer_WhenScrolled`, `options.spec.ts controlWheel_ShouldBeLeftToPage_WhenWheelZoomIsOff`, `options.spec.ts wheel_ShouldScrollNotZoom_WhenControlIsNotHeld`
- [x] The draw tool draws a rectangle with a drag, and a click that barely moves draws nothing. `TbPdfViewerEndToEndTests.DrawTool_ShouldCreateDomRegionAndNotifyDotNet_WhenDraggedWithRealMouse`, `regions.spec.ts drawRect_ShouldIgnoreClick_WhenPointerDoesNotMoveFarEnough`
- [x] With `OnRegionDrawn`, a drawing stays a visible draft until the app keeps it or its handler finishes. `regions.spec.ts regionDrawn_ShouldLeaveVisibleDraftAndNoRegion_WhenListenerCancelsEvent`, `FakePdfViewerTests.SimulateDrawAsync_ShouldHoldDraftUntilHandlerKeepsIt_WhenHandlerDecides`
- [x] A click selects a region. A click on an empty part of the page clears the selection, and so does one outside the viewer with `ClearSelectionOnOutsidePress`. `regions.spec.ts region_ShouldBecomeSelected_WhenClicked`, `regions.spec.ts selection_ShouldClear_WhenClickingEmptyPageArea`, `interaction.spec.ts outsidePress_ShouldClearSelection_WhenClearSelectionOnOutsidePressIsOn`
- [x] Dragging moves a region by the distance dragged, at any zoom and rotation, and keeps it on its page; a locked region stays put. `regions.spec.ts region_ShouldMoveByDraggedDistance_WhenDraggedAtZoom`, `dense-pages.spec.ts drag_ShouldFollowPointer_WhenPageIsRotated`, `regions.spec.ts region_ShouldStayOnPage_WhenDraggedPastEdge`, `regions.spec.ts region_ShouldNotMove_WhenLocked`
- [x] The selected region's eight handles resize it from the side or corner grabbed. `regions.spec.ts handle_ShouldResizeFromThatCorner_WhenDragged`, `regions.spec.ts handle_ShouldNotJump_WhenGrabbedOffCenter`
- [x] With the border hit area, only an unselected region's edges catch the pointer, so inner regions stay reachable. `dense-pages.spec.ts press_ShouldSelectOuterRegion_WhenPressedOnItsBorder`, `dense-pages.spec.ts press_ShouldReachInnerRegionThroughOuterRegion_WhenPressedOnInnerBorder`
- [x] The document's text can be selected outside regions. `regions.spec.ts regions_ShouldNotBlockTextSelection_WhenPointerIsOutsideThem`
- [x] A second pointer is ignored while one drags. `interaction.spec.ts drag_ShouldIgnoreAnotherPointer_WhenItMovesAndLiftsOutsidePage`

## Toolbar

- [x] The toolbar has page buttons, a page field with the page count, zoom buttons, a zoom menu with fit width, fit page and preset levels, rotation and download; a button that can't act is disabled. `TbPdfViewerToolbarTests.Toolbar_ShouldOfferDownloadButNotOpen_WhenCalled`, `TbPdfViewerToolbarTests.DownloadButton_ShouldBeDisabled_WhenNoDocumentIsOpen`, `TbPdfViewerTests.Toolbar_ShouldDisablePreviousButton_WhenOnFirstPage`, `TbPdfViewerToolbarTests.ZoomMenu_ShouldShowTheFitMode_WhenADocumentOpens`, `TbPdfViewerToolbarTests.ZoomMenu_ShouldZoomToTheChoice_WhenOneIsChosen`, `TbPdfViewerToolbarTests.ZoomInButton_ShouldZoomFromTheShownZoom_WhenClicked`
- [x] Typing a page number in the page field goes to that page. `TbPdfViewerToolbarTests.PageField_ShouldGoToThePage_WhenOneIsTyped`, `TbPdfViewerEndToEndTests.ToolbarPageField_ShouldGoToThePage_WhenANumberIsTyped`
- [x] Download saves the document under its file name, or `DownloadFileName`, in every browser. `TbPdfViewerEndToEndTests.ToolbarDownload_ShouldSaveTheDocument_WhenClicked`, `TbPdfViewerToolbarTests.DownloadButton_ShouldDownloadTheDocument_WhenClicked`, `TbPdfViewerToolbarTests.DownloadButton_ShouldUseTheFileName_WhenGivenOne`
- [x] `ShowDownload` off takes away the button and its shortcut. `TbPdfViewerToolbarTests.Toolbar_ShouldLeaveOutDownload_WhenShowDownloadIsOff`
- [x] With `ShowOpen`, the user can open a PDF from their device, and it shows until `Source` changes. `TbPdfViewerEndToEndTests.ToolbarOpen_ShouldShowTheChosenFile_WhenOneIsPicked`, `TbPdfViewerToolbarTests.OpenButton_ShouldOpenTheFilePicker_WhenShowOpenIsOn`, `TbPdfViewerToolbarTests.OpenInput_ShouldShowTheChosenFileUntilSourceChanges_WhenAFileIsChosen`
- [x] The keyboard shortcuts act while focus is in the viewer and, all but Open, while a document is open. They take the browser's own keys such as Ctrl+S, and can be changed or turned off; a key a hotkey can't read, or one key for two actions in any modifier order, throws naming the properties. `TbPdfViewerEndToEndTests.PageShortcut_ShouldTurnThePage_WhenPressedInTheViewer`, `TbPdfViewerToolbarTests.Shortcuts_ShouldWaitForADocument_WhenNoneIsOpen`, `TbPdfViewerToolbarTests.ZoomShortcuts_ShouldZoom_WhenPressed`, `TbPdfViewerToolbarTests.RotateShortcut_ShouldTurnThePagesClockwise_WhenPressed`, `TbHotkeyTests.ReadKeys_ShouldWriteEachChordOneWay_WhenGivenModifiersInAnyOrder`, `TbPdfViewerEndToEndTests.DownloadShortcut_ShouldSaveTheDocument_WhenPressed`, `TbPdfViewerToolbarTests.PageShortcuts_ShouldTurnThePage_WhenPressed`, `TbPdfViewerToolbarTests.Shortcuts_ShouldTurnOneOff_WhenSetToNull`, `TbPdfViewerToolbarTests.Shortcuts_ShouldThrowNamingTheShortcut_WhenAKeyIsUnreadable`, `TbPdfViewerToolbarTests.Shortcuts_ShouldThrowNamingBoth_WhenTwoShareAKey`, `TbPdfViewerToolbarTests.Shortcuts_ShouldAllowAKeyOfAFeatureThatIsOff_WhenGivenItForAnother`
- [x] `OnZoomChanged` and the controller's `Zoom` report the zoom, which is forgotten when the document closes, carries over with `KeepZoom` and passes to a controller that replaces another. `TbPdfViewerToolbarTests.Controller_ShouldTakeTheZoom_WhenItReplacesAnother`, `TbPdfViewerToolbarTests.OnZoomChanged_ShouldReportEachZoom_WhenTheToolbarIsHidden`, `TbPdfViewerToolbarTests.Controller_ShouldForgetTheZoom_WhenTheDocumentCloses`, `TbPdfViewerToolbarTests.Zoom_ShouldCarryOver_WhenKeepZoomIsOn`
- [x] Print, from the toolbar, Mod+P or `PrintAsync`, draws every page as displayed into images that appear only in print, fetching what a range-loaded document hasn't yet, and leaves nothing behind, waiting for a dialog that outlasts the print call; closing the document stops it, and a failure goes to `OnError`. `print.spec.ts print_ShouldDrawEveryPageAsDisplayed_WhenTheDialogOpens`, `print.spec.ts print_ShouldWaitForTheDialog_WhenPrintReturnsBeforeItCloses`, `print.spec.ts print_ShouldReject_WhenNoDocumentIsOpen`, `robustness.spec.ts print_ShouldResolveAndReportTheFailure_WhenItFails`, `print.spec.ts print_ShouldShowOnlyThePageImages_WhenPrintMediaApplies`, `print.spec.ts print_ShouldFetchAndPrintEveryPage_WhenTheDocumentLoadedInRanges`, `print.spec.ts print_ShouldLeaveNothingBehind_WhenTheDialogCloses`, `print.spec.ts print_ShouldPrintOnce_WhenCalledAgainWhilePreparing`, `print.spec.ts print_ShouldStopWithoutPrinting_WhenTheDocumentClosesWhilePreparing`, `TbPdfViewerEndToEndTests.ToolbarPrint_ShouldPrintEveryPageOfARangeLoadedFile_WhenClicked`, `TbPdfViewerToolbarTests.PrintButton_ShouldPrintTheDocument_WhenClicked`, `TbPdfViewerToolbarTests.Toolbar_ShouldLeaveOutPrint_WhenShowPrintIsOff`, `TbPdfViewerToolbarTests.PrintButton_ShouldBeDisabled_WhenNoDocumentIsOpen`, `TbPdfViewerTelemetryTests.Telemetry_ShouldCountAPrint_WhenTheToolbarPrints`
- [ ] Panels for thumbnails and the outline. #819

## Touch

- [ ] Pinch zoom, and drawing, moving and resizing regions by touch or pen, verified on devices. #821

## Focus

- [x] The viewer is a region named "PDF viewer" unless the app names it. `regions.spec.ts viewer_ShouldBeNamedRegionWithNamedPages_WhenDocumentIsOpen`
- [x] Regions are options, named by their label or "Region 3 on page 2", with `aria-selected`. `TbPdfViewerEndToEndTests.Region_ShouldHaveAccessibleRoleAndName_WhenAddedFromDotNet`
- [x] Moves and resizes made with the keyboard are announced politely, and so is the app's own message, even one that repeats. `regions.spec.ts altArrowKey_ShouldAnnounceNewPosition_WhenRegionIsMovedOrResized`, `regions.spec.ts announce_ShouldPutMessageInLiveRegion_WhenApplicationAnnounces`, `regions.spec.ts announce_ShouldClearRegionFirst_WhenMessageRepeats`
- [x] Focusing a region that's partly out of view doesn't scroll the page. `dense-pages.spec.ts press_ShouldNotScrollPage_WhenFocusingPartlyVisibleRegion`
- [x] Read-only keeps the user from selecting, drawing and editing, except regions marked editable, which become the tab stop. `interaction.spec.ts readOnly_ShouldIgnorePressAndDrag_WhenUserActsOnRegion`, `interaction.spec.ts readOnly_ShouldLeaveOnlyEditableRegionAsTabStop_WhenTurnedOn`
- [x] axe finds no serious violations with regions, without them, zoomed, or with no document. `accessibility.spec.ts viewer_ShouldHaveNoSeriousAccessibilityViolations_WhenShowingPageWithRegions`, `accessibility.spec.ts viewer_ShouldHaveNoSeriousAccessibilityViolations_WhenNoDocumentIsOpen`
- [ ] A tagged document's headings, lists and tables reach screen readers. #820

## Documents

- [x] A URL loads with range requests when the server offers them, so the first page shows before the rest arrives. `TbPdfViewerEndToEndTests.UrlSource_ShouldUsePartialResponses_WhenServedByAspNetCore`
- [x] A large document from a URL that loads whole, because the server offered no ranges, logs a warning that says how to fix the server. `TbPdfViewerTests.DocumentLoaded_ShouldLogAWarningWithoutTheQuery_WhenTheBrowserLoadedTheWholeFile`, `document.spec.ts open_ShouldReportDocumentsSize_WhenServerOffersNoRanges`
- [x] A local file opens in the browser, and no PDF bytes cross the circuit. `TbPdfViewerEndToEndTests.Circuit_ShouldCarryNoPdfBytes_WhenOpeningLocalFile`
- [x] A stream source on the server loads through the viewer's endpoint with range requests, and no PDF bytes cross the circuit. `TbPdfViewerEndToEndTests.StreamSource_ShouldLoadInRangesWithNoPdfBytesOnTheCircuit_WhenServedByTheEndpoint`
- [x] A document that can't open reports why: not a PDF, missing or refused, or needing a password. `document.spec.ts open_ShouldReportInvalidPdf_WhenGivenNonPdfData`, `document.spec.ts open_ShouldReportNetworkError_WhenDocumentIsMissing`, `document.spec.ts open_ShouldReportPasswordRequired_WhenDocumentHasUserPassword`, `TbPdfViewerEndToEndTests.SecureDocument_ShouldReportNetworkError_WhenUserIsNotSignedIn`
- [ ] A password prompt for a document that needs one. #819
- [x] Opening documents quickly one after another keeps only the latest. `document.spec.ts open_ShouldKeepOnlyLatestDocument_WhenCalledRapidly`
- [x] Zoom, fit width and fit page, and rotation of the view or of one page. `document.spec.ts zoom_ShouldReportDisplayedScale_WhenZoomIsFitMode`, `options.spec.ts setPageRotation_ShouldGiveFinalRotation_WhenPageAlreadyHasOne`
- [x] Text in a font the document doesn't embed is drawn in the device's fonts, and CJK text reads through character maps. `fonts.spec.ts page_ShouldDrawEveryLine_WhenStandardFontsAreNotEmbedded`, `fonts.spec.ts textLayer_ShouldHaveJapaneseText_WhenFontNeedsCMapFiles`
- [x] The viewer keeps working when the circuit is lost. `TbPdfViewerEndToEndTests.Viewer_ShouldKeepWorking_WhenCircuitIsLost`

## Render modes

- [x] On a static page, and while a page prerenders, it shows a link to a URL source's document instead of the viewer. `TbPdfViewerTests.TbPdfViewer_ShouldLinkToTheDocument_WhenThePageIsStatic`
- [x] Under the strict Content Security Policy that `TRAILBLAZOR_CSP=strict` sends, which already allows `'wasm-unsafe-eval'`, plus `worker-src 'self'`, it runs its worker and causes no violation, which Chromium checks for every test of `TbPdfViewerEndToEndTests` through `PolicyWatch`. `TbPdfViewerEndToEndTests.TbPdfViewer_ShouldRenderDocumentWithoutErrors_WhenGivenUrlSource`
- [x] The browser suite passes in the WebAssembly and Auto render modes, which CI's weekly legs run. `TbPdfViewerEndToEndTests.TestHost_ShouldRunThePageInTheChosenRenderMode_WhenStarted`
- [x] The viewer's text and announcements, and the fallback link, can be translated through `Labels`, or else through the app's text for `TbStrings`. `TbPdfViewerTests.Toolbar_ShouldUseTheLabels_WhenGivenSome`, `TbPdfViewerTests.Toolbar_ShouldUseTheAppsText_WhenALabelIsLeftNull`, `regions.spec.ts labels_ShouldRenameViewerPagesAndRegions_WhenChanged`, `regions.spec.ts labels_ShouldNameNewPagesAndAnnounceTurns_WhenSetBeforeTheDocumentOpens`

## Telemetry

- [x] With a `TelemetryName`, it counts shown once, and a use for each document opened, page change, zoom from its toolbar, download, print, and region drawn, moved, resized or deleted. `TbPdfViewerTelemetryTests.Telemetry_ShouldCountShownOnceAndEachUse_WhenNamed`, `TbPdfViewerTelemetryTests.Telemetry_ShouldCountADownload_WhenTheToolbarDownloads`, `TbPdfViewerTelemetryTests.Telemetry_ShouldCountAPrint_WhenTheToolbarPrints`, `TbPdfViewerTelemetryTests.Telemetry_ShouldCountEachDrawAndDeleteOnce_WhenHandlersDecide`
- [x] Each document's load is timed in `trailblazor.load.duration`, in a `TbPdfViewer load` span, and a document that can't open is counted as failed with its error code. `TbPdfViewerTelemetryTests.Load_ShouldBeTimedInASpan_WhenTheDocumentOpens`, `TbPdfViewerTelemetryTests.Load_ShouldCountTheFailureByItsCode_WhenTheDocumentCantOpen`
- [x] Zooming with Ctrl and the wheel is counted once a gesture rests, as `zoom`. `options.spec.ts controlWheel_ShouldReportOneZoom_WhenAGestureRests`, `TbPdfViewerTelemetryTests.WheelZoom_ShouldCountOneUse_WhenTheViewerReportsIt`

## Styles

- [x] The viewer links its own stylesheet when its first document opens; until then its element is empty. `viewer-element.ts`
- [x] In forced colors, regions stay distinguishable. `forced-colors.spec.ts regions_ShouldStayDistinguishable_WhenHighContrastModeIsOn`
- [x] Theme tokens, a dark theme in which the page stays paper while the viewer's own parts follow, and right-to-left layouts, where the document area stays left to right and the toolbar's page arrows turn around. `theme.spec.ts background_ShouldFollowTheThemesSunkenSurface_WhenTrailblazorsTokensAreLoaded`, `theme.spec.ts page_ShouldStayWhitePaper_WhenThePageIsDark`, `theme.spec.ts drawRect_ShouldCreateRegionWhereDragged_WhenThePageIsRightToLeft`, `TbPdfViewerEndToEndTests.ToolbarArrows_ShouldTurnAround_WhenThePageIsRightToLeft`

## Not applicable

- Typing a region's name to move to it, which the listbox pattern suggests: regions are shapes on a page, often without a visible name, and arrow keys follow reading order instead.
- Filling in forms, saving annotations into the file and running a document's JavaScript: the viewer never changes a document, and it ships without pdf.js's scripting.
