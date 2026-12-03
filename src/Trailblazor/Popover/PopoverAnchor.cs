using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// What the popover's script places the panel beside in place of the trigger. An element the app hasn't captured yet,
// or one that's gone, is null, and the script falls back to the trigger, or to where the popover sits without one.
internal sealed record PopoverAnchor(ElementReference? Element, ViewportPoint? Point);
