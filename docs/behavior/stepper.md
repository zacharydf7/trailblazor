# Stepper

Pattern: none in WAI-ARIA; a list of steps, with `aria-current="step"` on the current one

Familiar apps: the checkout steps of a shop, and the setup of a new phone

## Keyboard

- [x] Tab moves between the steps people can go to, and skips the ones they can't, which aren't buttons. `StepperTests.Stepper_ShouldSkipTheStepsAheadWithTab_WhenItIsLinear`
- [x] Enter or Space on a finished step goes back to it, and focus stays on it. `StepperTests.Stepper_ShouldGoBackToAFinishedStepAndKeepFocusOnIt_WhenEnterIsPressed`
- [x] With `ShowNavigation`, Enter in a single-line field of a step's `TbForm` does what Next or Finish does, including its check of the form, so people needn't Tab to the button. `StepperTests.Wizard_ShouldFinish_WhenOnlyTheKeyboardIsUsed`, `TbStepperTests.Enter_ShouldDoWhatNextAndFinishDo_WhenAStepHasAForm`
- [x] A form with a submit button inside it keeps Enter for it. Enter is also left to a form in a stepper without `ShowNavigation`, or in a dialog, drawer or popover declared in a step. `TbStepperTests.Enter_ShouldPressTheFormsOwnButton_WhenItHasOne`, `TbStepperTests.Enter_ShouldBeLeftToTheForm_WhenItIsntPartOfAStepWithButtons`
- [x] In a `ReadOnly` stepper, Tab skips every step, since none is a button, and the Playwright helper reads the current step but refuses a move. `StepperTests.Helper_ShouldReadTheCurrentStepButRefuseAMove_WhenTheStepperIsReadOnly`

## Pointer

