namespace Trailblazor;

/// <summary>What a <see cref="PropertyGridField.EditorTemplate"/> needs to draw a property's editor as the
/// <see cref="TbPropertyGrid{TModel}"/> draws its own.</summary>
public sealed class PropertyEditorContext
{
    private readonly Func<object?, Task> _set;

    internal PropertyEditorContext(string name, object? value, string label, string? description, bool readOnly,
        string? error, Func<object?, Task> set) => (Name, Value, Label, Description, ReadOnly, Error, _set) =
            (name, value, label, description, readOnly, error, set);

    /// <summary>The property's <see cref="PropertyGridField.Name"/>.</summary>
    public string Name { get; }

    /// <summary>The property's value, as <see cref="PropertyGridField.Get"/> read it for this render; the value the
    /// grid refused while there is an <see cref="Error"/>; or, on .NET 11, the new value while an
    /// <c>AsyncValidationAttribute</c> checks it.</summary>
    public object? Value { get; }

    /// <summary>The editor's label: the field's <see cref="PropertyGridField.Label"/>, or its name split into
    /// words.</summary>
    public string Label { get; }

    /// <summary>The text to show under the editor, if any.</summary>
    public string? Description { get; }

    /// <summary>Whether the editor must not change the value: the grid is read-only or the field has no
    /// <see cref="PropertyGridField.Set"/>.</summary>
    public bool ReadOnly { get; }

    /// <summary>Why the grid refused the last value given to <see cref="SetAsync"/>, to show with the editor. Null when
    /// nothing was refused.</summary>
    public string? Error { get; }

    /// <summary>Checks <paramref name="value"/>, which must suit the property's type, sets the property to it and
    /// raises <see cref="TbPropertyGrid{TModel}.OnChange"/>, as a change in a built-in editor does. A value that fails
    /// the check isn't set, and <see cref="Error"/> says why. Does nothing while <see cref="ReadOnly"/> is
    /// true.</summary>
    public Task SetAsync(object? value) => _set(value);
}
