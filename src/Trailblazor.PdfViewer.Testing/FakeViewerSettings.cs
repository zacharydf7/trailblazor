namespace Trailblazor.PdfViewer.Testing;

/// <summary>What a test sets on a <see cref="FakePdfViewer"/> for the viewer to give back, with its defaults.</summary>
internal sealed class FakeViewerSettings
{
    public double FitZoom { get; set; } = 1;

    public IReadOnlyList<PdfOutlineItem> Outline { get; set; } = [];

    public double PageWidth { get; set; } = 612;

    public double PageHeight { get; set; } = 792;

    public byte[] DocumentBytes { get; set; } = [];

    public IReadOnlyList<string> PageText { get; set; } = [];

    public FakeViewerSettings Copy() => (FakeViewerSettings)MemberwiseClone();
}
