using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbInsertDivider</c>, found by its <c>Label</c>.</summary>
public sealed class TbInsertDividerDriver
{
    private readonly Func<IElement> _find;

    internal TbInsertDividerDriver(Func<IElement> find) => _find = find;

    /// <summary>The divider.</summary>
    public IElement Element => _find();

    /// <summary>Presses the insert button, which raises <c>OnInsert</c>. Throws for a disabled divider, or on a static
    /// page, where the button does nothing.</summary>
    public async Task InsertAsync()
    {
        var divider = _find();
        if (divider.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the insert button does nothing; render the page "
                + "interactively to use it.");
        }

        var insert = divider.QuerySelector("[data-part=insert]")!;
        if (Choices.IsDisabled(insert))
        {
            throw new InvalidOperationException("This insert divider is disabled.");
        }

        await insert.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}