- [x] Clicking a completed step goes to it; in a linear stepper, steps ahead can't be chosen. `TbStepperTests.StepButton_ShouldMoveToACompletedStep_WhenPressed`
- [x] With `Linear="false"`, any step can be chosen. `TbStepperTests.Render_ShouldLetPeopleGoToAnyStep_WhenNotLinear`
- [x] A disabled step can't be chosen. `TbStepperTests.Render_ShouldKeepPeopleFromAStep_WhenItIsDisabled`
- [x] In a `ReadOnly` stepper, linear or not, no step is a button, the current step keeps `aria-current`, completed steps keep their check, the current step's content shows, and the app can still change the current step by setting `ActiveKey`. `TbStepperTests.ReadOnly_ShouldShowEveryStepAsAStatusAndKeepTheCurrentMark_WhenSet`
- [x] A `ReadOnly` stepper with `ShowNavigation` has no Back, Next or Finish buttons, in either layout, and the test helpers throw for a move. `TbStepperTests.ReadOnly_ShouldLeaveOutTheButtonsButKeepTheContent_WhenShowNavigationIsSet`
- [x] The steps are numbered in the order they appear, even when the app adds one later. `trailblazor.css`
- [x] A vertical stepper shows the current step's content under it, and only that step's; a horizontal one shows it under the row of steps. `TbStepperTests.Render_ShouldShowOnlyTheCurrentStepsContent_WhenGivenALayout`
- [x] On a phone, or wherever a horizontal stepper's steps get narrow, each title goes under its number, so it can use the step's whole width. `StepperTests.Stepper_ShouldPutEachTitleUnderItsNumber_WhenTheScreenIsAPhone`, `StepperTests.Stepper_ShouldPutEachTitleUnderItsNumber_WhenSixStepsShareAMidWidth`
- [x] Each step's number lines up with its title's first line, and the line to the next step runs through the number, so a step with a longer note doesn't sit lower than the rest. `StepperTests.Stepper_ShouldLineUpEveryNumberWithItsTitle_WhenOneStepsNoteWraps`
- [x] A vertical stepper squeezed beside other content in a row breaks its titles only between words. `StepperTests.Stepper_ShouldBreakTitlesOnlyBetweenWords_WhenVerticalInARow`
- [x] Without an `ActiveKey`, the stepper starts on the first step that isn't disabled, once there is one, and keeps the step itself. When the app removes the current step, the next one that isn't disabled becomes current, or else the one before. A step that comes in its place in the same render is current, and one that comes back after all were gone is current again. `TbStepperTests.Step_ShouldGiveItsPlaceToTheOneAfterItOrBefore_WhenTheAppRemovesTheCurrentOne`, `TbStepperTests.Step_ShouldBeCurrent_WhenItComesInTheCurrentOnesPlace`, `TbStepperTests.Step_ShouldBeCurrentAgain_WhenAllTheStepsGoAndComeBack`, `TbStepperTests.Render_ShouldStartOnTheFirstStepThatIsntDisabled_WhenNoActiveKeyIsGiven`, `TbStepperTests.Render_ShouldStartOnceItCan_WhenEveryStepWasDisabledOrTheStepperWasReadOnly`
- [x] With `ActiveKey` bound to null, or in a `ReadOnly` stepper without one, no step is current. `TbStepperTests.Render_ShouldHaveNoCurrentStep_WhenActiveKeyIsNullOrTheStepperIsReadOnly`
- [x] A step's `Icon` takes its number's place until the step is completed or has an error. `TbStepperTests.Render_ShouldShowTheIconUntilTheStepIsDoneOrHasAnError_WhenAStepHasOne`
- [x] Clicking the current step does nothing. `TbStepperTests.StepButton_ShouldDoNothing_WhenItIsTheCurrentStep`
- [x] With `ShowNavigation`, Back, Next and Finish move through the steps, a step left with Next counts as completed, and Finish raises `OnFinish` and shows `CompletedContent` in place of the content and buttons. `TbStepperTests.Navigation_ShouldMoveThroughTheStepsAndShowTheCompletedContent_WhenItsButtonsArePressed`
- [x] A vertical stepper puts the buttons in the current step's content. `TbStepperTests.Navigation_ShouldSitInTheCurrentStepsContent_WhenTheStepperIsVertical`
- [x] Without `CompletedContent`, Finish raises `OnFinish` and leaves the stepper as it is. `TbStepperTests.Finish_ShouldKeepTheStepsAndButtons_WhenThereIsNoCompletedContent`
- [x] `CanChange` returning false keeps the step for Next, Back, Finish and a click on a step. `TbStepperTests.CanChange_ShouldKeepTheStep_WhenItRefusesAMove`
- [x] A click on a step while `CanChange` is asked about Next is ignored. `TbStepperTests.CanChange_ShouldIgnoreAStepClick_WhenItIsStillAskedAboutNext`
- [x] With `KeepAlive`, a step's content stays rendered, but hidden, once it has been shown, in either layout, so an unbound field keeps its text through Next and Back, and a file chosen in one step can be read from another. It stays through Finish, and goes when the stepper starts over after its `CompletedContent`. `TbStepperTests.KeepAlive_ShouldKeepWhatWasTypedUnbound_WhenPeopleLeaveAStepAndComeBack`, `TbStepperTests.KeepAlive_ShouldKeepTheContentUntilTheStepperStartsOver_WhenPeopleFinish`, `TbStepperTests.KeepAlive_ShouldKeepTheContentAfterFinish_WhenThereIsNoCompletedContent`, `StepperTests.KeepAlive_ShouldLeaveAChosenFileReadable_WhenItsStepIsLeft`
- [x] A step the app later adds between others takes its place in the order Back and Next follow. `TbStepperTests.Next_ShouldGoToAStepInsertedLater_WhenThePageSaysWhereItSits`, `StepperTests.Wizard_ShouldGoToAStepTheAppAddedInTheMiddle_WhenNextIsPressed`
- [x] A step inside a component of the app's own takes its place too, and the stepper starts at it when it's the first. `TbStepperTests.Render_ShouldStartInMarkupOrder_WhenTheFirstStepIsInAnotherComponent`, `TbStepperTests.Render_ShouldMoveTheStartWithoutSayingSo_WhenThePageAnswersLate`
- [x] Back and Next skip a step the app disables, and the panel shows a step's new content. `TbStepperTests.Navigation_ShouldFollowTheSteps_WhenTheAppDisablesTheLastOne`, `TbStepperTests.Panel_ShouldShowTheStepsNewContent_WhenTheStepRendersAgainOnItsOwn`
- [x] Without a current step, there are no buttons and no panel. `TbStepperTests.Navigation_ShouldBeLeftOut_WhenNoStepIsCurrent`
- [x] After Finish with `CompletedContent`, the steps can't be chosen; when the app changes `ActiveKey`, the stepper starts over. `TbStepperTests.Navigation_ShouldMoveThroughTheStepsAndShowTheCompletedContent_WhenItsButtonsArePressed`, `TbStepperTests.ActiveKey_ShouldStartTheStepperOver_WhenTheAppSetsItAfterFinish`
- [x] `CanChange` isn't asked when the app sets `ActiveKey`. `TbStepperTests.CanChange_ShouldNotBeAsked_WhenTheAppSetsActiveKey`
- [x] With a bound `ActiveKey`, Back after a Finish without `CompletedContent` keeps the steps left with Next completed. `TbStepperTests.Back_ShouldKeepTheStepsLeftWithNext_WhenPressedAfterFinishWithABoundActiveKey`
- [x] A step header's hover fill fades in over the fast motion token, and changes at once with reduced motion; its press fill does the same. `MotionTests.ItemFill_ShouldFadeIn_WhenHovered`, `ReducedMotionTests.Example_ShouldHaveNoMotion_WhenMotionIsReduced`, `trailblazor.css`

