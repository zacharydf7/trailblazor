namespace Trailblazor;

/// <summary>Where the labels of the fields in a <see cref="TbFieldRow"/> or <see cref="TbModelFields{TModel}"/> sit.
/// </summary>
public enum FieldLabelPosition
{
    /// <summary>Above each field's box, where most forms put labels.</summary>
    Top,

    /// <summary>Beside each field's box, at the start of the line, as in dense property forms. Start follows the
    /// reading direction.</summary>
    Start,
}
