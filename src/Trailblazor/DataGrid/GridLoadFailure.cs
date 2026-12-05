namespace Trailblazor;

/// <summary>A failed load of a <see cref="TbDataGrid{TItem}"/>'s rows, given to its
/// <see cref="TbDataGrid{TItem}.FailedContent"/>.</summary>
/// <param name="Exception">What the <see cref="TbDataGrid{TItem}.DataProvider"/> threw.</param>
/// <param name="RetryAsync">Loads the rows again, as the built-in Retry button does; the loading row takes the
/// failure's place meanwhile.</param>
public sealed record GridLoadFailure(Exception Exception, Func<Task> RetryAsync);