## Touch

- [x] Tapping does what clicking does, and nothing depends on hover. `TbStep.razor`

## Focus

- [x] Screen readers hear a list named "Progress" whose current step has `aria-current="step"`, and "Completed" after a finished step's title. `TbStepperTests.Render_ShouldListTheStepsAndMarkTheCurrentOne_WhenGivenSteps`
- [x] A step's button is named by every word it shows, then "Completed" for a finished step, so a name spoken to voice control matches what is on screen. `TbStepperTests.StepButton_ShouldEndItsTextWithItsState_WhenItIsCompleted`
- [x] When the step changes, screen readers hear "Current step: Gear". `TbStepperTests.ActiveKey_ShouldAnnounceTheNewStep_WhenItChangesAfterTheFirstRender`
- [x] Back and Next move focus to the new step's button. `TbStepperTests.Navigation_ShouldFocusTheNewStepAndAnnounceIt_WhenNextOrBackIsPressed`, `StepperTests.Wizard_ShouldMoveFocusToTheNewStepThenTheCompletedContent_WhenTheButtonsArePressed`
- [x] Next or Finish on a step whose form is invalid stays, shows the form's messages and focuses the first error. `TbStepperTests.Next_ShouldStayAndFocusTheFirstError_WhenTheStepsFormIsInvalid`, `StepperTests.Wizard_ShouldFocusTheFirstError_WhenNextIsPressedOnAnEmptyStep`
- [x] Finish moves focus to `CompletedContent`. `StepperTests.Wizard_ShouldMoveFocusToTheNewStepThenTheCompletedContent_WhenTheButtonsArePressed`
- [x] `Labels` words the Back, Next and Finish buttons. `TbStepperTests.Labels_ShouldWordTheNavigation_WhenGiven`
- [x] `Labels` replaces the "Optional" note, the "Completed" word and the "Current step" announcement. `TbStepperTests.Labels_ShouldWordTheOptionalCompletedAndCurrentStep_WhenGiven`
- [x] A step with an error shows its message, and a warning in place of its number or check. `TbStepperTests.Render_ShouldShowTheErrorInPlaceOfTheCheck_WhenAStepHasOne`
- [x] An `Error` that appears or changes is read out after the step's title (WCAG 4.1.3). `TbStepperTests.Error_ShouldBeReadOutWithTheStepsTitle_WhenItAppears`, `TbTabsTests.Error_ShouldBeReadOutWithTheTabsText_WhenItAppearsOrChanges`
- [x] In forced-colors mode, the current step's number takes the system's highlight, and the lines between steps stay drawn. `StepperTests.Stepper_ShouldHighlightTheCurrentStepAndKeepTheLines_WhenColorsAreForced`

## Not applicable

- Arrow keys between the steps: the steps aren't tabs, and Tab reaches every step people can go to.
