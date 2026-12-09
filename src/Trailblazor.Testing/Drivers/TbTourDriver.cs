using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>The <c>TbTour</c> on the page.</summary>
public sealed class TbTourDriver
{
    private readonly Func<IReadOnlyList<IElement>> _find;

    internal TbTourDriver(Func<IReadOnlyList<IElement>> find) => _find = find;

    /// <summary>The tour, while it shows.</summary>
    public IElement Element => Tour();

    /// <summary>Whether the tour shows.</summary>
    public bool IsOpen => _find().Count > 0;

    /// <summary>The shown step's position, from 0.</summary>
    public int ActiveIndex => int.Parse(Tour().GetAttribute("data-step")!, CultureInfo.InvariantCulture);

    /// <summary>The shown step's title.</summary>
    public string Title => Tour().QuerySelector("[data-part=title]")!.TextContent.Trim();

    /// <summary>Goes to the next step, as pressing Next does, or ends the tour as completed on the last step, as
    /// pressing Done does.</summary>
    public Task NextAsync() => PressAsync("next");

    /// <summary>Goes back a step, as pressing Back does. The first step has no Back button, so this throws there.
    /// </summary>
    public Task BackAsync() => PressAsync("back");

    /// <summary>Ends the tour as skipped, as pressing Skip tour does.</summary>
    public Task SkipAsync() => PressAsync("skip");

    private async Task PressAsync(string part)
    {
        var button = Tour().QuerySelector($"[data-part={part}]")
            ?? throw new InvalidOperationException($"The tour's step has no {part} button.");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private IElement Tour() => _find() is [var only] ? only
        : throw new InvalidOperationException(_find().Count == 0 ? "No tour shows." : "More than one tour shows.");
}
