using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// Whether the calendar or tree in a field's popup is on the page. Drawing one for every closed field would be most of
// what a form costs, so it waits until the field's button is first pointed at or focused, or the popup opens.
internal sealed class PopupContent(ComponentBase picker)
{
    public bool IsDrawn { get; private set; }

    // For the button's data-draw-on-use. The popup's script reads it, to move focus in once the content is there.
    public string? Mark => IsDrawn ? null : "";

    // For the button's onfocus and onpointerenter. It's gone after the first use, so later ones cost no round trip.
    public EventCallback OnUse => IsDrawn ? default : EventCallback.Factory.Create(picker, Draw);

    public void Draw() => IsDrawn = true;
}
