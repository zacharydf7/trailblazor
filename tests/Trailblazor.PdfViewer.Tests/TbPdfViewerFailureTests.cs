using System.Reflection;
using System.Runtime.CompilerServices;
using Bunit;
using Microsoft.JSInterop;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

// A notification from the script arrives outside Blazor's events, so what the app's handler throws would go back to
// the script and show only in the browser's console. The viewer hands it to its renderer instead, and the fake hands it
// back to the test. TbPdfViewerTests checks that an error boundary shows it.
public sealed class TbPdfViewerFailureTests : BunitContext
{
    private const string Thrown = "The app's handler failed.";

    private readonly FakePdfViewers _viewers;

    public TbPdfViewerFailureTests()
    {
        this.AddTrailblazor();
        _viewers = Services.AddFakePdfViewers();
    }

    public static TheoryData<string> Notifications => new(typeof(ViewerNotifications).GetMethods()
        .Where(method => method.GetCustomAttribute<JSInvokableAttribute>() is not null).Select(method => method.Name));

    [Fact]
    public async Task FakeCall_ShouldThrowTheAppsFailure_WhenItsHandlerThrows()
    {
        Render<TbPdfViewer>(parameters => parameters.Add(viewer => viewer.Source, "/trail.pdf")
            .Add(viewer => viewer.OnDocumentLoaded, (DocumentLoadedArgs args) => Fail(args)));

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => _viewers.Viewer.LoadDocumentAsync());

        Assert.Equal(Thrown, failure.Message);
    }

    // With no viewer, handling any notification throws, which shows that each one hands its failure on.
    [Theory, MemberData(nameof(Notifications))]
    public async Task Notification_ShouldHandTheFailureToTheViewer_WhenHandlingItThrows(string name)
    {
        var failures = new List<Exception>();
        var notifications = new ViewerNotifications(null!, exception =>
        {
            failures.Add(exception);
            return Task.CompletedTask;
        });
        var method = typeof(ViewerNotifications).GetMethod(name)!;

        var answer = method.Invoke(notifications, [.. method.GetParameters().Select(parameter =>
            RuntimeHelpers.GetUninitializedObject(parameter.ParameterType))]);

        await Assert.IsAssignableFrom<Task>(answer);
        Assert.Single(failures);
    }

    public static TheoryData<Exception> Quiet => [new OperationCanceledException(), new TaskCanceledException(),
        new JSDisconnectedException("The circuit is gone.")];

    // As a canceled event handler ends, and one cut short by a circuit that's gone.
    [Theory, MemberData(nameof(Quiet))]
    public async Task Notification_ShouldEndQuietly_WhenHandlingItIsCanceledOrTheCircuitIsGone(Exception thrown)
    {
        var failures = new List<Exception>();
        var cut = Render<TbPdfViewer>(parameters => parameters.Add(viewer => viewer.Source, "/trail.pdf")
            .Add(viewer => viewer.OnDocumentLoaded, (DocumentLoadedArgs _) => throw thrown));
        var notifications = new ViewerNotifications(cut.Instance, exception =>
        {
            failures.Add(exception);
            return Task.CompletedTask;
        });

        await cut.InvokeAsync(() => notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(1, 1)));

        Assert.Empty(failures);
    }

    private static void Fail(DocumentLoadedArgs _) => throw new InvalidOperationException(Thrown);
}
