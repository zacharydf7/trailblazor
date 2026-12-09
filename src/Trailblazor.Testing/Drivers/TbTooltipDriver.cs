using AngleSharp.Dom;

namespace Trailblazor.Testing;

/// <summary>A <c>TbTooltip</c>, found by its trigger's name or the trigger itself.</summary>
public sealed class TbTooltipDriver
{
    private readonly Func<IElement> _find;

    internal TbTooltipDriver(Func<IElement> find) => _find = find;

    /// <summary>The tooltip's anchor, around its trigger and bubble.</summary>
    public IElement Element => _find();

    /// <summary>The tooltip's text. bUnit's markup holds it from the start, so nothing has to show it first.</summary>
    public string Text => _find().QuerySelector(":scope > [role=tooltip]") is { } bubble
        ? Notices.Collapsed(bubble.TextContent)
        : throw new InvalidOperationException("This tooltip shows nothing: it's disabled or has no text.");

    /// <summary>What the tooltip's <c>Open</c> holds it at: true or false, or null while hover and focus decide.
    /// </summary>
    public bool? IsOpen => _find().QuerySelector(":scope > [role=tooltip]")?.GetAttribute("data-open") switch
    {
        "true" => true,
        "false" => false,
        _ => null,
    };
}
