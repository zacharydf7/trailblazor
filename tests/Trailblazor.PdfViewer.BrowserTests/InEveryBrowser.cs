namespace Trailblazor.PdfViewer.BrowserTests;

/// <summary>Theory rows that repeat each case in every browser <see cref="AllBrowsers"/> names.</summary>
public static class InEveryBrowser
{
    /// <summary>Each value once in every browser, with the browser's name first.</summary>
    public static TheoryData<string, T> With<T>(params T[] values) =>
        [.. AllBrowsers.Names.SelectMany(browser => values.Select(value => (browser, value)))];

    /// <summary>Each pair of values once in every browser, with the browser's name first.</summary>
    public static TheoryData<string, T1, T2> With<T1, T2>(params (T1, T2)[] values) =>
        [.. AllBrowsers.Names.SelectMany(browser => values.Select(value => (browser, value.Item1, value.Item2)))];
}
