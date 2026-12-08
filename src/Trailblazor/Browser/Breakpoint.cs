namespace Trailblazor;

/// <summary>The width ranges of the <c>--tb-breakpoint-*</c> tokens. Each starts at its token's width and runs up to
/// the next. <see cref="TbHide"/>, <see cref="TbMediaQuery"/>, <see cref="TbStack.RowFrom"/> and
/// <see cref="TbAppShell.DrawerBelow"/> compare these with the window's width. Inside an element with the
/// <c>tb-own-breakpoints</c> class, <see cref="TbHide"/>, <see cref="TbStack.RowFrom"/> and a
/// <see cref="TbGridItem"/>'s spans and offsets go by that element's width instead. The <c>StackBelow</c> of
/// <see cref="TbDataGrid{TItem}.StackBelow">TbDataGrid</see>, <see cref="TbTable.StackBelow">TbTable</see>
/// and <see cref="TbSplitter.StackBelow">TbSplitter</see>, and <see cref="TbDockManager.CompactBelow"/>, compare
/// them with the component's own width, so they respond in a narrow panel too.</summary>
public enum Breakpoint
{
    /// <summary>Narrower than 640px, such as a phone held upright.</summary>
    Xs,

    /// <summary>From 640px.</summary>
    Sm,

    /// <summary>From 768px, such as a tablet held upright.</summary>
    Md,

    /// <summary>From 1024px.</summary>
    Lg,

    /// <summary>From 1280px.</summary>
    Xl,
}
