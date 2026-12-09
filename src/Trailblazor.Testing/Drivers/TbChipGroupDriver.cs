using AngleSharp.Dom;
using Bunit;

namespace Trailblazor.Testing;

/// <summary>A <c>TbChipGroup</c>, found by its <c>AriaLabel</c>.</summary>
public sealed class TbChipGroupDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbChipGroupDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The group's list.</summary>
    public IElement Element => _find();

    /// <summary>The chips' texts, in order.</summary>
    public IReadOnlyList<string> Chips => [.. ChipParts.Only([.. _find().QuerySelectorAll(".tb-chip")])
        .Select(ChipParts.TextOf)];

    /// <summary>The chip in the group whose text is this.</summary>
    public TbChipDriver Chip(string text) =>
        new(() => ChipParts.Find([.. _find().QuerySelectorAll(".tb-chip")], text), _scripts);
}
