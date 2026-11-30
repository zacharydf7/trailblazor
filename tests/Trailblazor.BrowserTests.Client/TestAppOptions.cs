namespace Trailblazor.BrowserTests.Host;

// The server and WebAssembly both set Trailblazor up here, so a page behaves the same in either mode.
public static class TestAppOptions
{
    // A seeded palette besides the page's own, whose CSS TbThemeHead writes for a region to choose by name.
    public static Palette Tenant { get; } =
        new("tenant") { Seeds = new() { Primary = "#0F766E", Neutral = "#5B6472" } };

    public static void Configure(TrailblazorOptions options)
    {
        options.Dialogs.OutsidePopups.Add(".reused-popup");
        options.Theme.Palettes.Add(Tenant);
    }
}
