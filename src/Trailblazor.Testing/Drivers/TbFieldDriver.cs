using AngleSharp.Dom;
using Bunit;
using Trailblazor.Internal.Events;

namespace Trailblazor.Testing;

/// <summary>What every field's driver reads: the messages the field shows and whether it's marked invalid.</summary>
public abstract class TbFieldDriver
{
    private readonly Func<IElement> _control;

    private protected TbFieldDriver(Func<IElement> control) => _control = control;

    /// <summary>Whether the field is turned off, by its own <c>Disabled</c> or its form's.</summary>
    public bool IsDisabled => Element.HasAttribute("data-disabled");

    /// <summary>Whether the field is read-only, by its own <c>ReadOnly</c> or its form's.</summary>
    public bool IsReadOnly => Element.HasAttribute("data-readonly");

    /// <summary>Whether the field is required, by its <c>Required</c> or a <c>[Required]</c> on its model property that
    /// rejects an empty value.</summary>
    public bool IsRequired => Element.HasAttribute("data-required");

    /// <summary>The field's root, around its label, control and messages. Its <c>data-disabled</c>,
    /// <c>data-readonly</c> and <c>data-required</c> say its state, whatever parts it has. </summary>
    public IElement Element => _control().Closest("[data-commits]")!;

    /// <summary>The field's label, as its helper finds it: the label's text without a required field's asterisk, or
    /// the field's <c>AriaLabel</c> when it shows no label.</summary>
    // A group's legend holds its info button beside the label's text.
    public string Label => Element.QuerySelector("[data-part=label]") is { } label
        ? Choices.NameOf(label.LocalName == "legend" ? label.QuerySelector(":scope > span") ?? label : label)
        : Choices.NameOf(_control());

    /// <summary>The field's first error message, such as "Name is required.", or null when it shows none.</summary>
    public string? Error => Errors.FirstOrDefault();

    /// <summary>The error messages the field shows, in order.</summary>
    public IReadOnlyList<string> Errors
    {
        get
        {
            // The control names the field's error, or each box of a date range names the messages about it.
            var control = _control();
            var top = control;
            while (top.ParentElement is { } parent)
            {
                top = parent;
            }

            IEnumerable<IElement> described = control.HasAttribute("aria-describedby") ? [control]
                : control.QuerySelectorAll("[aria-describedby]");
            var ids = described.SelectMany(element => element.GetAttribute("aria-describedby")!
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToHashSet();
            return top.QuerySelectorAll("[data-part=error] > [data-part=message]")
                .Where(message => ids.Contains(message.Id ?? "") || ids.Contains(message.ParentElement!.Id ?? ""))
                .Select(message => message.TextContent.Trim()).ToList();
        }
    }

    /// <summary>Whether the field's control, or a part of it such as a date range's end, is marked invalid through
    /// <c>aria-invalid</c>, which screen readers announce.</summary>
    public bool IsInvalid => _control() is var control
        && (control.GetAttribute("aria-invalid") == "true" || control.QuerySelector("[aria-invalid=true]") is not null);

    /// <summary>Moves focus out of the field, as tabbing away does. That raises its <c>OnBlur</c>, checks the field where
    /// <c>ValidateOn</c> is <c>Blur</c> and, when a markdown editor, a mention input or a rich text editor with
    /// <c>UpdateOnInput</c> has a <c>TelemetryName</c>, commits what the user typed, which counts as one <c>change</c>.
    /// Does nothing when the field does none of these.</summary>
    public async Task LeaveAsync()
    {
        // The field's own root hears that focus left, and only where something acts on it; a grid's editor or row has
        // another. Focus going nowhere leaves the grid's edit around the field too, as a blur does.
        if (Root() is { } checkedRoot && checkedRoot.HasAttribute("blazor:ontbleave"))
        {
            await checkedRoot.TriggerEventAsync("ontbleave", EventArgs.Empty);
        }

        // Last, since leaving a grid's edit can close it, and the field with it.
        if (Root() is { } root && root.HasAttribute("blazor:ontbfocusleave"))
        {
            await root.TriggerEventAsync("ontbfocusleave",
                new FieldFocusEventArgs { CrossesField = true, CrossesEdit = true });
        }

        IElement? Root() => _control().Closest("[data-tb-focus-root=field], [data-tb-leave]");
    }
}
