namespace Trailblazor;

/// <summary>App-wide field settings, set in <c>AddTrailblazor(options => ...)</c>. A field's own parameters override
/// them.</summary>
public sealed class FieldSettings
{
    /// <summary>Whether fields show their validation status: a spinner and "Checking…" while a
    /// <c>ValidationAsync</c> check or, on .NET 11, an async data annotation runs, a check mark once it passes, and an
    /// icon beside each error. Defaults to false.</summary>
    public bool ShowValidationStatus { get; set; }

    /// <summary>When fields check their values: as the user changes them, or also as focus leaves a field not yet
    /// checked. A <see cref="TbForm"/>'s <see cref="TbForm.ValidateOn"/> overrides it. Defaults to
    /// <see cref="ValidateOn.Change"/>.</summary>
    public ValidateOn ValidateOn { get; set; }

    /// <summary>Whether a <see cref="TbTextField{TValue}"/> bound to a <c>string</c> gives <c>null</c> when the user
    /// deletes its text, in place of an empty string. A field's own
    /// <see cref="TbTextField{TValue}.ConvertEmptyStringToNull"/> overrides it, such as for a property that can't be
    /// <c>null</c>. The fields that <see cref="TbModelFields{TModel}"/>, <see cref="TbPropertyGrid{TModel}"/> and an
    /// editable <see cref="TbDataGrid{TItem}"/> draw don't follow it. Defaults to false.</summary>
    public bool ConvertEmptyStringToNull { get; set; }

    /// <summary>The icons for the validation status in place of the built-in ones.</summary>
    public FieldStatusIcons StatusIcons { get; set; } = new();
}
