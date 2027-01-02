using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbVirtualListTests : BunitContext
{
    private static readonly string[] Trails = ["Pine", "Cedar", "Eagle"];
    private readonly BunitJSModuleInterop _module;

    public TbVirtualListTests()
    {
        this.AddTrailblazor();
        _module = JSInterop.SetupModule("./_content/Trailblazor/virtual-list.js");
        _module.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<TbVirtualList<string>> RenderList(
        Action<ComponentParameterCollectionBuilder<TbVirtualList<string>>> configure) =>
        Render<TbVirtualList<string>>(parameters =>
        {
            parameters.Add(list => list.AriaLabel, "Trail reports")
                .Add(list => list.ChildContent, trail => builder => builder.AddContent(0, trail));
            configure(parameters);
        });

    [Fact]
    public void PageProvider_ShouldCountTheItems_WhenThePageItAskedForSaysNoMoreFollow()
    {
        var cut = RenderList(parameters => parameters.Add(list => list.PageProvider,
            request => ValueTask.FromResult(new VirtualListPage<string>(
                [.. Trails.Skip(request.StartIndex).Take(request.Count)], request.StartIndex + request.Count < 3))));

        cut.WaitForAssertion(() => Assert.Equal(["3", "3", "3"],
            cut.FindAll("[data-part=item]").Select(item => item.GetAttribute("aria-setsize"))));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TryGetItem_ShouldFindTheItemOfAContextKey_WhenTheListHasAKeySelector(bool provider)
    {
        var cut = RenderList(parameters =>
        {
            parameters.Add(list => list.KeySelector, trail => trail);
            if (provider)
            {
                parameters.Add(list => list.ItemsProvider, request => ValueTask.FromResult(
                    new ItemsProviderResult<string>(Trails.Skip(request.StartIndex).Take(request.Count),
                        Trails.Length)));
            }
            else
            {
                parameters.Add(list => list.Items, Trails);
            }
        });

        cut.WaitForAssertion(() => Assert.Equal(Trails, cut.FindAll("[data-part=item]")
            .Select(item => cut.Instance.TryGetItem(item.GetAttribute("data-context-key"), out var trail)
                ? trail : null)));
        Assert.False(cut.Instance.TryGetItem("Oak", out _));
        Assert.False(cut.Instance.TryGetItem(null, out _));
    }

    [Fact]
    public void Items_ShouldKeepWhatTheyHold_WhenAnotherIsAddedAboveThem()
    {
        var cut = RenderList(parameters => parameters.Add(list => list.Items, Trails)
            .Add(list => list.KeySelector, trail => trail)
            .Add(list => list.ChildContent, trail => builder =>
            {
                builder.OpenComponent<ReplyBox>(0);
                builder.AddAttribute(1, nameof(ReplyBox.Trail), trail);
                builder.CloseComponent();
            }));
        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindComponents<ReplyBox>().Count));
        cut.FindComponents<ReplyBox>()[1].Instance.Draft = "Is the gate open?";

        cut.Render(parameters => parameters.Add(list => list.Items, ["Oak", .. Trails]));

        cut.WaitForAssertion(() => Assert.Equal(
            [("Oak", ""), ("Pine", ""), ("Cedar", "Is the gate open?"), ("Eagle", "")],
            cut.FindComponents<ReplyBox>().Select(box => (box.Instance.Trail, box.Instance.Draft))));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Render_ShouldShowEveryItem_WhenTwoHaveTheSameKey(bool interactive)
    {
        if (!interactive)
        {
            SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        }

        var cut = RenderList(parameters => parameters.Add(list => list.Items, ["Pine", "Cedar", "Pine", "Pine"])
            .Add(list => list.KeySelector, trail => trail));

        cut.WaitForAssertion(() => Assert.Equal(["Pine", "Cedar", "Pine", "Pine"],
            cut.FindAll("[data-part=item]").Select(item => item.TextContent.Trim())));
    }

    [Fact]
    public void TryGetItem_ShouldAskForAKeySelector_WhenTheListHasNone()
    {
        var cut = RenderList(parameters => parameters.Add(list => list.Items, Trails));

        Assert.All(cut.FindAll("[data-part=item]"), item => Assert.False(item.HasAttribute("data-context-key")));
        var error = Assert.Throws<InvalidOperationException>(() => cut.Instance.TryGetItem("Pine", out _));
        Assert.Equal("TbVirtualList.TryGetItem needs a KeySelector, which gives the list's items their keys.",
            error.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Load_ShouldBeTracedAndTimedWithTheItemsThatCameBack_WhenTheListHasATelemetryName(bool pages)
    {
        using var telemetry = this.CollectTelemetry();

        var cut = RenderList(parameters =>
        {
            parameters.Add(list => list.TelemetryName, "trail-reports");
            if (pages)
            {
                parameters.Add(list => list.PageProvider, request => ValueTask.FromResult(
                    new VirtualListPage<string>([.. Trails.Skip(request.StartIndex).Take(request.Count)], false)));
            }
            else
            {
                parameters.Add(list => list.ItemsProvider, request => ValueTask.FromResult(
                    new ItemsProviderResult<string>(Trails.Skip(request.StartIndex).Take(request.Count),
                        Trails.Length)));
            }
        });

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("[data-part=item]").Count));
        Assert.Equal("succeeded", Assert.Single(telemetry.Loads("trail-reports", "load")).Outcome);
        Assert.Equal(3, Assert.Single(telemetry.Spans("trail-reports")).GetTagItem("trailblazor.items"));
    }

    [Fact]
    public void PageProvider_ShouldCountTraceAndTimeTheFailedLoad_WhenItThrows()
    {
        using var telemetry = this.CollectTelemetry();

        var cut = RenderList(parameters => parameters.Add(list => list.TelemetryName, "trail-reports")
            .Add(list => list.PageProvider,
                _ => ValueTask.FromException<VirtualListPage<string>>(new IOException("Down"))));

        cut.WaitForElement("[data-part=failed]");
        Assert.Equal("System.IO.IOException", Assert.Single(telemetry.Failed("trail-reports", "load")).ErrorType);
        Assert.Equal("failed", Assert.Single(telemetry.Loads("trail-reports", "load")).Outcome);
        Assert.Equal("failed", Assert.Single(telemetry.Spans("trail-reports")).GetTagItem("trailblazor.outcome"));
    }

    [Fact]
    public async Task ItemsProvider_ShouldKeepItsItemsAndOfferToTryAgain_WhenALaterLoadFails()
    {
        var failures = new List<Exception>();
        var fails = false;
        var cut = RenderList(parameters => parameters.Add(list => list.OnLoadFailed, failures.Add)
            .Add(list => list.ItemsProvider, (ItemsProviderDelegate<string>)(request => fails
                ? throw new IOException("Down")
                : ValueTask.FromResult(new ItemsProviderResult<string>(
                    Trails.Skip(request.StartIndex).Take(request.Count), Trails.Length)))));
        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("[data-part=item]").Count));

        fails = true;
        await cut.InvokeAsync(cut.Instance.RefreshDataAsync);
        cut.Render();

        Assert.Equal("Down", Assert.Single(failures).Message);
        Assert.Equal("Couldn't load the items.", cut.Find("[data-part=failed] > span").TextContent);
        Assert.Equal(3, cut.FindAll("[data-part=item]").Count);
        Assert.Equal(("group", "false"),
            (cut.Find("[data-part=feed]").GetAttribute("role"), cut.Find("[data-part=feed]").GetAttribute("aria-busy")));

        fails = false;
        await cut.Find("[data-part=retry]").ClickAsync(new());

        Assert.Empty(cut.FindAll("[data-part=failed]"));
        Assert.Equal("feed", cut.Find("[data-part=feed]").GetAttribute("role"));
    }

    [Fact]
    public void Items_ShouldDropTheFailure_WhenTheAppStopsUsingItsProvider()
    {
        var cut = RenderList(parameters => parameters.Add(list => list.PageProvider,
            _ => ValueTask.FromException<VirtualListPage<string>>(new IOException("Down"))));
        cut.WaitForElement("[data-part=failed]");

        cut.Render(parameters => parameters.Add(list => list.PageProvider, null).Add(list => list.Items, Trails));

        Assert.Empty(cut.FindAll("[data-part=failed]"));
    }

    [Fact]
    public async Task ItemsProvider_ShouldShowTheFailureAndNoEmptyContent_WhenTheFirstLoadFails()
    {
        var fails = true;
        var cut = RenderList(parameters => parameters.Add(list => list.EmptyContent, "No reports yet")
            .Add(list => list.ItemsProvider, (ItemsProviderDelegate<string>)(_ => fails
                ? throw new IOException("Down") : ValueTask.FromResult(new ItemsProviderResult<string>(Trails, 3)))));
        cut.WaitForElement("[data-part=failed]");
        Assert.DoesNotContain("No reports yet", cut.Markup);

        fails = false;
        await cut.Find("[data-part=retry]").ClickAsync(new());

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("[data-part=item]").Count));
    }

    [Fact]
    public async Task RefreshDataAsync_ShouldLeaveTheCountUnknownAgain_WhenThePagesNowSayMoreFollow()
    {
        var more = false;
        var cut = RenderList(parameters => parameters.Add(list => list.PageProvider,
            request => ValueTask.FromResult(new VirtualListPage<string>(
                [.. Trails.Skip(request.StartIndex).Take(request.Count)], more))));
        cut.WaitForAssertion(() => Assert.Equal("3", cut.Find("[data-part=item]").GetAttribute("aria-setsize")));
        more = true;

        await cut.InvokeAsync(cut.Instance.RefreshDataAsync);

        cut.WaitForAssertion(() => Assert.Equal("-1", cut.Find("[data-part=item]").GetAttribute("aria-setsize")));
    }

    [Fact]
    public async Task ScrollToAsync_ShouldReachAPagePastTheItemsLoaded_WhenThePageProviderHasntSaidWhereTheyEnd()
    {
        var cut = RenderList(parameters => parameters.Add(list => list.PageProvider,
            request => ValueTask.FromResult(new VirtualListPage<string>(
                [.. Trails.Skip(request.StartIndex).Take(request.Count)], true))));
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-part=feed]").GetAttribute("data-room")));
        var room = int.Parse(cut.Find("[data-part=feed]").GetAttribute("data-room")!, CultureInfo.InvariantCulture);

        await cut.InvokeAsync(() => cut.Instance.ScrollToAsync(Trails.Length));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            cut.InvokeAsync(() => cut.Instance.ScrollToAsync(room)));
    }

    [Fact]
    public void Render_ShouldThrow_WhenGivenItemsAndAPageProvider()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => RenderList(parameters => parameters
            .Add(list => list.Items, Trails)
            .Add(list => list.PageProvider, _ => ValueTask.FromResult(new VirtualListPage<string>([], false)))));

        Assert.Contains("only one of them", failure.Message);
    }

    [Fact]
    public void Render_ShouldBeANamedFeedOfArticlesWithTheirPlaces_WhenGivenItems()
    {
        var cut = RenderList(parameters => parameters.Add(list => list.Items, Trails)
            .Add(list => list.ItemLabel, trail => $"{trail} loop"));

        var feed = cut.Find("[role=feed]");
        Assert.Equal(("Trail reports", "false"), (feed.GetAttribute("aria-label"), feed.GetAttribute("aria-busy")));
        var items = cut.FindAll("article[data-part=item]");
        Assert.Equal(["Pine", "Cedar", "Eagle"], items.Select(item => item.TextContent.Trim()));
        Assert.Equal(["1", "2", "3"], items.Select(item => item.GetAttribute("aria-posinset")));
        Assert.All(items, item => Assert.Equal("3", item.GetAttribute("aria-setsize")));
        Assert.Equal(["0", "1", "2"], items.Select(item => item.GetAttribute("data-index")));
        Assert.Equal("Cedar loop", items[1].GetAttribute("aria-label"));
    }

    [Fact]
    public void Render_ShouldShowTheItemsAgain_WhenTheListChangesInPlace()
    {
        var trails = new List<string>(Trails);
        var cut = RenderList(parameters => parameters.Add(list => list.Items, trails));

        trails.Add("Ridge");
        cut.Render(parameters => parameters.Add(list => list.Items, trails));

        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll("article[data-part=item]").Count));
        Assert.Equal("4", cut.Find("article[data-part=item]").GetAttribute("aria-setsize"));
    }

    [Fact]
    public async Task Render_ShouldBeBusyWhileItLoadsAndThenShowTheTotal_WhenGivenAProvider()
    {
        var loaded = new TaskCompletionSource<ItemsProviderResult<string>>();
        var cut = RenderList(parameters => parameters.Add(list => list.ItemsProvider,
            (ItemsProviderDelegate<string>)(_ => new ValueTask<ItemsProviderResult<string>>(loaded.Task))));

        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[role=feed]").GetAttribute("aria-busy")));
        await cut.InvokeAsync(() => loaded.SetResult(new(Trails, 120)));

        cut.WaitForAssertion(() => Assert.Equal("false", cut.Find("[role=feed]").GetAttribute("aria-busy")));
        Assert.Equal("120", cut.Find("article[data-part=item]").GetAttribute("aria-setsize"));
        Assert.Equal("120", cut.Find("[role=feed]").GetAttribute("data-count"));
    }

    [Fact]
    public void Render_ShouldShowEveryItemWithoutBeingBusy_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderList(parameters => parameters.Add(list => list.Items, Trails));

        // Nothing is on its way on a static page, where every item is drawn at once.
        Assert.Equal("false", cut.Find("[role=feed]").GetAttribute("aria-busy"));
        Assert.Equal(3, cut.FindAll("article[data-part=item]").Count);
        // And the list draws them once, not a second time to stop being busy.
        Assert.Equal(1, cut.RenderCount);
    }

    [Fact]
    public void Render_ShouldStopBeingBusy_WhenAProviderLoadGivesNoItems()
    {
        var cut = RenderList(parameters => parameters.Add(list => list.ItemsProvider,
            (ItemsProviderDelegate<string>)(_ => ValueTask.FromResult(new ItemsProviderResult<string>([], 120)))));

        // No item will be drawn to end the wait, so the load ends it.
        cut.WaitForAssertion(() => Assert.Equal(("120", "false"),
            (cut.Find("[role=feed]").GetAttribute("data-count"), cut.Find("[role=feed]").GetAttribute("aria-busy"))));
    }

    [Fact]
    public void Render_ShouldShowTheEmptyContent_WhenThereAreNoItems()
    {
        var cut = RenderList(parameters => parameters.Add(list => list.Items, Array.Empty<string>())
            .Add(list => list.EmptyContent, (RenderFragment)(builder => builder.AddContent(0, "No reports yet."))));

        Assert.Equal("No reports yet.", cut.Find("[data-part=empty]").TextContent.Trim());
        Assert.Equal(("group", "Trail reports"), (cut.Find("[data-part=feed]").GetAttribute("role"),
            cut.Find("[data-part=feed]").GetAttribute("aria-label")));
        Assert.Empty(cut.FindAll("article"));
    }

    [Fact]
    public void Render_ShouldGiveTheListItsHeightToScrollIn_WhenGivenAHeight()
    {
        var cut = RenderList(parameters => parameters.Add(list => list.Items, Trails).Add(list => list.Height, "20rem"));

        var feed = cut.Find("[role=feed]");
        Assert.Contains("block-size: 20rem", feed.GetAttribute("style"));
        Assert.Contains("tb-virtual-list--scrolls", feed.ClassList);
    }

    [Fact]
    public async Task ScrollToAsync_ShouldAskTheBrowserToScrollAndFocus_WhenCalled()
    {
        var handle = _module.SetupModule("createVirtualList", _ => true);
        handle.SetupVoid("scrollToIndex", _ => true).SetVoidResult();
        var cut = RenderList(parameters => parameters.Add(list => list.Items, Trails));
        cut.WaitForAssertion(() => Assert.Single(_module.Invocations["createVirtualList"]));

        await cut.InvokeAsync(() => cut.Instance.ScrollToAsync(2, focus: true));

        Assert.Equal([2, true], handle.Invocations["scrollToIndex"].Single().Arguments);
    }

    [Fact]
    public void InitialIndex_ShouldScrollItToTheTopAndThenShowTheList_WhenTheScriptAttaches()
    {
        var handle = _module.SetupModule("createVirtualList", _ => true);
        var scroll = handle.SetupVoid("scrollToIndex", _ => true);

        var cut = RenderList(parameters => parameters.Add(list => list.Items, Trails).Add(list => list.InitialIndex, 2));

        cut.WaitForAssertion(() => Assert.Single(handle.Invocations["scrollToIndex"]));
        Assert.True(cut.Find("[data-part=feed]").HasAttribute("data-positioning"));
        scroll.SetVoidResult();
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-part=feed]").HasAttribute("data-positioning")));
        Assert.Equal([2, false, true], handle.Invocations["scrollToIndex"].Single().Arguments);
    }

    [Fact]
    public async Task ScrollToAsync_ShouldRunEachCallInTurn_WhenCalledWhileTheListOpensAtItsInitialIndex()
    {
        var handle = _module.SetupModule("createVirtualList", _ => true);
        var opening = handle.SetupVoid("scrollToIndex", call => (int)call.Arguments[0]! == 1);
        var first = handle.SetupVoid("scrollToIndex", call => (int)call.Arguments[0]! == 2);
        handle.SetupVoid("scrollToIndex", call => (int)call.Arguments[0]! == 0).SetVoidResult();
        var cut = RenderList(parameters => parameters.Add(list => list.Items, Trails).Add(list => list.InitialIndex, 1));
        cut.WaitForAssertion(() => Assert.Single(opening.Invocations));

        var waiting = cut.InvokeAsync(() => cut.Instance.ScrollToAsync(2));
        opening.SetVoidResult();
        cut.WaitForAssertion(() => Assert.Single(first.Invocations));
        var later = cut.InvokeAsync(() => cut.Instance.ScrollToAsync(0));
        first.SetVoidResult();
        await Task.WhenAll(waiting, later);

        Assert.Equal([1, 2, 0], handle.Invocations["scrollToIndex"].Select(call => (int)call.Arguments[0]!));
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheInitialIndexIsNegative()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderList(parameters => parameters
            .Add(list => list.Items, Trails).Add(list => list.InitialIndex, -1)));
    }

    [Fact]
    public async Task ScrollToAsync_ShouldThrow_WhenThePlaceIsPastTheLastItem()
    {
        var cut = RenderList(parameters => parameters.Add(list => list.Items, Trails));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => cut.InvokeAsync(() => cut.Instance.ScrollToAsync(3)));
    }

    [Fact]
    public void Render_ShouldThrow_WhenItHasNoNameOrNotExactlyOneSourceOfItems()
    {
        Assert.Throws<InvalidOperationException>(() => Render<TbVirtualList<string>>(parameters => parameters
            .Add(list => list.Items, Trails)));
        Assert.Throws<InvalidOperationException>(() => RenderList(_ => { }));
        Assert.Throws<InvalidOperationException>(() => RenderList(parameters => parameters.Add(list => list.Items, Trails)
            .Add(list => list.ItemsProvider, (ItemsProviderDelegate<string>)(_ => default))));
    }

    // A part of an item with text of its own, which the app doesn't know about.
    private sealed class ReplyBox : ComponentBase
    {
        [Parameter]
        public string Trail { get; set; } = "";

        public string Draft { get; set; } = "";
    }
}
