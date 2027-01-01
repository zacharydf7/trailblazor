namespace Trailblazor.PdfViewer.Testing;

/// <summary>What a test sets on a <see cref="FakePdfViewer"/> for the viewer to give back, with its defaults.</summary>
internal sealed class FakeViewerSettings
{
    public double FitZoom { get; set; } = 1;

    public IReadOnlyList<PdfOutlineItem> Outline { get; set; } = [];

    public PdfDocumentProperties Properties { get; set; } = new();

    public IReadOnlyList<PdfAttachment> Attachments { get; set; } = [];

    public IReadOnlyDictionary<string, byte[]> AttachmentBytes { get; set; } = new Dictionary<string, byte[]>();

    public IReadOnlyList<PdfLayer> Layers { get; set; } = [];

    public bool FullScreenAvailable { get; set; } = true;

    public double PageWidth { get; set; } = 612;

    public double PageHeight { get; set; } = 792;

    public byte[] DocumentBytes { get; set; } = [];

    public IReadOnlyList<string> PageText { get; set; } = [];

    public FakeViewerSettings Copy() => (FakeViewerSettings)MemberwiseClone();
}
