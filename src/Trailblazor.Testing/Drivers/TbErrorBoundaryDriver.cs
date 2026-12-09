using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbErrorBoundary</c>'s message, shown in place of its content once it has caught an error.</summary>
public sealed class TbErrorBoundaryDriver
{
    private readonly Func<IElement> _find;

    internal TbErrorBoundaryDriver(Func<IElement> find) => _find = find;

    /// <summary>The message's alert.</summary>
    public IElement Element => _find();

    /// <summary>The message it shows, such as "Something went wrong.", with runs of whitespace collapsed.</summary>
    public string Message => Notices.Message(_find());

    /// <summary>Presses Retry, which shows the content again, or the message again if the content throws again. Throws
    /// when the message has no Retry button: with <c>ShowRetry</c> off, or on a static page.</summary>
    public async Task RetryAsync()
    {
        var retry = _find().QuerySelector("[data-part=retry]")
            ?? throw new InvalidOperationException("The error boundary's message has no Retry button.");
        await retry.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}
