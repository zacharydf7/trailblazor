namespace Trailblazor;

/// <summary>Links Trailblazor's stylesheet: <c>trailblazor.css</c>, or <c>trailblazor.bundle.css</c> when
/// <see cref="TrailblazorOptions.BundleStyles"/> is set. Put it in the <c>&lt;head&gt;</c> of App.razor, outside the
/// HeadOutlet, so it renders once with the page and stays put when the page becomes interactive.</summary>
public partial class TbStyles;
