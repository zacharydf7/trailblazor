using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbDataGrid</c> row open for editing, in its row or in the grid's form, from
/// <see cref="TbGridDriver.EditRowAsync"/>.</summary>
public sealed class TbGridRowEditDriver
{
    private readonly Func<IElement?> _edit;
    private readonly Func<IElement?> _save;
    private readonly Func<IElement?> _cancel;
    private readonly ScriptCalls _scripts;

    internal TbGridRowEditDriver(Func<IElement?> edit, Func<IElement?> save, Func<IElement?> cancel,
        ScriptCalls scripts) => (_edit, _save, _cancel, _scripts) = (edit, save, cancel, scripts);

    /// <summary>The row being edited, or the grid's form.</summary>
    public IElement Element => _edit() ?? throw NotEditing();

    /// <summary>The helpers for the edit's fields, each named for its column, such as
    /// <c>edit.Tb().NumberField("Length (km)")</c>.</summary>
    public TrailblazorMarkup Tb() => new(selector => (_edit() ?? throw NotEditing()).QuerySelectorAll(selector).ToList(),
        _scripts);

    /// <summary>Clicks the row's Save button, or the form's, and returns once the grid has saved the row, through
    /// <c>OnRowEdit</c>, or shown why it can't, as the row's <c>[data-part=row-error]</c>. Throws when the row isn't
    /// being edited anymore.</summary>
    public async Task SaveAsync() => await (_save() ?? throw NotEditing()).ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Clicks the row's Cancel button, or the form's, so the edit closes and the row keeps its values. Throws
    /// when the row isn't being edited anymore.</summary>
    public async Task CancelAsync() =>
        await (_cancel() ?? throw NotEditing()).ClickAsync(new MouseEventArgs { Detail = 1 });

    private static InvalidOperationException NotEditing() => new("The row isn't being edited anymore.");
}
