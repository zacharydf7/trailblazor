using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbList</c>, found by its <c>aria-label</c>. Its items are named by their text, leaving out their
/// description and end content.</summary>
public sealed class TbListDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbListDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The list.</summary>
    public IElement Element => _find();

    /// <summary>The items' names, in order.</summary>
    public IReadOnlyList<string> Items => [.. ItemElements().Select(NameOf)];

    /// <summary>Clicks the item with this text. The item must be a button or a link, which it is when it has an
    /// <c>OnClick</c> or an <c>Href</c>; a link also takes the test's <c>NavigationManager</c> to its address. A
    /// disabled item throws.</summary>
    public async Task ClickAsync(string item)
    {
        var found = ItemElements().Where(each => NameOf(each) == item).ToList() is [var one] ? one
            : throw new InvalidOperationException($"The list has no item that reads \"{item}\".");
        var action = found.QuerySelector(":scope > [data-part=action]");
        if (action is null || action.HasAttribute("disabled"))
        {
            throw new InvalidOperationException(action is not null || found.QuerySelector(
                ":scope > [data-part=content][aria-disabled=true]") is not null ? $"\"{item}\" is disabled."
                : $"\"{item}\" is neither a button nor a link; give it an OnClick or an Href.");
        }

        await action.ClickAsync(new MouseEventArgs { Detail = 1 });
        _scripts.Follow(action);
    }

    private IEnumerable<IElement> ItemElements() => _find().Children.Where(child => child.LocalName == "li");

    private static string NameOf(IElement item) =>
        item.QuerySelector("[data-part=text]") is { } text ? Choices.NameOf(text) : "";
}
