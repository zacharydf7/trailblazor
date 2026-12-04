using System.Text;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Testing;

/// <summary>Stands in for the browser in bUnit, where there is none. <c>AddTrailblazor()</c> registers it as the
/// <see cref="IBrowserService"/>; get it from <c>Services</c> to see what a component copied, downloaded, saved or
/// scrolled to, and to set what the browser answers.</summary>
public sealed class FakeBrowserService : IBrowserService
{
    private readonly List<string> _copied = [];
    private readonly List<BrowserFile> _downloads = [];
    private readonly List<BrowserFile> _saves = [];
    private readonly List<BrowserFile> _folderSaves = [];
    private readonly List<ScrollRequest> _scrolledTo = [];
    private readonly List<SelectorScrollRequest> _scrolledToSelectors = [];
    private readonly List<TopScrollRequest> _scrolledToTop = [];
    private int _scrollLocks;
    private readonly List<Func<Viewport, Task>> _viewportListeners = [];
    private readonly List<Func<Breakpoint, Task>> _breakpointListeners = [];
    private readonly Dictionary<string, bool> _mediaQueries = [];
    private readonly List<(string Query, Func<bool, Task> OnChange)> _mediaQueryListeners = [];

    /// <summary>The text copied to the clipboard, oldest first.</summary>
    public IReadOnlyList<string> Copied => _copied;

    /// <summary>Whether copying works, as it doesn't on an insecure page. When false, nothing is copied.</summary>
    public bool CanCopy { get; set; } = true;

    /// <summary>The files downloaded, oldest first.</summary>
    public IReadOnlyList<BrowserFile> Downloads => _downloads;

    /// <summary>The files saved, oldest first.</summary>
    public IReadOnlyList<BrowserFile> Saves => _saves;

    /// <summary>Whether the user cancels the save dialog. When true, nothing is saved.</summary>
    public bool CancelsSave { get; set; }

    /// <summary>The answer to <see cref="CanPickFolderAsync"/>. When false, <see cref="PickFolderAsync"/> returns
    /// null.</summary>
    public bool CanPickFolder { get; set; } = true;

    /// <summary>The name of the folder the user picks with <see cref="PickFolderAsync"/>, Exports unless set, or null
    /// to have the user cancel.</summary>
    public string? FolderName { get; set; } = "Exports";

    /// <summary>The files saved in a folder from <see cref="PickFolderAsync"/>, oldest first.</summary>
    public IReadOnlyList<BrowserFile> FolderSaves => _folderSaves;

    /// <summary>The answer to <see cref="CanPickColorAsync"/>.</summary>
    public bool CanPickColor { get; set; } = true;

    /// <summary>The color the user picks with the eyedropper, or null for a user who cancels.</summary>
    public string? PickedColor { get; set; }

    /// <summary>The elements scrolled into view and how, oldest first.</summary>
    public IReadOnlyList<ScrollRequest> ScrolledTo => _scrolledTo;

    /// <summary>The selectors scrolled to with <see cref="ScrollToAsync"/> and how, oldest first.</summary>
    public IReadOnlyList<SelectorScrollRequest> ScrolledToSelectors => _scrolledToSelectors;

    /// <summary>Decides whether a selector matches an element, which <see cref="ScrollToAsync"/> returns. Every
    /// selector matches unless set.</summary>
    public Func<string, bool> Matches { get; set; } = _ => true;

    /// <summary>The containers, or the page as null, scrolled to their top with <see cref="ScrollToTopAsync"/>, oldest
    /// first.</summary>
    public IReadOnlyList<TopScrollRequest> ScrolledToTop => _scrolledToTop;

    /// <summary>Whether a lock from <see cref="LockScrollAsync"/> is still held.</summary>
    public bool IsScrollLocked => _scrollLocks > 0;

    /// <summary>The browser's time zone, which <see cref="GetTimeZoneAsync"/> answers. Defaults to UTC.</summary>
    public TimeZoneInfo? TimeZone { get; set; } = TimeZoneInfo.Utc;

    /// <summary>The viewport, 1280 by 720 until <see cref="ResizeAsync"/> changes it.</summary>
    public Viewport Viewport { get; private set; } = new(1280, 720);

    /// <summary>Resizes the viewport and tells the observers, as the browser would. Call it through the rendered
    /// component's <c>InvokeAsync</c> when an observer renders.</summary>
    public async Task ResizeAsync(int width, int height)
    {
        var breakpoint = Viewport.Breakpoint;
        Viewport = new Viewport(width, height);
        foreach (var listener in _viewportListeners.ToArray())
        {
            await listener(Viewport);
        }

        if (Viewport.Breakpoint != breakpoint)
        {
            foreach (var listener in _breakpointListeners.ToArray())
            {
                await listener(Viewport.Breakpoint);
            }
        }
    }

    /// <summary>Sets whether a media query matches, and tells its observers when that changes, as the browser would.
    /// The query is compared as written, and doesn't match until set, whatever the viewport's size. Call it through
    /// the rendered component's <c>InvokeAsync</c> when an observer renders.</summary>
    public async Task SetMediaQueryAsync(string query, bool matches)
    {
        var changed = _mediaQueries.GetValueOrDefault(query) != matches;
        _mediaQueries[query] = matches;
        if (!changed)
        {
            return;
        }

        foreach (var (observed, listener) in _mediaQueryListeners.ToArray())
        {
            if (observed == query)
            {
                await listener(matches);
            }
        }
    }

    /// <inheritdoc />
    public Task<bool> CopyTextAsync(string text)
    {
        if (CanCopy)
        {
            _copied.Add(text);
        }

        return Task.FromResult(CanCopy);
    }

