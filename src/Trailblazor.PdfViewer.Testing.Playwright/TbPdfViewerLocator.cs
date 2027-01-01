using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Trailblazor.PdfViewer.Testing.Playwright;

/// <summary>
/// Finds and drives one PDF viewer through its test contract. Rectangles and distances are in the coordinates the
/// viewer's regions use, the same values the application receives, so tests work at any zoom, rotation or viewport.
/// Pointer actions use the real mouse. They first scroll what they press into view, then wait until the point they
/// press is really over their target.
/// </summary>
public sealed class TbPdfViewerLocator
{
    /// <summary>The page's only viewer.</summary>
    public TbPdfViewerLocator(IPage page) : this(page.Locator("tb-pdf-viewer"))
    {
    }

    /// <summary>The viewer the locator finds, for a page with more than one.</summary>
    public TbPdfViewerLocator(ILocator host)
    {
        Host = host;
    }

    /// <summary>The <c>tb-pdf-viewer</c> element.</summary>
    public ILocator Host { get; }

    /// <summary>
    /// The page element with this number. In the continuous layout every page has one, which holds the page's canvas,
    /// text and regions only while the page is mounted, near the view. In the single-page layout only the page shown
    /// has one.
    /// </summary>
    public ILocator Page(int number) => Host.Locator($".tb-pdf-page[data-page-number=\"{number}\"]");

    /// <summary>The region with this ID, decorative or not, while its page is mounted.</summary>
    public ILocator Region(string id) => Host.Locator($"[data-region-id={CssString(id)}]");

    /// <summary>
    /// The regions on the mounted pages, hidden ones included, optionally only those of one kind. Decorative regions
    /// and drafts aren't included; <see cref="DecorativeRegions"/> finds decorative ones.
    /// </summary>
    public ILocator Regions(string? kind = null) => kind is null
        ? Host.Locator("[data-region-id]:not([data-decorative])")
        : Host.Locator($"[data-region-id][data-region-kind={CssString(kind)}]:not([data-decorative])");

    /// <summary>The decorative regions on the mounted pages.</summary>
    public ILocator DecorativeRegions => Host.Locator("[data-region-id][data-decorative]");

    /// <summary>The drawn regions on the mounted pages that are still drafts.</summary>
    public ILocator Drafts => Host.Locator("[data-draft-id]");

    /// <summary>The selected regions on the mounted pages.</summary>
    public ILocator Selected => Host.Locator("[data-region-id][aria-selected=\"true\"]");

    /// <summary>
    /// The highlights of the search's matches on the mounted pages. A match that spans runs of text has one for each.
    /// </summary>
    public ILocator Matches => Host.Locator("[data-match-index]");

    /// <summary>The highlights of the current match, while its page is mounted.</summary>
    public ILocator CurrentMatch => Host.Locator("[data-match-index][data-current]");

    /// <summary>
    /// Waits until the document is open and a page is rendered with its text ready: the given page, or else whichever
    /// page is current once the document is open. Right after choosing a new document, the old one still counts as
    /// open until the new one starts loading, so first wait on something only the new document has, such as its
    /// <c>data-page-count</c>, or else pass a page the old document doesn't have mounted.
    /// </summary>
    public async Task WaitForReadyAsync(int? page = null)
    {
        await Expect(Host).ToHaveAttributeAsync("data-document-state", "ready");
        var pageElement = Page(page ?? await CurrentPageAsync());
        await Expect(pageElement).ToHaveAttributeAsync("data-page-state", "rendered");
        await Expect(pageElement).ToHaveAttributeAsync("data-text-state", "ready");
    }

    /// <summary>
    /// Waits until the viewer has switched to the tool and, when a kind is given, until the draw tool gives its regions
    /// that kind. Switching tools from .NET goes through the circuit, so wait for this before a gesture that needs the
    /// tool.
    /// </summary>
    public async Task WaitForToolAsync(PdfTool tool, string? kind = null)
    {
        await Expect(Host).ToHaveAttributeAsync("data-tool", JsonSerializer.SerializeToElement(tool).GetString()!);
        if (kind is not null)
        {
            await Expect(Host).ToHaveAttributeAsync("data-tool-kind", kind);
        }
    }

