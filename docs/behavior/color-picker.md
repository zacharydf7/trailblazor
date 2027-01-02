# Color picker

Pattern: none for the whole control; its parts follow [Radio group](https://www.w3.org/WAI/ARIA/apg/patterns/radio/) and [Slider](https://www.w3.org/WAI/ARIA/apg/patterns/slider/)

Familiar apps: a browser's color input, the color pickers in design tools and browser developer tools

## Keyboard

- [x] Enter in the text box takes a typed color and writes it in full. `ColorPickerTests.Typing_ShouldTakeAShortHexAsTheFullColor_WhenEnterIsPressed`
- [x] Text that isn't a color stays in the box with a message, and the value stays as it was. `ColorPickerTests.Typing_ShouldExplainAndKeepTheText_WhenItIsntAColor`
- [x] Enter or Space on the picker button opens the picker. `PopoverTests.Popover_ShouldTakeFocusAndGiveItBack_WhenOpenedAndClosedWithTheKeyboard`
- [x] The arrows move between swatches and choose one, wrapping at both ends. `ColorPickerTests.Swatches_ShouldBeRadiosChosenWithTheArrows_WhenThePickerIsOpen`, `ColorPickerTests.Swatches_ShouldWrapAround_WhenAnArrowKeyIsPressedAtTheEnd`
- [x] The arrows, Home, End, Page Up and Page Down change a slider, since they're native. `ColorPickerTests.Sliders_ShouldChangeTheColorAndKeepTheHue_WhenTheBrightnessGoesToBlack`
- [x] In right-to-left text, Left raises a slider and Right lowers it, in WebKit too. `ColorPickerTests.Sliders_ShouldRaiseTheValueWithTheLeftArrow_WhenThePageIsRightToLeft`
- [x] Up and Down step the Red, Green and Blue boxes, since they're native number inputs. `TbColorPicker.razor`
- [x] Escape closes the picker and returns focus to its button. `PopoverTests.Popover_ShouldTakeFocusAndGiveItBack_WhenOpenedAndClosedWithTheKeyboard`
- [x] Tabbing out of the picker closes it. `PopoverTests.Popover_ShouldClose_WhenTabMovesFocusOutOfThePanel`

## Pointer

- [x] Clicking around the text box, such as on the field's padding, focuses it, unless it lands on a button. `FieldBoxTests.Box_ShouldFocusItsInput_WhenItsPaddingIsPressed`
- [x] Clicking the pad sets saturation and brightness, and the sliders follow. `ColorPickerPadTests.Pad_ShouldSetSaturationAndBrightness_WhenClicked`
- [x] Dragging keeps following the pointer outside the pad, since it captures the pointer. `color-picker.js`
- [x] The thumb follows a drag at once, but the value changes only a few times a second and once more when the drag ends, so a drag over a slow link doesn't send a message per frame. `ColorPickerPadTests.Pad_ShouldReportADragAFewTimesASecondAndAtItsEnd_WhenThePointerMovesAcrossIt`
- [x] The hue, saturation, brightness and opacity sliders change the value at most every 50 ms while they move, and once more when they stop. `SliderDragTests.ColorPickerSlider_ShouldReportAFewTimesASecond_WhenItMovesEveryFrame`
- [x] Right-clicking the pad leaves the color alone. `ColorPickerPadTests.Pad_ShouldLeaveTheColorAlone_WhenRightClickedAfterTheColorWasTyped`
- [x] Clicking a swatch chooses it. `TbColorPickerTests.Swatch_ShouldChooseItsColor_WhenChanged`
- [x] The opacity slider shows and sets the alpha. `ColorPickerTests.Opacity_ShouldShowAndSetTheAlpha_WhenAlphaIsOn`
- [x] The eyedropper takes a color from the screen, and only shows where the browser has one. `ColorPickerTests.Eyedropper_ShouldTakeTheColorFromTheScreen_WhenTheBrowserHasOne`
- [x] Canceling the eyedropper keeps the color. `browser.js`
- [x] In Playwright, `UseFakeBrowserAsync` gives every browser an eyedropper, so the button shows; the eyedropper picks the color `page.Tb().Browser.SetPickedColorAsync` sets, or cancels while none is set. `FakeBrowserTests.SetPickedColor_ShouldGiveTheEyedropperThatColor_WhenTheEyedropperIsPressed`, `FakeBrowserTests.UseFakeBrowser_ShouldCancelTheEyedropper_WhenNoColorIsSet`
- [x] While the eyedropper is open, open dialogs' scrims clear, in the top layer and on the page layer, so they don't darken what's picked. `ColorPickerTests.Eyedropper_ShouldClearTheScrimsOfOpenDialogs_WhileItIsOpen`, `ColorPickerTests.Eyedropper_ShouldClearAPageLayerDialogsScrim_WhileItIsOpen`
- [x] `EyedropperOpenChanged` is raised with `true` before the eyedropper opens and with `false` once it closes, whether a color was picked or not, after a picked color reaches `ValueChanged`, and it opens only once the app's change for `true` is on the page. `ColorPickerTests.Eyedropper_ShouldOpenOnlyAfterTheAppsChangeIsOnThePage_WhenTheAppIsToldItWillOpen`, `TbColorPickerTests.Eyedropper_ShouldTellTheAppBeforeItOpensAndAfterTheColorIsSet_WhenAColorIsPicked`, `TbColorPickerTests.Eyedropper_ShouldTellTheAppItClosed_WhenNothingIsPicked`
- [x] With `PaletteOnly`, a typed color must be one of the palette's, and there's no eyedropper unless `Eyedropper` is true; a color it takes can be outside the palette. `TbColorPickerTests.Eyedropper_ShouldShow_WhenTurnedOnOrLeftOutWithoutPaletteOnly`, `TbColorPickerTests.Eyedropper_ShouldTakeAColorOutsideThePalette_WhenPaletteOnly`, `TbColorPickerTests.PaletteOnly_ShouldTurnDownATypedColor_WhenItIsntInThePalette`, `TbColorPickerTests.PaletteOnly_ShouldLeaveOutTheCustomPickerAndTheEyedropper_WhenSet`
- [x] Text that isn't a color, and with `PaletteOnly` a color outside the palette, shows its message and stops the form when a static form posts it or the app sets it, unless the field is disabled or read-only. With `Eyedropper` true, a color outside the palette goes through. A static form's post must be full hex, as its box asks. `TbColorPickerTests.Submit_ShouldRefuseAColorThatCantBeTyped_WhenAStaticFormPostsIt`, `TbFormTests.Submit_ShouldAllowANumberPastItsLimit_WhenTheFieldIsDisabledOrReadOnly`
- [x] Clicking elsewhere closes the picker. `PopoverTests.Popover_ShouldCloseFromCodeAndOnAClickElsewhere_WhenItsOpenIsBound`

## Touch

- [x] A tap on the field's padding focuses the text box in Chromium and Firefox. `FieldBoxTests.Box_ShouldFocusItsInput_WhenItsPaddingIsTapped`
- [ ] A tap on the field's padding focuses the text box in Safari too. Playwright's WebKit sends that tap no click. UNCONFIRMED
- [x] Dragging on the pad works by pointer events, and `touch-action: none` keeps the page from scrolling instead. `trailblazor.css`
- [x] Another finger on the pad doesn't move or end a drag already running, a finger's or a mouse's. `SecondFingerTests.ColorPad_ShouldFollowOnlyWhatStartedTheDrag_WhenAFingerLandsMeanwhile`
- [x] A pointer canceled mid-drag ends the drag and keeps the last color. `color-picker.js`

## Focus

- [x] A control outside the picker that takes focus after the picker starts to close keeps it, as with a popover. `popover.js`
- [x] `@bind-Open` opens and closes the color panel from code and reports the user closing it. Only a new value from the parent opens or closes it. `PickersOpenTests.Picker_ShouldOpenFromCodeAndReportAClose_WhenItsOpenIsBound`, `TbColorPickerTests.Open_ShouldFollowOnlyANewValueFromTheParent_WhenTheUserClosesThePanel`
- [x] Opening puts focus on the chosen swatch, as Tab would, so the arrows move from it. `RadioStopsTests.ColorPicker_ShouldTakeFocusOnTheChosenSwatch_WhenItOpens`
- [x] The checked swatch is marked inside its edge, so a focus ring on it stays visible. `ColorPickerTests.Swatch_ShouldMarkItsCheckWithoutTheFocusRing_WhenItIsChecked`
- [x] Opening with no palette puts focus on the first control. `popover.js`
- [x] Clearing moves focus to the text box. `ColorPickerTests.Clear_ShouldEmptyTheColorAndFocusTheBox_WhenClicked`
- [x] The eyedropper and picker buttons are described by the field's label, as the clear button is, so several fields' buttons can be told apart. `TbColorPickerTests.Render_ShouldDescribeTheEyedropperAndPaletteButtonsByTheFieldsLabel_WhenLabeled`
- [x] A read-only field turns off the picker's controls and its buttons. `TbColorPickerTests.Render_ShouldTurnOffEveryControlInThePanel_WhenReadOnly`
- [x] `Start` and `End` content sit in the box before and after the input, with `End` before the field's own buttons, on a static page too. `FieldAdornmentTests.Render_ShouldPutTheAppsStartAndEndFirstInTheBoxsSlots_WhenGivenStartAndEnd`
- [x] In forced colors, the checked swatch has a border in the system's highlight color. `ColorPickerTests.Swatch_ShouldTakeTheHighlightBorder_WhenCheckedWithColorsForced`
- [x] The panel fades in, and in Chrome and Edge fades out, inert and hidden from screen readers, once closed; with reduced motion it opens and closes at once. `trailblazor.css`

## Telemetry

- [x] With a `TelemetryName`, a drag on the pad or a slider counts one `change` when it's let go, and a swatch, a typed color, an eyedropper pick or the clear button counts one each. `FieldTelemetryTests.ColorPicker_ShouldCountASliderDragOnceWhenLetGo_WhenTheHueMovesThroughSeveralValues`, `FieldTelemetryTests.ColorPicker_ShouldCountAPadDragOnce_WhenItsScriptReportsTheDragsEnd`, `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`, `FieldTelemetryTests.ColorPicker_ShouldCountOneChange_WhenASwatchIsChosen`

## Testing helpers

- [x] The testing helpers clear a `Clearable` field with its button, and say so when it has none. `HelperReadTests.ColorPicker_ShouldEmptyTheField_WhenCleared`, `HelperReadTests.Fields_ShouldClearAndTakeTextTheyCantRead_WhenTheHelpersAreUsed`

## Not applicable

- Keys on the pad: it's for the pointer and hidden from screen readers, and the sliders give the keyboard the same control.
- Clicking the preview beside the box to open the picker: it's decorative, and the picker button opens it.
- Choosing a swatch closing the picker: it stays open, so someone can compare colors.
