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

    /// <summary>Whether the item with this text is disabled. Throws for a text the list doesn't have.</summary>
    public bool IsDisabled(string item) => IsDisabled(Item(item));

    /// <summary>Clicks the item with this text. The item must be a button or a link, which it is when it has an
    /// <c>OnClick</c> or an <c>Href</c>; a link also takes the test's <c>NavigationManager</c> to its address, unless it
    /// opens in a new tab. A disabled item throws.</summary>
    public async Task ClickAsync(string item)
    {
        var found = Item(item);
        if (IsDisabled(found))
        {
            throw new InvalidOperationException($"\"{item}\" is disabled.");
        }

        var action = found.QuerySelector(":scope > [data-part=action]") ?? throw new InvalidOperationException(
            $"\"{item}\" is neither a button nor a link; give it an OnClick or an Href.");

        await action.ClickAsync(new MouseEventArgs { Detail = 1 });
        _scripts.Follow(action);
    }

    // A disabled button has the disabled attribute; a disabled link or plain item renders as content with aria-disabled.
    private static bool IsDisabled(IElement item) => item.QuerySelector(
        ":scope > [data-part=action][disabled], :scope > [data-part=content][aria-disabled=true]") is not null;

    private IElement Item(string name) => ItemElements().Where(each => NameOf(each) == name).ToList() is [var one] ? one
        : throw new InvalidOperationException($"The list has no item that reads \"{name}\".");

    private IEnumerable<IElement> ItemElements() => _find().Children.Where(child => child.LocalName == "li");

    private static string NameOf(IElement item) =>
        item.QuerySelector("[data-part=text]") is { } text ? Choices.NameOf(text) : "";
}
