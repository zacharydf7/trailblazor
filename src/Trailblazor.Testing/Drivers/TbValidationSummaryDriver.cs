using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbValidationSummary</c>, which shows only while its form has messages.</summary>
public sealed class TbValidationSummaryDriver
{
    private readonly Func<IReadOnlyList<IElement>> _find;

    internal TbValidationSummaryDriver(Func<IReadOnlyList<IElement>> find) => _find = find;

    /// <summary>The summary, while it shows.</summary>
    public IElement Element => _find() is [var summary] ? summary
        : throw new InvalidOperationException("No validation summary shows.");

    /// <summary>The messages it lists, in order, or none while it doesn't show.</summary>
    public IReadOnlyList<string> Messages =>
        [.. _find().SelectMany(summary => summary.QuerySelectorAll("[data-part=item]"))
            .Select(item => item.TextContent.Trim())];

    /// <summary>Presses the link of this message, which moves focus to its field. A message the list doesn't show,
    /// or one that belongs to no field and so has no link, throws.</summary>
    public async Task FollowAsync(string message)
    {
        var link = _find().SelectMany(summary => summary.QuerySelectorAll("[data-part=link]"))
            .FirstOrDefault(link => Choices.NameOf(link) == message)
            ?? throw new InvalidOperationException($"The validation summary has no link \"{message}\"; it lists "
                + string.Join(", ", Messages.Select(shown => $"\"{shown}\"")) + ".");
        await link.ClickAsync(new MouseEventArgs());
    }
}
