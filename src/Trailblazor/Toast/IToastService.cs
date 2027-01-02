namespace Trailblazor;

/// <summary>Shows toasts: short messages that appear for a while without taking focus. Register it with
/// <c>AddTrailblazor()</c> and put one <see cref="TbRoot"/> in the layout. F8 moves focus to the newest toast, and
/// Escape there moves it back.</summary>
public interface IToastService
{
    /// <summary>The toasts not yet closed, oldest first, including those waiting for room.</summary>
    IReadOnlyList<ToastReference> Toasts { get; }

    /// <summary>Keeps every toast open until it's dismissed, whatever its <see cref="ToastOptions.Duration"/>, for a
    /// user who needs more time to read. Set it from a switch in the app's settings (WCAG 2.2.1). It applies to toasts
    /// already open too, and turning it off gives each its full time again. It lasts for one interactive session, as
    /// this service does, so save the choice and set it again in the next. Off by default.</summary>
    bool StayOpen { get; set; }

    /// <summary>Raised when a toast opens, changes or closes, its action finishes, or <see cref="StayOpen"/> changes.
    /// Handle it to show a count of the open toasts on a bell, for example. It can be raised off the renderer's
    /// thread, so render from it with <c>InvokeAsync(StateHasChanged)</c>.</summary>
    event Action? Changed;

    /// <summary>Shows a toast and announces it to screen readers.</summary>
    /// <returns>The toast, to update or dismiss it later.</returns>
    ToastReference Show(string message, Tone tone = Tone.Neutral, ToastOptions? options = null);

    /// <summary>Closes every toast, the waiting ones too, as <see cref="ToastCloseReason.App"/>.</summary>
    void DismissAll();
}
