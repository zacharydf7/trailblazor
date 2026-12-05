namespace Trailblazor;

/// <summary>App-wide dialog settings, set in <c>AddTrailblazor(options => ...)</c>. A dialog's own
/// <see cref="DialogOptions"/> override them.</summary>
public sealed class DialogSettings
{
    /// <summary>Whether Escape cancels a dialog whose options don't say. Defaults to true.</summary>
    public bool DismissOnEscape { get; set; } = true;

    /// <summary>Whether a click outside a modal dialog cancels it when its options don't say. Defaults to true.
    /// </summary>
    public bool DismissOnBackdrop { get; set; } = true;

    /// <summary>Whether a dialog opened through <see cref="IDialogService"/> is canceled when the app goes to another
    /// page, when its options don't say. Defaults to true. See <see cref="DialogOptions.CloseOnNavigation"/>.
    /// </summary>
    public bool CloseOnNavigation { get; set; } = true;

    /// <summary>How wide a dialog grows when its options don't set a size. Defaults to <see cref="DialogSize.Medium"/>.
    /// </summary>
    public DialogSize Size { get; set; } = DialogSize.Medium;

    /// <summary>The widest a dialog grows, as a CSS length such as <c>40rem</c>, when its options set neither a size
    /// nor a width. See <see cref="DialogOptions.Width"/>.</summary>
    public string? Width { get; set; }

    /// <summary>How tall a dialog is, as a CSS length such as <c>30rem</c>, when its options set no height, size or
    /// width, so message boxes and drawers keep theirs. See <see cref="DialogOptions.Height"/>.</summary>
    public string? Height { get; set; }

    /// <summary>Whether a dialog whose options don't say shows a close button in its header. Defaults to true.
    /// Message boxes (<c>ConfirmAsync</c>, <c>AskAsync</c> and <c>AlertAsync</c>) have none unless their options
    /// ask for one.</summary>
    public bool CloseButton { get; set; } = true;

    /// <summary>Whether a dialog whose options don't say opens in the browser's top layer. Defaults to true; set it to
    /// false in an app whose dialogs host other libraries' popups. See <see cref="DialogOptions.TopLayer"/>.</summary>
    public bool TopLayer { get; set; } = true;

    /// <summary>CSS selectors for elements on the page's body that other libraries show popups in, such as a date
    /// picker's calendar created once as the page loads. A modal kept out of the top layer makes the rest of the page
    /// inert as it opens, apart from these and from popups added after it opens. Blazor's reconnect dialog and error
    /// bar are always left usable. An entry that isn't a valid selector stops such a dialog from opening, with an error
    /// quoting the selectors.</summary>
    public IList<string> OutsidePopups { get; } = [];
}
