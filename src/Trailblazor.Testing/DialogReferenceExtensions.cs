namespace Trailblazor.Testing;

/// <summary>Reads the message of a confirm, question or alert that <see cref="FakeDialogService"/> recorded.</summary>
public static class DialogReferenceExtensions
{
    extension(DialogReference dialog)
    {
        /// <summary>The message of a confirm, question or alert, or null when it was given as content, which a rendered
        /// <see cref="TbRoot"/> shows in <c>[data-part=message]</c>, and for any other dialog.</summary>
        public string? Message => dialog.ContentType == typeof(ConfirmDialog)
            ? dialog.Parameters.GetValueOrDefault(nameof(ConfirmDialog.Message)) as string : null;
    }
}
