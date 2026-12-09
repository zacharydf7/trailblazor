using AngleSharp.Dom;
using Bunit;

namespace Trailblazor.Testing;

/// <summary>A <c>TbMenubar</c>, found by its <c>AriaLabel</c>. Its menus are named by their labels.</summary>
public sealed class TbMenubarDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbMenubarDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The menubar.</summary>
    public IElement Element => _find();

    /// <summary>The names of the bar's menus, in order.</summary>
    public IReadOnlyList<string> Menus => [.. _find().QuerySelectorAll(":scope > .tb-menu > [data-part=trigger]")
        .Select(Choices.NameOf)];

    /// <summary>The bar's menu with this name, to open it or choose its items, as in
    /// <c>Menu("Edit").ChooseAsync("Undo")</c>. Throws when the bar has no such menu.</summary>
    public TbMenuDriver Menu(string name) => Menus.Contains(name)
        ? new(name, selector => [.. _find().QuerySelectorAll(selector)], _scripts)
        : throw new InvalidOperationException($"The menubar has no menu \"{name}\".");
}
