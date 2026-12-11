# Theme picker

Pattern: a [toggle group](toggle-group.md), so toggle buttons from [Button](https://www.w3.org/WAI/ARIA/apg/patterns/button/) with one tab stop; past four palettes, the palettes are a [select](select.md)

Familiar apps: the Light, Dark and System choice in GitHub's appearance settings and in Windows

## Keyboard

- [x] Tab enters on the pressed choice and leaves in one stop. `ToggleGroupTests.ToggleGroup_ShouldBeOneTabStopLandingOnThePressedItem_WhenTabbedThrough`
- [x] Left, Right, Home and End move between the choices without picking one. `ToggleGroupTests.ToggleGroup_ShouldMoveFocusAndPressWithTheKeys_WhenTheArrowsHomeEndAndSpaceAreUsed`
- [x] Enter and Space pick the focused choice. `ThemeTests.ThemePicker_ShouldPickTheFocusedMode_WhenSpaceOrEnterIsPressed`
- [x] The palette and density groups are one tab stop each and take the same keys, since they're toggle groups. `TbThemePicker.razor`
- [x] Past four palettes, the palettes' select takes a select's keys. `TbThemePicker.razor`

## Pointer

- [x] A click picks the mode, and the page changes at once. `ThemeTests.ThemePicker_ShouldShowAndRememberTheChosenMode_WhenAnItemIsPressed`
- [x] The choice comes back after a reload, before the page is interactive. `ThemeTests.ThemePicker_ShouldShowAndRememberTheChosenMode_WhenAnItemIsPressed`
- [x] Clicking the pressed choice keeps it, so one always stays picked. `TbThemePicker.razor`
- [x] The device's setting, once picked, follows the device as it changes. `trailblazor.css`
- [x] The picker follows a mode set elsewhere through `IThemeService`. `TbThemePicker.razor`
- [x] `IThemeService.IsDark` follows the mode, and in System mode the device, raising `Changed` when the device switches while `TbRoot` is on the page. `ThemeTests.IsDark_ShouldFollowTheDevice_WhenItSwitchesInSystemMode`, `ThemeServiceTests.IsDark_ShouldFollowTheModeAndInSystemModeTheDevice_WhenLoaded`, `ThemeServiceTests.SwitchDevice_ShouldChangeIsDarkAndRaiseChanged_WhenTheModeIsSystem`
- [x] A seeded palette listed in `ThemeSettings.Palettes` colors a region that names it in `data-tb-palette`. `SeededPaletteTests.Region_ShouldTakeAListedPalettesColors_WhenItChoosesThePaletteByName`
- [x] `TbPaletteStyle` colors a region that names its palette, rendered on the server or in WebAssembly. `SeededPaletteTests.PaletteStyle_ShouldColorARegionThatNamesItsPalette_WhenItRendersInteractively`
- [x] A seeded palette set through `IThemeService` colors the page's buttons and their hover at once. `SeededPaletteTests.ThemeService_ShouldColorButtonsAndTheirHover_WhenASeededPaletteIsSetAtRuntime`
- [x] That palette comes back after a reload, before the page is interactive, and stays through an enhanced navigation. `SeededPaletteTests.ThemeHead_ShouldBringBackARuntimeSeededPalette_WhenThePageReloadsAndNavigates`
- [x] The server's CSS for a palette in `ThemeSettings.Palettes` wins over older CSS the browser remembered for it, through an enhanced navigation too, also under a strict Content Security Policy. `SeededPaletteTests.ThemeHead_ShouldKeepTheServersColorsForAListedPalette_WhenRememberedCssIsOlder`
- [x] A hovered choice looks different from the pressed one, and hover shows its name. `ToggleItemsTests.ThemePicker_ShouldShowAChoicesNameAndTellItFromThePressedOne_WhenHovered`
- [x] Without `Palettes` or `ShowDensity`, the picker is the modes' group alone, as before. `TbThemePickerTests.Render_ShouldOfferOnlyTheModesInOneGroup_WhenNoPalettesOrDensityAreAsked`
- [x] `Palettes` adds a Palette group after the modes, a button for each palette with its name and a swatch in its colors. `TbThemePickerTests.Palettes_ShouldOfferEachPaletteWithItsSwatchAfterTheModes_WhenGiven`, `ThemeTests.ThemePicker_ShouldShowAndRememberTheChosenPaletteAndDensity_WhenTheirItemsArePressed`
- [x] The page's palette is pressed once read, and a click sets the one chosen. `TbThemePickerTests.Palettes_ShouldPressTheShownPaletteThenSetTheOneChosen_WhenInteractive`
- [x] Past four palettes, a select with each palette's swatch takes the group's place, so the picker stays narrow. `TbThemePickerTests.Palettes_ShouldOfferASelectWithSwatches_WhenThereAreMoreThanFour`, `ThemeTests.ThemePicker_ShouldOfferManyPalettesInANarrowSelect_WhenGivenTwelve`
- [x] `ShowDensity` adds a Density group with Comfortable and Compact; the page's density is pressed once read, and a click sets the one chosen. `TbThemePickerTests.ShowDensity_ShouldPressTheShownDensityThenSetTheOneChosen_WhenInteractive`
- [x] A palette and density chosen in the picker color and size the page at once and come back after a reload, before the page is interactive. `ThemeTests.ThemePicker_ShouldShowAndRememberTheChosenPaletteAndDensity_WhenTheirItemsArePressed`

## Touch

- [x] A tap picks a choice through the same click a mouse sends, at a target of at least 26px. `TbToggleItem.razor`

## Focus

- [x] Nothing is pressed until the picker has read the page. `TbThemePickerTests.Render_ShouldPressNothing_WhenItHasNotReadThePageYet`
- [x] No palette or density is pressed until then either, and each group is busy. `TbThemePickerTests.Render_ShouldPressNoPaletteOrDensityAndBeBusy_WhenItIsStillReadingThePage`
- [x] Once read, the remembered mode is pressed. `TbThemePickerTests.Click_ShouldPressTheLoadedModeThenSetTheOnePressed_WhenInteractive`
- [x] Focus stays on the chosen item after a pick. `TbThemePicker.razor`
- [x] Keyboard focus shows a choice's name. `ToggleItemsTests.ThemePicker_ShouldShowTheNextChoicesName_WhenTheKeysMoveFocus`
- [x] `Labels` renames the choices. `TbThemePickerTests.Labels_ShouldNameTheButtons_WhenGiven`
- [x] `Labels` renames the palette and density groups and the densities, and `PaletteText` the palettes. `TbThemePickerTests.Labels_ShouldNameTheGroupsDensitiesAndPalettes_WhenGiven`
- [x] The modes' group is named "Theme" when it's the picker's only group, and "Color mode" when palettes or densities sit beside it; `AriaLabel` names it in either layout. `TbThemePickerTests.Render_ShouldOfferOnlyTheModesInOneGroup_WhenNoPalettesOrDensityAreAsked`, `TbThemePickerTests.Palettes_ShouldOfferEachPaletteWithItsSwatchAfterTheModes_WhenGiven`, `TbThemePickerTests.ShowDensity_ShouldPressTheShownDensityThenSetTheOneChosen_WhenInteractive`, `TbThemePickerTests.AriaLabel_ShouldNameTheModesGroupOverItsDefault_WhenGiven`
- [x] A swatch is hidden from screen readers; its palette's button or option is named by its text. `TbThemePickerTests.Palettes_ShouldOfferEachPaletteWithItsSwatchAfterTheModes_WhenGiven`
- [x] In forced colors, a swatch keeps its palette's colors. `trailblazor.css`
- [x] In forced colors, each choice keeps a border, and the chosen one takes the system's highlight, as a toggle group's pressed item does. `ForcedColorsTests.Example_ShouldDrawABorderAroundEachButtonAndSurface_WhenColorsAreForced`, `ToggleGroupTests.ToggleGroup_ShouldFillThePressedItemWithTheHighlight_WhenColorsAreForced`
- [x] With reduced motion, nothing on it moves: its transitions and animations take no time, apart from an animation that only fades. `ReducedMotionTests.Example_ShouldHaveNoMotion_WhenMotionIsReduced`, `AccessibilityStatusTests.Stylesheet_ShouldOverrideEveryOtherDuration_WhenMotionIsReduced`

## Not applicable

- Following a choice made in another tab: the other tab picks it up on its next page load.
