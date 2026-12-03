namespace Trailblazor;

/// <summary>A point in the browser window's viewport, in CSS pixels from its top-left corner, as a mouse event's
/// <c>ClientX</c> and <c>ClientY</c> give it. The page's scroll doesn't change it, and it doesn't follow the reading
/// direction.</summary>
/// <param name="X">How far from the viewport's left edge.</param>
/// <param name="Y">How far from the viewport's top edge.</param>
public readonly record struct ViewportPoint(double X, double Y);
