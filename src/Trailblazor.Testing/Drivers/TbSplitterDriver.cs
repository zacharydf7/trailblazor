using System.Globalization;
using AngleSharp.Dom;
using Bunit;

namespace Trailblazor.Testing;

/// <summary>The <c>TbSplitter</c> separator that resizes one pane, found by its name, such as "Resize Trails".
/// </summary>
public sealed class TbSplitterDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbSplitterDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The splitter around the separator.</summary>
    public IElement Element => _find().Closest(".tb-splitter")!;

    /// <summary>The pane's size in percent, as the separator shows it.</summary>
    public int Size => int.Parse(_find().GetAttribute("aria-valuenow")!, CultureInfo.InvariantCulture);

    /// <summary>Resizes the pane to this percent, as the separator's keys do: the pane after it gives or takes the
    /// difference, within both panes' limits. A size the limits don't allow throws, and so does a collapsed pane on
    /// either side, since the keys can't resize those. bUnit has no pixels, so this ignores <c>MinPixels</c> and
    /// <c>MaxPixels</c>.</summary>
    public async Task ResizeAsync(int percent)
    {
        // The keys aren't pressed for a pane already at this size, so nothing is reported.
        if (percent == Size)
        {
            return;
        }

        var separator = _find();
        var bar = separator.ParentElement!;
        var root = bar.ParentElement!;
        var panes = root.Children.Where(child => child.GetAttribute("data-part") == "pane").ToList();
        var before = panes.IndexOf(bar.PreviousElementSibling!);
        var (first, second) = (panes[before], panes[before + 1]);
        if (first.HasAttribute("data-collapsed") || second.HasAttribute("data-collapsed"))
        {
            throw new InvalidOperationException(
                "The pane on one side of this separator is collapsed, and the keys can't resize it; restore it first.");
        }

        // As in the script: each pane's share follows its flex-grow, and the pair moves within both panes' limits.
        var grows = panes.Select(Grow).ToList();
        var total = grows.Sum();
        var shares = grows.Select(grow => total > 0 ? grow / total * 100 : 0).ToArray();
        var pair = shares[before] + shares[before + 1];
        var moved = Math.Clamp(shares[before] + percent - Size, Limit(first, "data-min"), Limit(first, "data-max"));
        moved = pair - Math.Clamp(pair - moved, Limit(second, "data-min"), Limit(second, "data-max"));
        if (Math.Round(moved) != percent)
        {
            throw new InvalidOperationException(
                $"The panes' limits keep this pane from {percent}%; the nearest it reaches is {Math.Round(moved)}%.");
        }

        shares[before] = Math.Max(moved, 0);
        shares[before + 1] = pair - shares[before];
        var report = _scripts.Splitter(first.Id!);
        var number = int.Parse(root.GetAttribute("data-report") ?? "0", CultureInfo.InvariantCulture) + 1;
        await _scripts.InvokeAsync(() => report.OnResize([.. panes.Select(pane => pane.Id!)],
            [.. shares.Select(share => Math.Round(share, 2))], number));
    }

    /// <summary>Whether the pane that Enter on the separator collapses and restores is collapsed. That's the pane
    /// before the separator, or the one after it when the one before can't collapse; but while the pane before is
    /// open, a collapsed last pane after it comes first, so the pane can change after a toggle. Throws when neither
    /// pane can collapse.</summary>
    public bool IsCollapsed => ToggledPane().HasAttribute("data-collapsed");

    /// <summary>Collapses the pane that Enter on the separator collapses, if it's open, as pressing Enter does, which
    /// runs the app's <c>CollapsedChanged</c>. Throws when neither pane beside the separator can collapse.</summary>
    public Task CollapseAsync() => SetCollapsedAsync(true);

    /// <summary>Restores the pane that Enter on the separator restores, if it's collapsed, as
    /// <see cref="CollapseAsync"/> collapses it.</summary>
    public Task RestoreAsync() => SetCollapsedAsync(false);

    private IElement ToggledPane()
    {
        var separator = _find();
        var id = separator.GetAttribute("data-toggles") ?? throw new InvalidOperationException(
            $"Neither pane beside \"{separator.GetAttribute("aria-label")}\" can collapse.");
        return separator.ParentElement!.ParentElement!.Children.Single(child => child.Id == id);
    }

    // On Enter the script reports the pane before the separator, and the splitter picks which pane to toggle.
    private async Task SetCollapsedAsync(bool collapsed)
    {
        if (IsCollapsed == collapsed)
        {
            return;
        }

        var before = _find().ParentElement!.PreviousElementSibling!.Id!;
        var report = _scripts.Splitter(before);
        await _scripts.InvokeAsync(() => report.OnToggle(before));
    }

    private static double Grow(IElement pane) => double.Parse(
        pane.GetAttribute("style")!.Split(';')[0].Split(':')[1], CultureInfo.InvariantCulture);

    private static double Limit(IElement pane, string name) =>
        double.Parse(pane.GetAttribute(name)!, CultureInfo.InvariantCulture);
}
