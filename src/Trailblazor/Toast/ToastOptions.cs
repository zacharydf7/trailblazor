using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>How one toast behaves. Each call passes its own.</summary>
public sealed record ToastOptions
{
    /// <summary>How long the toast stays. Defaults to the app-wide duration, or until dismissed for an error or a
    /// toast with an action button. <see cref="IToastService.StayOpen"/> overrides it.</summary>
    public TimeSpan? Duration { get; init; }

    /// <summary>Keeps the toast until it's dismissed or updated, for messages such as "Uploading…".</summary>
    public bool StayOpen { get; init; }

    /// <summary>Identifies the message. Showing a toast with the key of one that's still open updates that
    /// toast instead of adding another.</summary>
    public string? Key { get; init; }

    /// <summary>A button on the toast, such as "Undo". The toast then stays until dismissed unless given a
    /// <see cref="Duration"/>, and screen readers hear that F8 reaches the button.</summary>
    public ToastAction? Action { get; init; }

    /// <summary>A second button after the <see cref="Action"/>, such as "View" after "Undo". With both, the buttons sit
    /// under the message. <see cref="ClickRunsAction"/> never runs this one.</summary>
    public ToastAction? SecondaryAction { get; init; }

    // The buttons the toast has, in order.
    internal ToastAction[] Actions => [.. new[] { Action, SecondaryAction }.OfType<ToastAction>()];

    /// <summary>A click on the toast's title or message runs its <see cref="Action"/> too, as a "New message" toast
    /// often opens the message. The action's button is still how keyboard and screen reader users get there, so
    /// without an action this does nothing. The text can't then be selected. Leave it off for content with links or
    /// buttons of its own.</summary>
    public bool ClickRunsAction { get; init; }

    /// <summary>Draws the toast filled with its tone's color, in place of the raised surface with a colored edge. Left
    /// null, it follows <see cref="ToastSettings.Filled"/>.</summary>
    public bool? Filled { get; init; }

    /// <summary>Where the toast appears, such as an upload's progress at the bottom while other toasts stay at the top.
    /// Left null, it follows <see cref="ToastSettings.Position"/>. Each position shows up to
    /// <see cref="ToastSettings.MaxVisible"/> toasts of its own.</summary>
    public ToastPosition? Position { get; init; }

    /// <summary>A heading above the message, such as "Upload failed". It is read out with the message.</summary>
    public string? Title { get; init; }

    /// <summary>The icon before the text. Defaults to the tone's: a check for success, a triangle for warning, a
    /// circled cross for danger and a circled "i" for info; primary and neutral have none.</summary>
    public Icon? Icon { get; init; }

    /// <summary>Shows the icon. On by default; false shows none, not even the tone's.</summary>
    public bool ShowIcon { get; init; } = true;

    /// <summary>What the toast shows in place of its message, such as a link or a component. The message is still
    /// what screen readers hear, so keep it saying the same thing.</summary>
    public RenderFragment? Content { get; init; }

    /// <summary>A label the toast's use is counted under, such as <c>"trail-saved"</c>, through the
    /// <c>Trailblazor</c> meter: shown each time it appears, and counted in <c>trailblazor.toast.closed</c> with how it
    /// closed: <c>action_taken</c>, <c>closed_by_button</c>, <c>timed_out</c> or <c>closed_by_app</c>. Its message is
    /// never recorded. It names the toast, never the user.</summary>
    public string? TelemetryName { get; init; }
}
