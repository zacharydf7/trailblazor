namespace Trailblazor;

/// <summary>The words of the confirm dialog a <see cref="TbLeaveGuard"/>, or a <see cref="TbForm"/> with
/// <see cref="TbForm.ConfirmLeave"/>, shows before the user leaves. Each one left null uses the app's text.</summary>
public sealed record LeaveGuardLabels
{
    /// <summary>The dialog's title. Leave it null for the app's text for <see cref="TbStrings.LeaveGuardTitle"/>.
    /// </summary>
    public string? Title { get; init; }

    /// <summary>The dialog's message. Leave it null for the app's text for <see cref="TbStrings.LeaveGuardMessage"/>.
    /// </summary>
    public string? Message { get; init; }

    /// <summary>The button that leaves. Leave it null for the app's text for <see cref="TbStrings.LeaveGuardLeave"/>.
    /// </summary>
    public string? Leave { get; init; }

    /// <summary>The button that stays on the page. Leave it null for the app's text for
    /// <see cref="TbStrings.LeaveGuardStay"/>.</summary>
    public string? Stay { get; init; }
}
