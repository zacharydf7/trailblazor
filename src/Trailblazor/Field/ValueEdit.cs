namespace Trailblazor;

/// <summary>How a field's value changed, which decides whether it counts as the user's change in
/// <c>trailblazor.control.used</c>.</summary>
public enum ValueEdit
{
    /// <summary>The user finished the change, such as by picking a date or leaving a text box. It counts once, unless
    /// the value is the one the user started from.</summary>
    Committed,

    /// <summary>The user is still making the change, such as typing in a field that updates as they type or dragging a
    /// slider's thumb. Nothing counts until <see cref="TbFieldBase{TValue}.CommitEdit"/> or a
    /// <see cref="Committed"/> change ends the edit, which counts it once.</summary>
    Ongoing,

    /// <summary>The change isn't counted, such as one the field's own code makes, or one the field counts under an
    /// action of its own, as a tag input does with <c>add</c>.</summary>
    Uncounted,
}
