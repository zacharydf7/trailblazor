namespace Trailblazor;

/// <summary>Where a <see cref="TbAppShell"/> shows its navigation on a window at least as wide as its
/// <see cref="TbAppShell.DrawerBelow"/>. On a narrower window it opens in a drawer either way.</summary>
public enum NavigationPosition
{
    /// <summary>Beside the page, where the app bar's menu button can narrow it to a rail of icons.</summary>
    Side,

    /// <summary>In a row inside the <see cref="TbAppBar"/>, after its title, with each <see cref="TbNavGroup"/>
    /// opening its links in a popup below its button.</summary>
    Top,
}
