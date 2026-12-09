namespace Trailblazor;

/// <summary>When a field checks its value, other than when its form validates. Set it on a <see cref="TbForm"/>, or for
/// the whole app in <see cref="FieldSettings"/>.</summary>
public enum ValidateOn
{
    /// <summary>When the user changes the value.</summary>
    Change,

    /// <summary>When the user changes the value, and when focus leaves a field that hasn't been checked yet, so a user
    /// who tabs past a required field learns it can't stay empty.</summary>
    Blur,
}
