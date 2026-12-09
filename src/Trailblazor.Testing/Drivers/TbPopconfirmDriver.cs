using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbPopconfirm</c>, found by its trigger's name.</summary>
public sealed class TbPopconfirmDriver
{
    private readonly string _trigger;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;

    internal TbPopconfirmDriver(string trigger, Func<string, IReadOnlyList<IElement>> findAll) =>
        (_trigger, _findAll) = (trigger, findAll);

    /// <summary>The popconfirm, around its trigger and panel.</summary>
    public IElement Element =>
        PopoverTriggers.Find(_findAll, _trigger, "popconfirm", refuseDisabled: false).Closest(".tb-popover")!;

    /// <summary>Presses the confirm button, which raises <c>OnConfirm</c>. In bUnit the button works without
    /// opening the panel first. A disabled popconfirm throws, since a user can't open it.</summary>
    public async Task ConfirmAsync() => await PressAsync("confirm");

    /// <summary>Presses the cancel button, which raises <c>OnCancel</c>. A disabled popconfirm throws.</summary>
    public async Task CancelAsync() => await PressAsync("cancel");

    private Task PressAsync(string part)
    {
        var trigger = PopoverTriggers.Find(_findAll, _trigger, "popconfirm", refuseDisabled: true);
        var button = _findAll($"[id='{trigger.GetAttribute("aria-controls")}'] [data-part={part}]").SingleOrDefault()
            ?? throw new InvalidOperationException($"The popover that \"{_trigger}\" opens isn't a popconfirm.");
        return button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}
