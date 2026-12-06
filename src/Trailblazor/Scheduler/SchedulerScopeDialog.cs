using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

// The dialog that asks which events of a series a move changes, as calendars ask before moving an event that repeats:
// this one, this one and those after it, or all of them, with this one chosen. Cancel puts the event back. C#, so it
// can stay internal.
internal sealed class SchedulerScopeDialog : TbDialogContent<RecurrenceScope>
{
    private RecurrenceScope _scope = RecurrenceScope.ThisEvent;

    [Parameter]
    public SchedulerLabels Labels { get; set; } = new();

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbRadioGroup<RecurrenceScope>>(0);
        builder.AddComponentParameter(1, nameof(TbRadioGroup<RecurrenceScope>.Label),
            Labels.Scope ?? Localizer[TbStrings.SchedulerScope]);
        builder.AddComponentParameter(2, nameof(TbRadioGroup<RecurrenceScope>.Value), _scope);
        builder.AddComponentParameter(3, nameof(TbRadioGroup<RecurrenceScope>.ValueChanged),
            EventCallback.Factory.Create<RecurrenceScope>(this, scope => _scope = scope));
        builder.AddComponentParameter(4, nameof(TbRadioGroup<RecurrenceScope>.AutoFocus), true);
        builder.AddAttribute(5, "data-part", "scope");
        builder.AddComponentParameter(6, nameof(TbRadioGroup<RecurrenceScope>.ChildContent), (RenderFragment)(choices =>
        {
            AddChoice(choices, 0, RecurrenceScope.ThisEvent,
                Labels.ThisEvent ?? Localizer[TbStrings.SchedulerThisEvent]);
            AddChoice(choices, 10, RecurrenceScope.ThisAndFollowing,
                Labels.ThisAndFollowing ?? Localizer[TbStrings.SchedulerThisAndFollowing]);
            AddChoice(choices, 20, RecurrenceScope.AllEvents,
                Labels.AllEvents ?? Localizer[TbStrings.SchedulerAllEvents]);
        }));
        builder.CloseComponent();
        builder.OpenComponent<TbDialogActions>(7);
        builder.AddComponentParameter(8, nameof(TbDialogActions.ChildContent), (RenderFragment)(actions =>
        {
            DialogButtons.Add(actions, 0, this, Labels.ScopeCancel ?? Localizer[TbStrings.DialogCancel],
                Variant.Outlined, Tone.Neutral, Dialog.CancelAsync);
            DialogButtons.Add(actions, 10, this, Labels.ScopeConfirm ?? Localizer[TbStrings.DialogConfirm],
                Variant.Filled, Tone.Primary, () => Dialog.CloseAsync(_scope), "scope-confirm");
        }));
        builder.CloseComponent();
    }

    private static void AddChoice(RenderTreeBuilder builder, int sequence, RecurrenceScope scope, string text)
    {
        builder.OpenComponent<TbRadio<RecurrenceScope>>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbRadio<RecurrenceScope>.Value), scope);
        builder.AddComponentParameter(sequence + 2, nameof(TbRadio<RecurrenceScope>.Text), text);
        builder.CloseComponent();
    }
}