    /// <summary>
    /// Runs an action and waits until the viewer has recorded a region change after it, such as one made by a button
    /// in the application that changes regions over the circuit. Returns the change's sequence number. The application
    /// hears of a change shortly after the viewer records it, so check what it did with a retrying assertion.
    /// </summary>
    public async Task<int> RunAndWaitForChangeAsync(Func<Task> action)
    {
        var before = await LastChangeAsync();
        await action();
        await Expect(Host).Not.ToHaveAttributeAsync("data-last-change", before.ToString(CultureInfo.InvariantCulture));
        return await LastChangeAsync();
    }

    /// <summary>
    /// Runs an action that searches or moves between matches, such as a click on the application's find button, and
    /// waits until the viewer has reported the outcome. Returns where the search then stands, or null when there's none.
    /// </summary>
    public async Task<PdfSearchResult?> RunAndWaitForSearchAsync(Func<Task> action)
    {
        var before = await Host.GetAttributeAsync("data-search-changes");
        await action();
        await Expect(Host).Not.ToHaveAttributeAsync("data-search-changes", before ?? "0");
        return await SearchResultAsync();
    }

    /// <summary>
    /// Where the search stands, or null when there's no search. Waits first until no search is still reading the pages,
    /// but not for a search that hasn't reached the browser yet: start one with
    /// <see cref="RunAndWaitForSearchAsync"/> to wait for it.
    /// </summary>
    public async Task<PdfSearchResult?> SearchResultAsync()
    {
        await Expect(Host).Not.ToHaveAttributeAsync("data-search-state", "pending");
        var values = await Host.EvaluateAsync<JsonElement?>(
            "host => host.searchResult && [host.searchResult.query, host.searchResult.index, host.searchResult.total, " +
            "host.searchResult.page]");
        if (values is not { ValueKind: JsonValueKind.Array } result)
        {
            return null;
        }
        var page = result[3];
        return new PdfSearchResult(result[0].GetString()!, result[1].GetInt32(), result[2].GetInt32(),
            page.ValueKind == JsonValueKind.Null ? null : page.GetInt32());
    }

