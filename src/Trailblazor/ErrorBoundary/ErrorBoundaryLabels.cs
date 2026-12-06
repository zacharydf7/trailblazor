namespace Trailblazor;

/// <summary>The words a <see cref="TbErrorBoundary"/> shows. Each one left null uses the app's text for its
/// <see cref="TbStrings"/> key.</summary>
public sealed record ErrorBoundaryLabels
{
    /// <summary>Shown in place of the content once an error is caught, such as "The trail report couldn't be shown.".
    /// Leave it null for the app's text for <see cref="TbStrings.ErrorBoundaryMessage"/>.</summary>
    public string? Message { get; init; }

    /// <summary>The button that shows the content again. Leave it null for the app's text for
    /// <see cref="TbStrings.ErrorBoundaryRetry"/>.</summary>
    public string? Retry { get; init; }
}
