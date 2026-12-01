using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>A region that slides open and closed as <see cref="Expanded"/> says, opened by a control elsewhere, such as
/// an "Advanced filters" button in a toolbar. Give it an <c>id</c> and give the button <c>aria-expanded</c> and
/// <c>aria-controls</c> naming that id. Closed, its content stays rendered but is inert and hidden. For a section with a
/// heading button of its own, use a <see cref="TbAccordionItem"/> on its own.</summary>
public partial class TbCollapse
{
    private bool? _lastExpanded;
    private string _state = "closed";

    /// <summary>Whether the region is open. The app sets it, usually from the button that opens and closes the region;
    /// a change slides it open or closed, or switches it at once with reduced motion. It is one-way: the collapse
    /// never changes it, so set it rather than bind it.</summary>
    [Parameter]
    public bool Expanded { get; set; }

    /// <summary>The content shown while the region is open. It stays in the page, inert, while the region is closed,
    /// so fields in it keep what was typed.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // Only a new value moves it, and the first value is where it starts.
        if (Expanded != _lastExpanded)
        {
            _state = _lastExpanded is null ? (Expanded ? "open" : "closed") : (Expanded ? "opening" : "closing");
            _lastExpanded = Expanded;
        }
    }
}
