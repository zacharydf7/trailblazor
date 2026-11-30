namespace Trailblazor;

// The fields in an in-place editor's template, which add themselves as they do to a TbForm, so a save can check them.
internal sealed class InPlaceEditorFields
{
    private readonly List<IFormField> _fields = [];

    public IReadOnlyList<IFormField> All => _fields;

    // Whether the fields are read only, as while the app saves the draft.
    public bool ReadOnly { get; private set; }

    public async Task SetReadOnlyAsync(bool readOnly)
    {
        ReadOnly = readOnly;
        foreach (var field in _fields.ToList())
        {
            await field.FollowFormAsync();
        }
    }

    public void Add(IFormField field) => _fields.Add(field);

    public void Remove(IFormField field) => _fields.Remove(field);
}
