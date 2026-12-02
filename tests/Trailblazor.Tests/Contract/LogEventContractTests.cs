using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Trailblazor.Docs.Examples;
using Trailblazor.Tests.Docs;

namespace Trailblazor.Tests.Contract;

// Every message Trailblazor logs has a stable event ID an app can filter or alert on, as ASP.NET Core's own do, inside
// the range the telemetry guide documents and listed in its table.
public partial class LogEventContractTests
{
    // The PDF viewer's block, from 49900, is checked by its own tests, since its log class is internal to it.
    private const int FirstPdfViewerLogEventId = 49900;

    private static readonly List<LoggerMessageAttribute> Messages = [.. typeof(TrailblazorLog)
        .GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Select(method => method.GetCustomAttribute<LoggerMessageAttribute>()).OfType<LoggerMessageAttribute>()];

    [Fact]
    public void LogMessages_ShouldEachHaveAUniqueIdInTheRange_WhenTheLibraryIsScanned()
    {
        Assert.NotEmpty(Messages);
        Assert.Equal(Messages.Count, Messages.Select(message => message.EventId).Distinct().Count());
        Assert.All(Messages, message =>
            Assert.InRange(message.EventId, TelemetryCatalog.FirstLogEventId, TelemetryCatalog.LastLogEventId));
    }

    [Fact]
    public void LogEvents_ShouldListEveryMessageTheLibraryLogs_WhenTheGuideTablesThem()
    {
        var methods = typeof(TrailblazorLog).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.GetCustomAttribute<LoggerMessageAttribute>() is not null)
            .Select(method => (method.GetCustomAttribute<LoggerMessageAttribute>()!, method.Name))
            .Select(pair => (pair.Item1.EventId, pair.Item1.EventName ?? pair.Name, pair.Item1.Level.ToString()))
            .OrderBy(message => message.EventId);

        Assert.Equal(TelemetryCatalog.LogEvents.Where(entry => entry.Id < FirstPdfViewerLogEventId)
            .Select(entry => (entry.Id, entry.Name, entry.Level)), methods);
    }

    [Fact]
    public void Sources_ShouldLogOnlyThroughTheLoggerMessages_WhenScanned()
    {
        var source = Path.Combine(Repository.Root, "src", "Trailblazor");
        var separator = Path.DirectorySeparatorChar;

        var adHoc = Directory.EnumerateFiles(source, "*.*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".cs" or ".razor")
            .Where(file => !file.Contains($"{separator}obj{separator}", StringComparison.Ordinal))
            .Where(file => AdHocLog().IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(source, file));

        Assert.Empty(adHoc);
    }

    [GeneratedRegex(@"\.Log(?:Trace|Debug|Information|Warning|Error|Critical)?\(")]
    private static partial Regex AdHocLog();
}
