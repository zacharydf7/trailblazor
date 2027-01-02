namespace Trailblazor;

/// <summary>App-wide toast settings, set in <c>AddTrailblazor(options => ...)</c>.</summary>
public sealed class ToastSettings
{
    /// <summary>Where toasts appear, unless a toast's <see cref="ToastOptions.Position"/> says otherwise. Defaults to
    /// <see cref="ToastPosition.TopEnd"/>.</summary>
    public ToastPosition Position { get; set; } = ToastPosition.TopEnd;

    /// <summary>Lists the newest toast first, at the top, in place of the oldest. F8 still reaches the newest one.
    /// </summary>
    public bool NewestFirst { get; set; }

    /// <summary>Draws toasts filled with their tone's color, in place of the raised surface with a colored edge,
    /// unless a toast's <see cref="ToastOptions.Filled"/> says otherwise.</summary>
    public bool Filled { get; set; }

    /// <summary>How many toasts show at once at each position, at least 1. Later ones wait until fewer than this show
    /// there. A <see cref="Tone.Danger"/> or <see cref="Tone.Warning"/> toast waits only while this many others of those
    /// two tones show, so a position can show more than this in all. Defaults to 3.</summary>
    public int MaxVisible
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            field = value;
        }
    } = 3;

    /// <summary>How long a toast stays when its options don't say, or null to keep it until it's dismissed. Errors
    /// stay until dismissed whatever this says. Defaults to 5 seconds.</summary>
    public TimeSpan? Duration { get; set; } = TimeSpan.FromSeconds(5);
}
