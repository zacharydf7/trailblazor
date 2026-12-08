namespace Trailblazor.PdfViewer.Tests;

/// <summary>What the package ships beside its code, and which projects may depend on it.</summary>
public class PackageTests
{
    internal static readonly string Root = FindRoot();
    private static readonly string PdfJsFolder = Path.Combine(Root, "src", "Trailblazor.PdfViewer", "wwwroot", "pdfjs");

    [Fact]
    public void ThirdPartyNotices_ShouldCoverEveryShippedPdfJsFile_WhenRead()
    {
        var notices = File.ReadAllText(Path.Combine(Root, "src", "Trailblazor.PdfViewer", "THIRD-PARTY-NOTICES.md"));

        // A file is covered when the notices name it, or name the top folder it's in, such as `cmaps/`.
        var uncovered = ShippedPdfJsFiles().Where(file => !notices.Contains($"`{file}`")
            && !(file.Contains('/') && notices.Contains($"`{file[..(file.IndexOf('/') + 1)]}`")));

        Assert.Empty(uncovered);
    }

    [Fact]
    public void StaticAssets_ShouldHoldNoScriptingFileAndOnlyTheSymbolFonts_WhenPackaged()
    {
        string[] scripting = ["quickjs", "sandbox"];
        string[] fonts = [".pfb", ".ttf", ".otf"];

        var shipped = ShippedPdfJsFiles().ToList();

        Assert.DoesNotContain(shipped, file =>
            scripting.Any(part => file.Contains(part, StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(["standard_fonts/FoxitDingbats.pfb", "standard_fonts/FoxitSymbol.pfb"],
            shipped.Where(file => fonts.Contains(Path.GetExtension(file))).Order(StringComparer.Ordinal));
    }

    /// <summary>Every project under src except the viewer's own, and the build files they all import.</summary>
    public static TheoryData<string> OtherBuildFiles =>
    [
        .. Directory.EnumerateDirectories(Path.Combine(Root, "src"))
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.csproj"))
            .Where(file => !Path.GetFileName(file).StartsWith("Trailblazor.PdfViewer", StringComparison.Ordinal))
            .Select(file => Path.GetRelativePath(Root, file).Replace(Path.DirectorySeparatorChar, '/')),
        "Directory.Build.props", "Directory.Build.targets",
    ];

    [Theory, MemberData(nameof(OtherBuildFiles))]
    public void BuildFile_ShouldNotReferencePdfViewer_WhenOutsideTheViewersProjects(string file)
    {
        var text = File.ReadAllText(Path.Combine(Root, file));

        Assert.DoesNotContain("PdfViewer", text, StringComparison.Ordinal);
    }

    private static IEnumerable<string> ShippedPdfJsFiles() =>
        Directory.EnumerateFiles(PdfJsFolder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(PdfJsFolder, file).Replace('\\', '/'));

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Trailblazor.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("The repository root wasn't found.");
        }
        return folder.FullName;
    }
}
