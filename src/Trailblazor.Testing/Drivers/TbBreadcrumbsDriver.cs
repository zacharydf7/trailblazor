using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbBreadcrumbs</c> trail, found by its name.</summary>
public sealed class TbBreadcrumbsDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbBreadcrumbsDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The breadcrumb trail.</summary>
    public IElement Element => _find();

    /// <summary>The items' texts, from the top of the site down to the current page. Steps folded into the "…"
    /// button aren't included.</summary>
    public IReadOnlyList<string> Items => [.. Labels().Select(Choices.NameOf)];

    /// <summary>The text of the item marked as the current page, or null when none is.</summary>
    public string? Current => Labels().FirstOrDefault(label => label.GetAttribute("aria-current") == "page")
        is { } current ? Choices.NameOf(current) : null;

    /// <summary>Clicks the item with this text, as a person does: its click handler runs, and for a link the test's
    /// <c>NavigationManager</c> goes to its address. A step folded into the "…" button is chosen from its menu. It
    /// throws for a plain-text item.</summary>
    public async Task FollowAsync(string item)
    {
        var labels = Labels().Where(label => Choices.NameOf(label) == item).ToList();
        if (labels.Count == 0 && _find().QuerySelector("[data-part=breadcrumb-fold] [aria-haspopup=menu]") is { } fold)
        {
            await new TbMenuDriver(fold.GetAttribute("aria-label")!, selector => [.. _find().QuerySelectorAll(selector)],
                _scripts).ChooseAsync(item);
            return;
        }

        var label = labels.Count == 1 ? labels[0] : throw new InvalidOperationException(labels.Count == 0
            ? $"The breadcrumb trail has no item that reads \"{item}\"." : $"{labels.Count} items read \"{item}\".");
        if (label.GetAttribute("data-part") == "text")
        {
            throw new InvalidOperationException(
                $"\"{item}\" is plain text; only an item with an Href or an OnClick can be followed.");
        }

        await label.ClickAsync(new MouseEventArgs { Detail = 1 });
        _scripts.Follow(label);
    }

    // Each item holds its separator, then its link, its button or its text.
    private IEnumerable<IElement> Labels() => _find().QuerySelectorAll("[data-part=breadcrumb] > [data-part=link], "
        + "[data-part=breadcrumb] > [data-part=button], [data-part=breadcrumb] > [data-part=text]");
}
