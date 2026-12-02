using System.Reflection;
using Microsoft.Extensions.Logging;
using Trailblazor.Docs.Examples;

namespace Trailblazor.PdfViewer.Tests;

// The telemetry guide's log event table lists the viewer's messages in its own block, which the core's contract tests
// can't see.
public sealed class PdfViewerLogTests
{
    [Fact]
    public void LogEvents_ShouldListEveryMessageTheViewerLogs_WhenTheGuideTablesThem()
    {
        var messages = typeof(PdfViewerLog).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Select(method => (Attribute: method.GetCustomAttribute<LoggerMessageAttribute>(), method.Name))
            .Where(message => message.Attribute is not null)
            .Select(message => (message.Attribute!.EventId, message.Attribute.EventName ?? message.Name,
                message.Attribute.Level.ToString()))
            .OrderBy(message => message.EventId);

        Assert.Equal(TelemetryCatalog.LogEvents.Where(entry => entry.Id is >= 49900 and <= 49999)
            .Select(entry => (entry.Id, entry.Name, entry.Level)), messages);
    }
}
