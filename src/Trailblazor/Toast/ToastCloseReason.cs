namespace Trailblazor;

/// <summary>Why a toast closed, as <see cref="ToastReference.Closed"/> reports it.</summary>
public enum ToastCloseReason
{
    /// <summary>Its time ran out.</summary>
    TimedOut,

    /// <summary>The user pressed its close button or swiped it away.</summary>
    CloseButton,

    /// <summary>The user pressed one of its action buttons, such as "Undo". With two, the pressed one's own callback
    /// runs, which says which it was.</summary>
    Action,

    /// <summary>The app closed it, with <see cref="ToastReference.Dismiss"/> or <see cref="IToastService.DismissAll"/>.
    /// </summary>
    App,
}
