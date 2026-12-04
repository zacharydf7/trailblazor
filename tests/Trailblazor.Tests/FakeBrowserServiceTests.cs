using System.Text;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests;

public class FakeBrowserServiceTests : BunitContext
{
    private readonly FakeBrowserService _browser = new();

    [Fact]
    public void AddTrailblazor_ShouldMakeTheFakeTheBrowserService_WhenCalled()
    {
        this.AddTrailblazor();

        Assert.Same(Services.GetRequiredService<FakeBrowserService>(), Services.GetRequiredService<IBrowserService>());
    }

    [Fact]
    public void AddTrailblazor_ShouldKeepTheTestsOwnBrowserService_WhenTheTestRegisteredOneFirst()
    {
        Services.AddSingleton<IBrowserService>(_browser);

        this.AddTrailblazor();

        Assert.Same(_browser, Services.GetRequiredService<IBrowserService>());
    }

    [Fact]
    public async Task CopyText_ShouldCopyNothingAndReturnFalse_WhenCopyingDoesntWork()
    {
        _browser.CanCopy = false;

        Assert.False(await _browser.CopyTextAsync("Trail notes"));

        Assert.Empty(_browser.Copied);
    }

    [Fact]
    public async Task Download_ShouldKeepTheFileFromTheStreamsPosition_WhenCalled()
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("skip:Trail notes"));
        content.Position = 5;

        await _browser.DownloadAsync(content, "notes.txt", "text/plain");

        var file = Assert.Single(_browser.Downloads);
        Assert.Equal(("notes.txt", "text/plain", "Trail notes"), (file.FileName, file.ContentType, file.Text));
    }

    [Fact]
    public async Task Save_ShouldSaveNothingAndReturnFalse_WhenTheUserCancels()
    {
        _browser.CancelsSave = true;
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("Trail notes"));

        Assert.False(await _browser.SaveAsync(content, "notes.txt"));

        Assert.Empty(_browser.Saves);
    }

    [Fact]
    public async Task Save_ShouldRecordWhatTheDialogOffered_WhenGivenOptions()
    {
        var options = new SaveFileOptions
        {
            ContentType = "text/csv",
            Types = [new("Spreadsheet", new Dictionary<string, IReadOnlyList<string>> { ["text/csv"] = [".csv"] })],
            ExcludeAcceptAll = true
        };
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("Trail,Miles"));

        Assert.True(await _browser.SaveAsync(content, "trails.csv", options));

        var file = Assert.Single(_browser.Saves);
        Assert.Equal(("trails.csv", "text/csv", "Trail,Miles"), (file.FileName, file.ContentType, file.Text));
        Assert.Same(options, file.Options);
    }

    [Fact]
    public async Task PickFolder_ShouldKeepEachFileSavedInTheFolder_WhenTheUserPicksOne()
    {
        _browser.FolderName = "Trips";

        await using var folder = await _browser.PickFolderAsync();
        using var first = new MemoryStream(Encoding.UTF8.GetBytes("Day one"));
        using var second = new MemoryStream(Encoding.UTF8.GetBytes("Day two"));
        await folder!.SaveAsync(first, "one.txt");
        await folder.SaveAsync(second, "two.txt");

        Assert.Equal("Trips", folder.Name);
        Assert.Equal([("one.txt", "Day one"), ("two.txt", "Day two")],
            _browser.FolderSaves.Select(file => (file.FileName, file.Text)));
        Assert.Empty(_browser.Saves);
    }

    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData("trips/one.txt")]
    [InlineData(@"trips\one.txt")]
    public async Task PickFolder_ShouldRefuseToSaveAFile_WhenGivenANameThatIsntAFileName(string fileName)
    {
        await using var folder = await _browser.PickFolderAsync();
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("Day one"));

        await Assert.ThrowsAsync<ArgumentException>(() => folder!.SaveAsync(content, fileName));

        Assert.Empty(_browser.FolderSaves);
    }

    [Fact]
    public async Task PickFolder_ShouldReturnNull_WhenTheUserCancels()
    {
        _browser.FolderName = null;

        Assert.Null(await _browser.PickFolderAsync());
    }

    [Fact]
    public async Task PickFolder_ShouldReturnNull_WhenTheBrowserHasNoFolderDialog()
    {
        _browser.CanPickFolder = false;

        Assert.False(await _browser.CanPickFolderAsync());
        Assert.Null(await _browser.PickFolderAsync());
    }

    [Fact]
    public async Task PickColor_ShouldReturnNull_WhenTheBrowserHasNoEyedropper()
    {
        _browser.PickedColor = "#336699";
        _browser.CanPickColor = false;

        Assert.Null(await _browser.PickColorAsync());
    }

    [Fact]
    public async Task ScrollIntoView_ShouldRecordTheElementAndHow_WhenCalled()
    {
        var element = new ElementReference("newest");

        await _browser.ScrollIntoViewAsync(element, ScrollAlignment.End, smooth: true);

        Assert.Equal([new ScrollRequest(element, ScrollAlignment.End, true)], _browser.ScrolledTo);
    }

    [Fact]
    public async Task ScrollTo_ShouldRecordTheSelectorAndAnswerWhetherItMatches_WhenCalled()
    {
        _browser.Matches = selector => selector == "#trail-12";

        var found = await _browser.ScrollToAsync("#trail-12");
        var missing = await _browser.ScrollToAsync("#trail-99", ScrollAlignment.Center, smooth: true);

        Assert.Equal((true, false), (found, missing));
        Assert.Equal([new SelectorScrollRequest("#trail-12", ScrollAlignment.Start, false),
            new SelectorScrollRequest("#trail-99", ScrollAlignment.Center, true)], _browser.ScrolledToSelectors);
    }

    [Fact]
    public async Task ScrollToTop_ShouldRecordTheContainerOrThePage_WhenCalled()
    {
        var log = new ElementReference("log");

        await _browser.ScrollToTopAsync(log, smooth: true);
        await _browser.ScrollToTopAsync();

        Assert.Equal([new TopScrollRequest(log, true), new TopScrollRequest(null, false)], _browser.ScrolledToTop);
    }

    [Fact]
    public async Task LockScroll_ShouldHoldTheLockUntilEveryOneIsDisposed_WhenTakenTwice()
    {
        var first = await _browser.LockScrollAsync();
        var second = await _browser.LockScrollAsync();

        await first.DisposeAsync();
        await first.DisposeAsync();
        var held = _browser.IsScrollLocked;
        await second.DisposeAsync();

        Assert.Equal((true, false), (held, _browser.IsScrollLocked));
    }

    [Fact]
    public async Task Resize_ShouldTellBreakpointObserversOnlyOfANewBreakpoint_WhenTheViewportChanges()
    {
        var viewports = new List<Viewport>();
        var breakpoints = new List<Breakpoint>();
        await _browser.ObserveViewportAsync(viewport => Add(viewports, viewport));
        await _browser.ObserveBreakpointAsync(breakpoint => Add(breakpoints, breakpoint));

        await _browser.ResizeAsync(1300, 700);
        await _browser.ResizeAsync(700, 500);

        Assert.Equal([new(1280, 720), new(1300, 700), new(700, 500)], viewports);
        Assert.Equal([Breakpoint.Xl, Breakpoint.Sm], breakpoints);
    }

    [Fact]
    public async Task Resize_ShouldTellNoOne_WhenTheObservationIsDisposed()
    {
        var viewports = new List<Viewport>();
        var observation = await _browser.ObserveViewportAsync(viewport => Add(viewports, viewport));

        await observation.DisposeAsync();
        await _browser.ResizeAsync(700, 500);

        Assert.Equal([new Viewport(1280, 720)], viewports);
    }

    [Fact]
    public async Task SetMediaQuery_ShouldTellThatQuerysObserversOnlyOfAChange_WhenCalled()
    {
        var portrait = new List<bool>();
        var hover = new List<bool>();
        await _browser.ObserveMediaQueryAsync("(orientation: portrait)", matches => Add(portrait, matches));
        await _browser.ObserveMediaQueryAsync("(hover: none)", matches => Add(hover, matches));

        await _browser.SetMediaQueryAsync("(orientation: portrait)", true);
        await _browser.SetMediaQueryAsync("(orientation: portrait)", true);
        await _browser.SetMediaQueryAsync("(orientation: portrait)", false);

        Assert.Equal([false, true, false], portrait);
        Assert.Equal([false], hover);
    }

    [Fact]
    public async Task ObserveMediaQuery_ShouldReportTheMatchSetBefore_WhenTheQueryWasSet()
    {
        var reported = new List<bool>();
        await _browser.SetMediaQueryAsync("(hover: none)", true);

        await _browser.ObserveMediaQueryAsync("(hover: none)", matches => Add(reported, matches));

        Assert.Equal([true], reported);
    }

    [Fact]
    public async Task SetMediaQuery_ShouldTellNoOne_WhenTheObservationIsDisposed()
    {
        var reported = new List<bool>();
        var observation = await _browser.ObserveMediaQueryAsync("(hover: none)", matches => Add(reported, matches));

        await observation.DisposeAsync();
        await _browser.SetMediaQueryAsync("(hover: none)", true);

        Assert.Equal([false], reported);
    }


    private static Task Add<T>(List<T> list, T item)
    {
        list.Add(item);
        return Task.CompletedTask;
    }
}
