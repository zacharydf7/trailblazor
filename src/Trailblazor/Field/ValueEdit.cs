namespace Trailblazor;

// How a field's value changed, which decides whether it counts as the user's change in trailblazor.control.used.
internal enum ValueEdit
{
    // The user committed it, such as by picking a date or leaving a text box.
    Committed,

    // The user is still editing, such as typing in a field that updates as they type; the commit counts it.
    Ongoing,

    // The field counts it under an action of its own, such as a tag input's add, or code set it.
    Uncounted,
}