    /// <inheritdoc />
    public async Task DownloadAsync(Stream content, string fileName, string? contentType = null) =>
        _downloads.Add(await ReadAsync(content, fileName, contentType));

#pragma warning disable RS0027 // As on IBrowserService.
    /// <inheritdoc />
    public Task<bool> SaveAsync(Stream content, string fileName, string? contentType = null) =>
        SaveAsync(content, fileName, new SaveFileOptions { ContentType = contentType });
#pragma warning restore RS0027

    /// <inheritdoc />
    public async Task<bool> SaveAsync(Stream content, string fileName, SaveFileOptions options)
    {
        if (CancelsSave)
        {
            return false;
        }

        _saves.Add(await ReadAsync(content, fileName, options.ContentType) with { Options = options });
        return true;
    }

    /// <inheritdoc />
    public Task<bool> CanPickFolderAsync() => Task.FromResult(CanPickFolder);

    /// <inheritdoc />
    public Task<IBrowserFolder?> PickFolderAsync() => Task.FromResult<IBrowserFolder?>(
        CanPickFolder && FolderName is not null ? new Folder(FolderName, _folderSaves) : null);

    /// <inheritdoc />
    public Task<bool> CanPickColorAsync() => Task.FromResult(CanPickColor);

    /// <inheritdoc />
    public Task<string?> PickColorAsync() => Task.FromResult(CanPickColor ? PickedColor : null);

    /// <inheritdoc />
    public Task ScrollIntoViewAsync(ElementReference element, ScrollAlignment alignment = ScrollAlignment.Nearest,
        bool smooth = false)
    {
        _scrolledTo.Add(new ScrollRequest(element, alignment, smooth));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> ScrollToAsync(string selector, ScrollAlignment alignment = ScrollAlignment.Start,
        bool smooth = false)
    {
        _scrolledToSelectors.Add(new SelectorScrollRequest(selector, alignment, smooth));
        return Task.FromResult(Matches(selector));
    }

    /// <inheritdoc />
    public Task ScrollToTopAsync(ElementReference? container = null, bool smooth = false)
    {
        _scrolledToTop.Add(new TopScrollRequest(container, smooth));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IAsyncDisposable> LockScrollAsync()
    {
        _scrollLocks++;
        var held = true;
        return Task.FromResult<IAsyncDisposable>(new Observation(() =>
        {
            if (held)
            {
                _scrollLocks--;
                held = false;
            }
        }));
    }

    /// <inheritdoc />
    public Task<TimeZoneInfo?> GetTimeZoneAsync() => Task.FromResult<TimeZoneInfo?>(TimeZone);

    /// <inheritdoc />
    public Task<Viewport> GetViewportAsync() => Task.FromResult(Viewport);

    /// <inheritdoc />
    public async Task<IAsyncDisposable> ObserveViewportAsync(Func<Viewport, Task> onChange)
    {
        _viewportListeners.Add(onChange);
        await onChange(Viewport);
        return new Observation(() => _viewportListeners.Remove(onChange));
    }

    /// <inheritdoc />
    public async Task<IAsyncDisposable> ObserveBreakpointAsync(Func<Breakpoint, Task> onChange)
    {
        _breakpointListeners.Add(onChange);
        await onChange(Viewport.Breakpoint);
        return new Observation(() => _breakpointListeners.Remove(onChange));
    }

    /// <inheritdoc />
    public async Task<IAsyncDisposable> ObserveMediaQueryAsync(string query, Func<bool, Task> onChange)
    {
        var listener = (query, onChange);
        _mediaQueryListeners.Add(listener);
        await onChange(_mediaQueries.GetValueOrDefault(query));
        return new Observation(() => _mediaQueryListeners.Remove(listener));
    }

    private static async Task<BrowserFile> ReadAsync(Stream content, string fileName, string? contentType)
    {
        using var bytes = new MemoryStream();
        await content.CopyToAsync(bytes);
        return new BrowserFile(fileName, contentType, bytes.ToArray());
    }

    private sealed class Folder(string name, List<BrowserFile> saves) : IBrowserFolder
    {
        public string Name => name;

        public async Task SaveAsync(Stream content, string fileName)
        {
            FolderFileName.Check(fileName);
            saves.Add(await ReadAsync(content, fileName, contentType: null));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class Observation(Action stop) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            stop();
            return ValueTask.CompletedTask;
        }
    }
}

/// <summary>An element a component scrolled into view through <see cref="FakeBrowserService"/>, and how.</summary>
public sealed record ScrollRequest(ElementReference Element, ScrollAlignment Alignment, bool Smooth);

/// <summary>A selector a component scrolled to through <see cref="FakeBrowserService"/>, and how.</summary>
public sealed record SelectorScrollRequest(string Selector, ScrollAlignment Alignment, bool Smooth);

/// <summary>A container, or the page as null, that a component scrolled to its top through
/// <see cref="FakeBrowserService"/>, and how.</summary>
public sealed record TopScrollRequest(ElementReference? Container, bool Smooth);

/// <summary>A file a component downloaded or saved through <see cref="FakeBrowserService"/>.</summary>
public sealed record BrowserFile(string FileName, string? ContentType, byte[] Content)
{
    /// <summary>The content read as UTF-8 text.</summary>
    public string Text => Encoding.UTF8.GetString(Content);

    /// <summary>What a save offered in the save dialog, or null for a download or a file saved in a folder.
    /// </summary>
    public SaveFileOptions? Options { get; init; }
}