    /// <summary>The region's rectangle, read from the page without rounding or culture-dependent parsing.</summary>
    public async Task<PageRect> PageRectAsync(string id)
    {
        var value = await Region(id).GetAttributeAsync("data-page-rect")
            ?? throw new InvalidOperationException($"Region '{id}' has no data-page-rect attribute.");
        var parts = value.Split(',').Select(part => double.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        return new PageRect(parts[0], parts[1], parts[2], parts[3]);
    }

    /// <summary>
    /// Draws a rectangle with the real mouse, from its top-left corner to its bottom-right corner, on the given page or
    /// else the current one. Waits first until the draw tool is chosen and the viewer isn't read-only. Throws if the
    /// top-left corner is on a region, because a press there selects or moves the region unless
    /// <c>DrawOverRegions</c> is on.
    /// </summary>
    public async Task DrawAsync(PageRect rect, int? page = null)
    {
        await WaitForToolAsync(PdfTool.DrawRectangle);
        await Expect(Host).ToHaveAttributeAsync("data-readonly", "false");
        var pageNumber = page ?? await CurrentPageAsync();
        await ScrollIntoViewAsync(pageNumber, rect);
        var start = await PageToClientAsync(pageNumber, rect.X, rect.Y);
        var end = await PageToClientAsync(pageNumber, rect.X + rect.Width, rect.Y + rect.Height);
        await WaitForPointerTargetAsync(Page(pageNumber), start.X, start.Y);
        var pressed = await Host.Page.EvaluateAsync<string?>(
            """
            ({ x, y }) => document.elementFromPoint(x, y)?.closest("[data-region-id]")?.getAttribute("data-region-id")
              ?? null
            """, new { x = start.X, y = start.Y });
        if (pressed is not null)
        {
            throw new InvalidOperationException(
                $"The draw starts on region \"{pressed}\", which catches the press, so the user would select or " +
                "move it rather than draw. Start on empty page area, or turn on PdfViewerOptions.DrawOverRegions.");
        }
        await DragAsync(start, end);
    }

    /// <summary>
    /// Drags a region with the real mouse by a distance in the coordinates regions use, so its rectangle moves by that
    /// much at any zoom or rotation. The region must be able to catch the pointer. Throws at once if its page isn't
    /// mounted.
    /// </summary>
    public async Task DragRegionByAsync(string id, double deltaX, double deltaY)
    {
        var pageNumber = await PageOfRegionAsync(id);
        var rect = await PageRectAsync(id);
        var moved = rect with { X = rect.X + deltaX, Y = rect.Y + deltaY };
        var left = Math.Min(rect.X, moved.X);
        var top = Math.Min(rect.Y, moved.Y);
        await ScrollIntoViewAsync(pageNumber,
            new PageRect(left, top, Math.Abs(deltaX) + rect.Width, Math.Abs(deltaY) + rect.Height));
        var from = await PressPointAsync(id);
        var origin = await PageToClientAsync(pageNumber, 0, 0);
        var offset = await PageToClientAsync(pageNumber, deltaX, deltaY);
        await DragAsync(from, (from.X + offset.X - origin.X, from.Y + offset.Y - origin.Y));
    }

    /// <summary>
    /// Clicks a region with the real mouse where it catches the pointer: at its center when that reaches it, as it
    /// does for a selected region with the select tool, and otherwise just inside its edge, clear of the resize
    /// handles, which also works with the border hit area. Throws at once if the region is on a page that isn't
    /// mounted. Unless <see cref="PdfViewerOptions.ClickEditing"/> is off, a click on a region that's already selected
    /// picks it up, and the next click on the page moves it there; press Escape to let it go.
    /// </summary>
    public async Task ClickRegionAsync(string id)
    {
        await ScrollIntoViewAsync(await PageOfRegionAsync(id), await PageRectAsync(id));
        var point = await PressPointAsync(id);
        var (x, y) = MousePoint(point.X, point.Y);
        await Host.Page.Mouse.ClickAsync(x, y);
    }

    /// <summary>
    /// Resizes a region with the real mouse to the rectangle given, in the coordinates regions use, at any zoom or
    /// rotation, by dragging its corner handles. Each drag is one change, as it is for a user, so the application can
    /// hear of two or three. The region must be the only selected region, with the select tool active, and must not be
    /// locked or read-only, since only then does it have handles. Throws at once without handles, or if the region's
    /// page isn't mounted.
    /// </summary>
    public async Task ResizeRegionAsync(string id, PageRect rect)
    {
        var pageNumber = await PageOfRegionAsync(id);
        if (await Host.Locator($"[data-handle-for={CssString(id)}]").CountAsync() == 0)
        {
            throw new InvalidOperationException(
                $"Region '{id}' has no resize handles. A region has them only while it's the only selected region, " +
                "with the select tool active, and isn't locked or read-only.");
        }
        var before = await PageRectAsync(id);
        var left = Math.Min(before.X, rect.X);
        var top = Math.Min(before.Y, rect.Y);
        await ScrollIntoViewAsync(pageNumber, new PageRect(left, top,
            Math.Max(before.X + before.Width, rect.X + rect.Width) - left,
            Math.Max(before.Y + before.Height, rect.Y + rect.Height) - top));
        // Handles are named by where they show, and a rotated page shows any corner of the rectangle at the top left.
        var first = await PageToClientAsync(pageNumber, rect.X, rect.Y);
        var second = await PageToClientAsync(pageNumber, rect.X + rect.Width, rect.Y + rect.Height);
        var (screenLeft, screenTop) = (Math.Min(first.X, second.X), Math.Min(first.Y, second.Y));
        var (screenRight, screenBottom) = (Math.Max(first.X, second.X), Math.Max(first.Y, second.Y));
        // The viewer stops an edge at the one opposite, so the region grows first when its new corner is past the old.
        var shown = (await Region(id).BoundingBoxAsync())!;
        if (screenLeft > shown.X + shown.Width || screenTop > shown.Y + shown.Height)
        {
            await DragHandleAsync(id, "se", Math.Max(screenRight, shown.X + shown.Width),
                Math.Max(screenBottom, shown.Y + shown.Height));
        }
        await DragHandleAsync(id, "nw", screenLeft, screenTop);
        await DragHandleAsync(id, "se", screenRight, screenBottom);
    }

    /// <summary>
    /// Focuses a region and presses Delete, as a keyboard user does. With keyboard editing off, or on a locked region,
    /// nothing is deleted and it doesn't throw; wrap it in <see cref="RunAndWaitForChangeAsync"/> to wait for the
    /// change to reach .NET. Throws at once if the region's page isn't mounted.
    /// </summary>
    public async Task PressDeleteKeyAsync(string id)
    {
        await PageOfRegionAsync(id);
        await Region(id).PressAsync("Delete");
    }

    /// <summary>
    /// Focuses a region and presses Enter, which selects it, as a keyboard user does. It works with the draw tool too,
    /// even while <see cref="PdfViewerOptions.DrawOverRegions"/> keeps a click from selecting. Throws at once if the
    /// region's page isn't mounted.
    /// </summary>
    public async Task PressSelectKeyAsync(string id)
    {
        await PageOfRegionAsync(id);
        await Region(id).PressAsync("Enter");
    }

    /// <summary>
    /// Scrolls the viewer, as the user does, until a page's top is at the top of the view, then waits until the page
    /// is current and ready. In a spread, the page beside it may be the current one instead. Throws at once in the
    /// single-page layout, which doesn't scroll between pages, and when the page's top can't reach the top of the view,
    /// as for the last page when two pages fit in it.
    /// </summary>
    public async Task ScrollToPageAsync(int page)
    {
        if (await Host.GetAttributeAsync("data-layout") == "single-page")
        {
            throw new InvalidOperationException(
                "The single-page layout doesn't scroll between pages. Turn pages through the application instead.");
        }
        // The page becomes current only once its top reaches the view's, which the end of the document can prevent.
        var outcome = await Host.EvaluateAsync<string>(
            """
            (host, page) => {
              const viewport = host.querySelector(".tb-pdf-viewport");
              const element = host.querySelector(`.tb-pdf-page[data-page-number="${page}"]`);
              if (!element) return "missing";
              if (host.currentPage === page) return "current";
              viewport.scrollTop += element.getBoundingClientRect().top - viewport.getBoundingClientRect().top;
              const gap = element.getBoundingClientRect().top - viewport.getBoundingClientRect().top;
              return Math.abs(gap) <= 1 ? "reached" : "unreachable";
            }
            """, page);
        if (outcome == "missing")
        {
            throw new InvalidOperationException($"The document has no page {page}.");
        }
        if (outcome == "unreachable")
        {
            throw new InvalidOperationException(
                $"Page {page} can't reach the top of the view at this zoom, so scrolling doesn't make it current. " +
                "Turn to it through the application or the element's goToPage instead.");
        }
        var row = await Page(page).EvaluateAsync<string[]>(
            "page => [...(page.closest('.tb-pdf-spread')?.children ?? [page])].map(each => each.dataset.pageNumber)");
        await Expect(Host).ToHaveAttributeAsync("data-current-page", new Regex($"^({string.Join('|', row)})$"));
        await WaitForReadyAsync(page);
    }

    /// <summary>
    /// Moves the mouse to a point in the browser viewport and waits until the topmost element there is the target or
    /// inside it, for a gesture with the real mouse that the locator has no method for, such as dragging an edge handle
    /// alone. The pointer methods do this because a tooltip or dialog can cover the target for a moment, and a
    /// tooltip shown while the mouse is over its button stays until the mouse leaves. A point outside the browser
    /// viewport never reaches anything, so scroll the target into view first.
    /// </summary>
    public Task WaitForPointerTargetAsync(ILocator target, double x, double y) =>
        WaitForReachingPointAsync(target, [[x, y]], $"at ({x:0.#}, {y:0.#})");

    /// <summary>
    /// The rectangle a run of the page's own text takes up, in the coordinates regions use, read from the text layer
    /// once it's ready. The text must be within one run, as pdf.js extracted it. Use it to draw around or find text.
    /// </summary>
    public async Task<PageRect> TextRectAsync(string text, int? page = null)
    {
        var pageNumber = page ?? await CurrentPageAsync();
        await Expect(Page(pageNumber)).ToHaveAttributeAsync("data-text-state", "ready");
        var values = await Host.EvaluateAsync<double[]?>(
            """
            (host, [pageNumber, text]) => {
              const layer = host.querySelector(`.tb-pdf-page[data-page-number="${pageNumber}"] .textLayer`);
              const walker = document.createTreeWalker(layer, NodeFilter.SHOW_TEXT);
              for (let node = walker.nextNode(); node !== null; node = walker.nextNode()) {
                const start = node.data.indexOf(text);
                if (start < 0) continue;
                const range = document.createRange();
                range.setStart(node, start);
                range.setEnd(node, start + text.length);
                const box = range.getBoundingClientRect();
                const corners = [[box.left, box.top], [box.right, box.bottom]]
                  .map(([x, y]) => host.clientToPage(pageNumber, { x, y }));
                const xs = corners.map(({ x }) => x);
                const ys = corners.map(({ y }) => y);
                const left = Math.min(...xs);
                const top = Math.min(...ys);
                return [left, top, Math.max(...xs) - left, Math.max(...ys) - top];
              }
              return null;
            }
            """, new object[] { pageNumber, text });
        if (values is null)
        {
            throw new InvalidOperationException($"Page {pageNumber} has no run of text containing '{text}'.");
        }
        return new PageRect(values[0], values[1], values[2], values[3]);
    }

    private async Task<int> CurrentPageAsync()
    {
        var value = await Host.GetAttributeAsync("data-current-page")
            ?? throw new InvalidOperationException("The viewer has no document open.");
        return int.Parse(value, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The number of the page a region is shown on. Once the viewer is idle, a gesture on a region whose page isn't
    /// mounted fails at once, as in the fake. While a page is still mounting, and for a region the viewer doesn't have
    /// yet, the locator waits.
    /// </summary>
    private async Task<int> PageOfRegionAsync(string id)
    {
        var unmounted = await Host.EvaluateAsync<int[]?>(
            """
            (host, id) => {
              const region = host.getRegion(id);
              const shown = host.querySelector(`[data-region-id="${CSS.escape(id)}"]`);
              return region && region.page !== null && !shown && !host.hasAttribute("data-busy")
                ? [region.page, host.currentPage] : null;
            }
            """, id);
        if (unmounted is [var page, var current])
        {
            var where = await Host.GetAttributeAsync("data-layout") == "single-page"
                ? $"but page {current} is displayed. Turn to it first, through the application or"
                : $"which isn't mounted while page {current} is current. Bring it into view first, through the " +
                    "application, ScrollToPageAsync or";
            throw new InvalidOperationException(
                $"Region '{id}' is on page {page}, {where} the element's scrollRegionIntoView.");
        }
        return await Region(id)
            .EvaluateAsync<int>("region => Number(region.closest('.tb-pdf-page').dataset.pageNumber)");
    }

    private async Task<int> LastChangeAsync() =>
        int.Parse((await Host.GetAttributeAsync("data-last-change"))!, CultureInfo.InvariantCulture);

    private async Task<(double X, double Y)> PageToClientAsync(int pageNumber, double x, double y)
    {
        var point = await Host.EvaluateAsync<double[]?>(
            "(host, [page, x, y]) => { const p = host.pageToClient(page, { x, y }); return p && [p.x, p.y]; }",
            new object[] { pageNumber, x, y });
        return point is null
            ? throw new InvalidOperationException(
                $"Page {pageNumber} isn't mounted. Bring it into view first, through the application or the " +
                "element's goToPage.")
            : (point[0], point[1]);
    }

    /// <summary>
    /// Scrolls the viewer into the browser window, and then scrolls within it so that an area of a mounted page is in
    /// the part of the viewer the browser shows, centering it when it isn't already there. A real mouse can't press
    /// what's scrolled out of sight.
    /// </summary>
    private async Task ScrollIntoViewAsync(int pageNumber, PageRect area)
    {
        await Host.ScrollIntoViewIfNeededAsync();
        await Host.EvaluateAsync(
            """
            (host, [page, x, y, width, height]) => {
              const corners = [host.pageToClient(page, { x, y }), host.pageToClient(page, { x: x + width, y: y + height })];
              if (corners[0] === undefined) return;
              const viewport = host.querySelector(".tb-pdf-viewport");
              const box = viewport.getBoundingClientRect();
              const visible = {
                left: Math.max(box.left, 0), top: Math.max(box.top, 0),
                right: Math.min(box.left + viewport.clientWidth, innerWidth),
                bottom: Math.min(box.top + viewport.clientHeight, innerHeight),
              };
              const xs = corners.map((point) => point.x);
              const ys = corners.map((point) => point.y);
              const [left, right, top, bottom] = [Math.min(...xs), Math.max(...xs), Math.min(...ys), Math.max(...ys)];
              if (left >= visible.left && right <= visible.right && top >= visible.top && bottom <= visible.bottom) return;
              viewport.scrollBy((left + right - visible.left - visible.right) / 2,
                (top + bottom - visible.top - visible.bottom) / 2);
            }
            """, new object[] { pageNumber, area.X, area.Y, area.Width, area.Height });
    }

    /// <summary>
    /// Where the region catches the pointer and a press starts no resize. Tries its center, then points just inside its
    /// left and top edges a quarter of the way along, clear of the resize handles, and waits until one of them reaches
    /// the region, as <see cref="WaitForPointerTargetAsync"/> does for one point. The mouse moves onto the region
    /// first, so a tooltip over a button it just left goes away. See <see cref="ClickRegionAsync"/>.
    /// </summary>
    private async Task<(double X, double Y)> PressPointAsync(string id)
    {
        var target = Region(id);
        var box = await target.BoundingBoxAsync()
            ?? throw new InvalidOperationException($"Region '{id}' isn't shown.");
        double[][] points =
        [
            [box.X + box.Width / 2, box.Y + box.Height / 2], [box.X + 1, box.Y + box.Height / 4],
            [box.X + box.Width / 4, box.Y + 1],
        ];
        return await WaitForReachingPointAsync(target, points, "at its center or just inside its edge");
    }

    /// <summary>
    /// Moves the mouse to the first point and waits until the topmost element at one of the points is the target or
    /// inside it, then returns the first such point. <paramref name="where"/> says where the target was tried, for the
    /// timeout's message.
    /// </summary>
    private async Task<(double X, double Y)> WaitForReachingPointAsync(ILocator target, double[][] points,
        string where)
    {
        var (x, y) = MousePoint(points[0][0], points[0][1]);
        await Host.Page.Mouse.MoveAsync(x, y);
        await using var element = await target.ElementHandleAsync();
        try
        {
            var reached = await Host.Page.WaitForFunctionAsync(
                """
                ({ target, points }) => points.find(([x, y]) => {
                  const hit = document.elementFromPoint(x, y);
                  return hit !== null && target.contains(hit);
                }) ?? null
                """, new { target = element, points });
            var point = await reached.JsonValueAsync<double[]>();
            return (point[0], point[1]);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException(
                $"The pointer never reached {target} {where}. Something may cover it, or the active tool or " +
                "read-only mode may keep it from catching the pointer.", exception);
        }
    }

    // A handle can sit off its corner, so the drag ends offset by the same amount to put the corner on the point.
    private async Task DragHandleAsync(string id, string handle, double x, double y)
    {
        var target = Host.Locator($"[data-handle-for={CssString(id)}][data-handle={CssString(handle)}]");
        var box = await target.BoundingBoxAsync()
            ?? throw new InvalidOperationException($"Region '{id}' has no {handle} handle shown.");
        var region = (await Region(id).BoundingBoxAsync())!;
        var corner = (X: handle.Contains('w') ? region.X : region.X + region.Width,
            Y: handle.Contains('n') ? region.Y : region.Y + region.Height);
        var from = (X: box.X + box.Width / 2, Y: box.Y + box.Height / 2);
        await WaitForPointerTargetAsync(target, from.X, from.Y);
        await DragAsync(from, (x + from.X - corner.X, y + from.Y - corner.Y));
    }

    private async Task DragAsync((double X, double Y) from, (double X, double Y) to)
    {
        var mouse = Host.Page.Mouse;
        var start = MousePoint(from.X, from.Y);
        var end = MousePoint(to.X, to.Y);
        await mouse.MoveAsync(start.X, start.Y);
        await mouse.DownAsync();
        await mouse.MoveAsync(end.X, end.Y, new() { Steps = 5 });
        await mouse.UpAsync();
    }

    /// <summary>
    /// Where to aim the mouse for a point in the browser viewport. Firefox and WebKit drop the fraction of a mouse
    /// position, so the point is shifted half a pixel first, which makes it land on the nearest whole pixel instead of
    /// up to a pixel short.
    /// </summary>
    private (float X, float Y) MousePoint(double x, double y) =>
        Host.Page.Context.Browser?.BrowserType.Name is "firefox" or "webkit"
            ? ((float)(x + 0.5), (float)(y + 0.5))
            : ((float)x, (float)y);

    /// <summary>A CSS string literal, so any ID or kind can go in an attribute selector.</summary>
    private static string CssString(string value) => $"\"{value.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";
}
