using Microsoft.AspNetCore.Components.Forms;

namespace Trailblazor;

internal static class EditContextExtensions
{
    // A change notice has the model's validators check just this field. Nothing changed, so it isn't left as modified.
    public static void ValidateField(this EditContext context, FieldIdentifier field)
    {
        var modified = context.IsModified(field);
        context.NotifyFieldChanged(field);
        if (!modified)
        {
            context.MarkAsUnmodified(field);
        }
    }
}
