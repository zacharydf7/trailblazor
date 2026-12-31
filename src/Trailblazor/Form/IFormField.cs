using Microsoft.AspNetCore.Components.Forms;

namespace Trailblazor;

// What a TbForm asks of the fields inside it, whatever their value type.
internal interface IFormField
{
    // The property whose messages the field shows: the one it's bound to, its ReportsFor, or else its own Value.
    FieldIdentifier? Field { get; }

    // Whether the field would fail validation now, without showing any message.
    bool HasProblems();

    // The messages the field shows under it now.
    IReadOnlyList<string> ShownErrors();

    // Reads out the messages the field shows now that it didn't before, as its own edits do.
    void AnnounceNewErrors(List<string> before);

    // The id of the element a link to the field points at: its control, or the element holding its controls.
    string ControlId { get; }

    // Moves focus to the field, as a link in a validation summary does.
    ValueTask FocusAsync(bool preventScroll = false);

    // Whether the value differs from the one a reset goes back to, or the field holds text it can't read.
    bool IsDirty();

    // Whether the field holds text it couldn't read, which leaves its last value in place.
    bool HasParseError { get; }

    // Makes the current value the one a reset goes back to.
    void MarkAsSaved();

    // The field's checks still running, if any: its ValidationAsync, and its property's async annotations.
    Task CheckingAsync();

    // Whether one of those checks hasn't passed the value the field holds now, such as when it threw.
    bool AwaitsCheck();

    // Whether one of those checks is running for the value the field holds and hasn't answered.
    bool IsChecking();

    // Whether the field's property has an annotation that can take time, which only .NET 11 has.
    bool HasAsyncAnnotation { get; }

    // Drops the answer of an async annotation that is checking the field's property.
    void CancelAnnotations();

    // Forgets that the field's ValidationAsync passed a value, so the next validation runs it again.
    void ForgetPass();

    // Messages in the edit context that the field hides while it shows only its required message.
    IEnumerable<string> HiddenMessages();

    void HideMessages();

    // Checks the value and shows what it found, as a form's submit does, such as before an in-place editor saves.
    void ShowMessages();

    // Edit-context messages the field rewords, such as a model's default [Required] message.
    IEnumerable<(string From, string To)> RenamedMessages();

    // Goes back to the value the parent last gave it, showing no message, for a form reset.
    Task ResetAsync();

    // Counts the field in trailblazor.field.invalid when it has an error, after its form failed to submit.
    void CountIfInvalid();

    // Ends the user's edit as the form submits, so a value the app gives after it is the app's own, not its answer.
    void EndEdit();

    // Applies the form's new Disabled, ReadOnly or ValidateOn.
    Task FollowFormAsync();

    // The field as smart paste describes it to the app's model, or null for one it can't fill.
    SmartPasteField? DescribeForPaste();

    // Sets the value from text the model read out of pasted text; false when the text isn't a value the field takes,
    // or names none of the options the field offered.
    Task<bool> PasteAsync(string text);
}
