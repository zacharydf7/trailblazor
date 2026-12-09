namespace Trailblazor;

// Whether a form is handling a submit, for its submit buttons: all but No ignore clicks, and only Busy shows a spinner.
internal enum FormSubmitting
{
    No,
    Busy,
    BehindDialog,
}
