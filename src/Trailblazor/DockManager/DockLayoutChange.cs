namespace Trailblazor;

/// <summary>A change the user made to a dock's layout, which <see cref="TbDockManager.CanChangeLayout"/> is asked
/// about.</summary>
/// <param name="From">The layout the dock has now.</param>
/// <param name="To">The layout the change would give.</param>
public sealed record DockLayoutChange(DockLayout From, DockLayout To);
