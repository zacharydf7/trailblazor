namespace Trailblazor;

/// <summary>A result page a <see cref="TbEmptyState"/> can stand for, with its own icon and title, and a tone for all
/// but <see cref="NotFound"/>.</summary>
public enum EmptyStateStatus
{
    /// <summary>Something the user did worked, such as a form that was sent.</summary>
    Success,

    /// <summary>The user isn't allowed to see the page, as with an HTTP 403.</summary>
    Forbidden,

    /// <summary>The page or item doesn't exist, as with an HTTP 404.</summary>
    NotFound,

    /// <summary>Something went wrong on the app's side, as with an HTTP 500.</summary>
    Error,
}
