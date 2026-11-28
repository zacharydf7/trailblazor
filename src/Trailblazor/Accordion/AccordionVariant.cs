namespace Trailblazor;

/// <summary>How a <see cref="TbAccordion"/> draws its items.</summary>
public enum AccordionVariant
{
    /// <summary>Items divided by a line under each.</summary>
    Plain,

    /// <summary>Items in one bordered, rounded box, divided by lines.</summary>
    Outlined,

    /// <summary>Each item in a bordered, rounded box of its own, with space between them.</summary>
    Separated,
}
