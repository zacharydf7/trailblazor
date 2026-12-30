# Copy button

Pattern: [Button](https://www.w3.org/WAI/ARIA/apg/patterns/button/), with the result announced

Familiar apps: the copy button beside a command in a package registry, a code host's copy-link button

## Keyboard

- [x] Enter and Space press it, as any button; focus stays on it while it shows how the copy went. `TbButtonBase.razor`

## Pointer

- [x] A press copies `Text`, shows a check and "Copied" for two seconds, then offers to copy again; a second press within them shows its own result for the whole moment. `TbCopyButtonTests.TbCopyButton_ShouldCopyTheTextAndSayItCopied_WhenPressed`, `TbCopyButtonTests.TbCopyButton_ShouldOfferToCopyAgain_WhenTheMomentPasses`, `TbCopyButtonTests.TbCopyButton_ShouldShowTheResultForTheWholeMoment_WhenPressedAgainBeforeItResets`, `CopyButtonScenarioTests.InstallCommand_ShouldReachTheClipboard_WhenCopied`
- [x] A refused copy shows an error mark and "Couldn't copy" (the mark alone with `IconOnly`), in the danger color, so it isn't shown by color alone. `TbCopyButtonTests.TbCopyButton_ShouldSayItCouldntCopy_WhenTheBrowserRefuses`, `TbCopyButtonTests.IconOnly_ShouldShowAnotherIcon_WhenTheBrowserRefuses`
- [x] In Playwright, `UseFakeBrowserAsync` stands in for the clipboard in every browser, so a press copies with no clipboard permission and `page.Tb().Browser.CopiedAsync()` lists the text; on a page without the fake, the read throws and says what to call. It works on the package's minimum Playwright version. `CopyButtonScenarioTests.InstallCommand_ShouldReachTheClipboard_WhenCopied`, `FakeBrowserTests.Browser_ShouldThrow_WhenThePageHasNoFakeBrowser`, `HelperFloorTests.FakeBrowser_ShouldRecordTheCopy_WhenCopied`
- [x] Both testing kits' `CopyAsync` return the text copied, or null when nothing was copied: the browser refused, the app has its own `IBrowserService` in bUnit, or the page has no fake browser in Playwright. `TbCopyButtonTests.CopyAsync_ShouldReturnTheCopiedText_WhenTheCopyWorks`, `TbCopyButtonTests.CopyAsync_ShouldReturnNull_WhenTheBrowserRefuses`, `TbCopyButtonTests.CopyAsync_ShouldReturnNull_WhenTheAppHasItsOwnBrowserService`, `FakeBrowserTests.CopyAsync_ShouldReturnNull_WhenThePageHasNoFakeBrowser`, `CopyButtonScenarioTests.InstallCommand_ShouldReachTheClipboard_WhenCopied`

## Touch

Nothing of its own: a tap presses it, as any button.

## Focus

- [x] With `IconOnly`, its words name it and show in its tooltip. `TbCopyButtonTests.IconOnly_ShouldNameTheIconByItsWords_WhenSet`, `TbIconButton.razor`
- [x] `Copyable` on a text field adds one at the field's end, heard with the field's visible label. `TbCopyButtonTests.Copyable_ShouldCopyTheFieldsText_WhenTheTextFieldsButtonIsPressed`

## Announcements

- [x] A copy says "Copied", and a refused one "Couldn't copy", politely. `TbCopyButtonTests.TbCopyButton_ShouldCopyTheTextAndSayItCopied_WhenPressed`, `TbCopyButtonTests.TbCopyButton_ShouldSayItCouldntCopy_WhenTheBrowserRefuses`

## Rendering

- [x] In a button group, it takes the group's variant and size unless it's given its own. `TbCopyButtonTests.Render_ShouldTakeTheGroupsLook_WhenInAButtonGroupAndGivenNoneOfItsOwn`
- [x] Before the page is interactive it's turned off, since copying runs in the browser. `TbCopyButtonTests.Render_ShouldBeOff_WhenThePageIsStatic`
- [x] With a `TelemetryName` it counts copies, never what was copied. `TbCopyButtonTests.Telemetry_ShouldCountCopies_WhenNamed`
- [x] A copy the browser refuses counts as a failure with the action `copy`, not as a use. `TbCopyButtonTests.Telemetry_ShouldCountAFailureAndNoUse_WhenTheBrowserRefusesTheCopy`
- [x] A button that goes away while it copies says nothing and leaves nothing running. `TbCopyButtonTests.CopyAsync_ShouldLeaveNothingRunning_WhenTheButtonGoesAwayMidCopy`
- [x] In forced colors, the button keeps a border. `ForcedColorsTests.Example_ShouldDrawABorderAroundEachButtonAndSurface_WhenColorsAreForced`
- [x] With reduced motion, nothing on it moves: its transitions and animations take no time, apart from an animation that only fades. `ReducedMotionTests.Example_ShouldHaveNoMotion_WhenMotionIsReduced`, `AccessibilityStatusTests.Stylesheet_ShouldOverrideEveryOtherDuration_WhenMotionIsReduced`
