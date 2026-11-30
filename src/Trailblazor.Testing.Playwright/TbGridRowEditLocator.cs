using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbDataGrid</c> row open for editing, in its row or in the grid's form, from
/// <see cref="TbGridLocator.EditRowAsync"/>.</summary>
public sealed class TbGridRowEditLocator
{
    private readonly ILocator _edit;
    private readonly ILocator _save;
    private readonly ILocator _cancel;
    private readonly ILocator _grid;

    internal TbGridRowEditLocator(ILocator edit, ILocator save, ILocator cancel, ILocator grid) =>
        (_edit, _save, _cancel, _grid) = (edit, save, cancel, grid);

    /// <summary>The row being edited, or the grid's form, to assert on with <c>Expect</c>, take a screenshot of or
    /// check with axe.</summary>
    public ILocator Element => _edit;

    /// <summary>The helpers for the edit's fields, each named for its column, such as
    /// <c>edit.Tb().NumberField("Length (km)")</c>.</summary>
    public TrailblazorPage Tb() => _edit.Tb();

    /// <summary>Clicks the row's Save button, or the form's, and waits until the grid has saved the row, through
    /// <c>OnRowEdit</c>, or shown why it can't, as the row's <c>[data-part=row-error]</c>. Throws when the row isn't
    /// being edited anymore.</summary>
    public Task SaveAsync() => PressAsync(_save);

    /// <summary>Clicks the row's Cancel button, or the form's, and waits until the grid has closed the edit, so the
    /// row keeps its values. Throws when the row isn't being edited anymore.</summary>
    public Task CancelAsync() => PressAsync(_cancel);

    private async Task PressAsync(ILocator button)
    {
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException("The row isn't being edited anymore.");
        }

        await Commit.CountedAsync(_grid, "data-edits", async () =>
        {
            await button.ClickAsync();
            return true;
        });
    }
}
