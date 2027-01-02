using Microsoft.AspNetCore.Components.Web;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbPaginationTests : BunitContext
{
    public TbPaginationTests()
    {
        this.AddTrailblazor();
    }

    [Fact]
    public void Render_ShouldNameEachPageAndMarkTheCurrentOne_WhenCalled()
    {
        var cut = RenderPagination(page: 5, count: 10);

        Assert.Equal("Pagination", cut.Find("nav").GetAttribute("aria-label"));
        var pages = cut.FindAll("[data-part=page]");
        Assert.Equal(["Page 1", "Page 4", "Page 5", "Page 6", "Page 10"],
            pages.Select(page => page.GetAttribute("aria-label")));
        Assert.Equal("page", Assert.Single(cut.FindAll("[data-part=page][aria-current]")).GetAttribute("aria-current"));
        Assert.Equal("Page 5", cut.Find("[aria-current=page]").GetAttribute("aria-label"));
        Assert.All(cut.FindAll("[data-part=ellipsis]"), gap => Assert.Equal("true", gap.GetAttribute("aria-hidden")));
    }

    [Theory]
    [InlineData(null, "1 … 9 10 11 … 20")]
    [InlineData(9, "1 … 9 10 11 … 20")]
    [InlineData(8, "1 … 10 … 20")]
    [InlineData(7, "1 … 10 … 20")]
    [InlineData(6, "")]
    public async Task OnFit_ShouldShowFewerPagesAndThenThePageBox_WhenFewerButtonsFitOnItsRow(int? slots, string pages)
    {
        var cut = RenderPagination(page: 10, count: 20);

        await cut.InvokeAsync(() => cut.Instance.OnFit(slots));

        // With Previous and Next, seven pages need nine buttons, and the current page between the ends needs seven.
        Assert.Equal(pages, string.Join(" ",
            cut.FindAll("[data-part=page], [data-part=ellipsis]").Select(item => item.TextContent.Trim())));
        Assert.Equal(pages.Length == 0, cut.FindAll("[data-part=page-box]").Count == 1);
    }

    [Fact]
    public async Task OnFit_ShouldGiveUpSiblingsBeforeThePagesAtTheEnds_WhenBothWereAskedFor()
    {
        var cut = Render<TbPagination>(parameters => parameters.Add(pagination => pagination.Page, 10)
            .Add(pagination => pagination.PageCount, 20).Add(pagination => pagination.SiblingCount, 2)
            .Add(pagination => pagination.BoundaryCount, 2));

        // Two pages at each end around the current one, with Previous and Next, need nine buttons.
        await cut.InvokeAsync(() => cut.Instance.OnFit(9));
        Assert.Equal(["1", "2", "…", "10", "…", "19", "20"],
            cut.FindAll("[data-part=page], [data-part=ellipsis]").Select(item => item.TextContent.Trim()));

        await cut.InvokeAsync(() => cut.Instance.OnFit(8));
        Assert.Equal(["1", "…", "10", "…", "20"],
            cut.FindAll("[data-part=page], [data-part=ellipsis]").Select(item => item.TextContent.Trim()));
    }

    [Fact]
    public void Click_ShouldGoToThePage_WhenAPageOrStepButtonIsClicked()
    {
        var page = 5;
        var cut = RenderPagination(page, count: 10, onChange: next => page = next);

        cut.Find("[data-part=page][aria-label='Page 6']").Click();
        Assert.Equal(6, page);
        cut.Find("[data-part=next]").Click();

        Assert.Equal(7, page);
        Assert.Equal("page", cut.Find("[data-part=page][aria-label='Page 7']").GetAttribute("aria-current"));
    }

    [Fact]
    public void Click_ShouldCountTheFinishedPageChanges_WhenPagesAreClickedOrTyped()
    {
        var cut = RenderPagination(page: 5, count: 10, compact: true);
        var before = cut.Find("nav").GetAttribute("data-commits");

        cut.Find("[data-part=next]").Click();
        cut.Find("[data-part=page-box] input").TriggerEvent("ontbnumberchange",
            new NumberChangeEventArgs { Value = "9" });

        Assert.Equal(("0", "2"), (before, cut.Find("nav").GetAttribute("data-commits")));
    }

    [Fact]
    public void Render_ShouldTurnOffTheStepsAtEachEndButKeepThemFocusable_WhenOnTheFirstOrLastPage()
    {
        var cut = RenderPagination(page: 1, count: 3, showFirstLast: true);
        bool Off(string part) => cut.Find($"[data-part={part}]").GetAttribute("aria-disabled") == "true"
            && !cut.Find($"[data-part={part}]").HasAttribute("disabled");

        Assert.True(Off("previous"));
        Assert.True(Off("first"));
        Assert.False(Off("next"));
        cut.Render(parameters => parameters.Add(pagination => pagination.Page, 3));

        Assert.True(Off("next"));
        Assert.True(Off("last"));
    }

    [Fact]
    public void Change_ShouldGoToTheTypedPageOrTheNearestEnd_WhenAPageIsTypedInCompactMode()
    {
        var page = 1;
        var cut = RenderPagination(page, count: 140, compact: true, onChange: next => page = next);
        var box = () => cut.Find("[data-part=page-box] input");

        Assert.Equal("Page", box().GetAttribute("aria-label"));
        Assert.Equal("of 140", cut.Find("[data-part=page-count]").TextContent);
        box().TriggerEvent("ontbnumberchange", new NumberChangeEventArgs { Value = "42" });
        Assert.Equal(42, page);
        box().TriggerEvent("ontbnumberchange", new NumberChangeEventArgs { Value = "900" });

        Assert.Equal(140, page);
        Assert.Empty(cut.FindAll("[data-part=page]"));
    }

    [Fact]
    public void Render_ShouldMakeEveryItemALink_WhenGivenPageHref()
    {
        var cut = RenderPagination(page: 2, count: 3, pageHref: page => $"reports?page={page}");

        Assert.Equal("reports?page=3", cut.Find("a[data-part=page][aria-label='Page 3']").GetAttribute("href"));
        Assert.Equal("reports?page=1", cut.Find("a[data-part=previous]").GetAttribute("href"));
    }

    [Fact]
    public void Render_ShouldUseTheGivenWords_WhenGivenLabels()
    {
        var cut = RenderPagination(page: 1, count: 2, labels: new() { Page = "Seite {0}", Next = "Weiter" });

        Assert.Equal("Seite 2", cut.FindAll("[data-part=page]")[1].GetAttribute("aria-label"));
        Assert.Equal("Weiter", cut.Find("[data-part=next]").GetAttribute("aria-label"));
    }

    [Theory]
    [InlineData(-1, 1, 1, "PageCount of -1; it has to be at least 0.")]
    [InlineData(10, -2, 1, "SiblingCount of -2; it has to be at least 0.")]
    [InlineData(10, 1, 0, "BoundaryCount of 0; it has to be at least 1.")]
    public void Render_ShouldThrow_WhenACountIsOutOfRange(int count, int siblings, int boundaries, string message)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbPagination>(parameters => parameters
            .Add(pagination => pagination.PageCount, count).Add(pagination => pagination.SiblingCount, siblings)
            .Add(pagination => pagination.BoundaryCount, boundaries)
            .Add(pagination => pagination.AriaLabel, "Trail pages")));

        Assert.Equal($"TbPagination \"Trail pages\" has a {message}", error.Message);
    }

    [Fact]
    public void Render_ShouldShowOnePage_WhenThereAreNoPages()
    {
        var cut = RenderPagination(page: 1, count: 0);

        Assert.Equal("Page 1", Assert.Single(cut.FindAll("[data-part=page]")).GetAttribute("aria-label"));
        Assert.Equal("1", cut.Find("nav").GetAttribute("data-page-count"));
    }

    [Fact]
    public void Render_ShouldTurnEveryControlOff_WhenDisabled()
    {
        var cut = Render<TbPagination>(parameters => parameters.Add(pagination => pagination.Page, 2)
            .Add(pagination => pagination.PageCount, 3).Add(pagination => pagination.Disabled, true));

        Assert.All(cut.FindAll("button"), button => Assert.True(button.HasAttribute("disabled")));
    }

    [Fact]
    public void Render_ShouldLeaveOutPreviousAndNext_WhenShowPreviousNextIsOff()
    {
        var cut = Render<TbPagination>(parameters => parameters.Add(pagination => pagination.PageCount, 3)
            .Add(pagination => pagination.ShowPreviousNext, false));

        Assert.Empty(cut.FindAll("[data-part=previous], [data-part=next]"));
    }

    [Fact]
    public void Click_ShouldBringTheParentBack_WhenItsPageIsPastAShrunkenCount()
    {
        var page = 15;
        var cut = RenderPagination(page, count: 3, showFirstLast: true, onChange: next => page = next);

        Assert.Equal("3", cut.Find("nav").GetAttribute("data-page"));
        Assert.False(cut.Find("[data-part=last]").HasAttribute("disabled"));
        cut.Find("[data-part=page][aria-label='Page 3']").Click();

        Assert.Equal(3, page);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Render_ShouldMarkItselfReady_WhenTheRendererIsInteractive(bool interactive, bool ready)
    {
        SetRendererInfo(new RendererInfo(interactive ? "Server" : "Static", interactive));

        var cut = RenderPagination(page: 1, count: 3);

        Assert.Equal(ready, cut.Find("nav").HasAttribute("data-ready"));
    }

    [Fact]
    public void Render_ShouldNameTheNavigationByAriaLabel_WhenGivenOne()
    {
        var cut = Render<TbPagination>(parameters => parameters.Add(pagination => pagination.PageCount, 2)
            .Add(pagination => pagination.AriaLabel, "Seiten"));

        Assert.Equal("Seiten", cut.Find("nav").GetAttribute("aria-label"));
    }

    [Theory]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, false, true)]
    public void Click_ShouldLeaveThisTabOnItsPage_WhenALinkIsClickedWithAModifier(bool control, bool meta, bool shift, bool alt)
    {
        var moved = false;
        var cut = RenderPagination(page: 1, count: 5, onChange: _ => moved = true, pageHref: page => $"photos?page={page}");
        var args = new MouseEventArgs { CtrlKey = control, MetaKey = meta, ShiftKey = shift, AltKey = alt };

        cut.Find("[aria-label='Page 2']").Click(args);
        cut.Find("[data-part=next]").Click(args);

        Assert.False(moved);
    }

    [Fact]
    public void Click_ShouldGoToThePage_WhenAButtonIsClickedWithAModifier()
    {
        var page = 1;
        var cut = RenderPagination(page, count: 5, onChange: next => page = next);

        cut.Find("[aria-label='Page 2']").Click(new MouseEventArgs { CtrlKey = true });

        Assert.Equal(2, page);
    }

    [Fact]
    public void Click_ShouldGoToThePage_WhenALinkIsClickedWithoutAModifier()
    {
        var page = 1;
        var cut = RenderPagination(page, count: 5, onChange: next => page = next, pageHref: number => $"photos?page={number}");

        cut.Find("[aria-label='Page 2']").Click();

        Assert.Equal(2, page);
    }

    [Fact]
    public void Change_ShouldStayOnTheSameAddress_WhenTheTypedPageClampsToTheCurrentOne()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        var cut = RenderPagination(page: 140, count: 140, compact: true, pageHref: page => $"photos?page={page}");
        var before = navigation.Uri;

        cut.Find("[data-part=page-box] input").TriggerEvent("ontbnumberchange",
            new NumberChangeEventArgs { Value = "999" });

        Assert.Equal(before, navigation.Uri);
    }

    [Fact]
    public void Render_ShouldDescribeThePageBoxByThePageCount_WhenCompact()
    {
        var cut = RenderPagination(page: 1, count: 140, compact: true);

        var count = cut.Find("[data-part=page-count]");
        Assert.Contains(count.Id!, cut.Find("[data-part=page-box] input").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Change_ShouldNavigateToTheTypedPagesLink_WhenCompactWithPageHref()
    {
        var cut = RenderPagination(page: 1, count: 140, compact: true, pageHref: page => $"photos?page={page}");

        cut.Find("[data-part=page-box] input").TriggerEvent("ontbnumberchange",
            new NumberChangeEventArgs { Value = "42" });

        Assert.EndsWith("photos?page=42", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Theory]
    [InlineData(2, 20, 340, "21–40 of 340", 17)]
    [InlineData(3, 20, 41, "41–41 of 41", 3)]
    [InlineData(9, 20, 41, "41–41 of 41", 3)]
    [InlineData(1, 20, 40, "1–20 of 40", 2)]
    [InlineData(1, 20, 0, "0–0 of 0", 1)]
    [InlineData(1, int.MaxValue, 340, "1–340 of 340", 1)]
    public void Render_ShouldShowThePagesItemsAndWorkOutTheLastPage_WhenGivenATotalCount(int page, int size, int total,
        string range, int pages)
    {
        var cut = RenderTotal(page, size, total);

        Assert.Equal((range, pages), (cut.Tb().Pagination().RangeText,
            int.Parse(cut.Find("nav").GetAttribute("data-page-count")!)));
    }

    [Fact]
    public async Task PageSize_ShouldGoBackToTheFirstPageAndTellTheApp_WhenTheUserPicksAnother()
    {
        var changes = new List<string>();
        var cut = RenderTotal(page: 17, size: 20, total: 340, size => changes.Add($"size {size}"),
            page => changes.Add($"page {page}"));

        await cut.Tb().Select("Items per page").ChooseAsync("50");

        Assert.Equal(["size 50", "page 1"], changes);
        Assert.Equal("1–50 of 340", cut.Tb().Pagination().RangeText);
        Assert.Equal("7", cut.Find("nav").GetAttribute("data-page-count"));
        Assert.Equal(["1–50 of 340"], Polite);
    }

    [Fact]
    public async Task PageSize_ShouldRaiseNoPageChangeAndReadOutTheNewCount_WhenTheAppGoesBackToTheFirstPageItself()
    {
        var cut = Render<ReportList>();

        await cut.Tb().Select("Items per page").ChooseAsync("50");

        Assert.Empty(cut.Instance.Pages);
        Assert.Equal(["Page 1 of 8"], Polite);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Navigation_ShouldLeaveTheUserOnTheirLatestPage_WhenTheyMoveOnBeforeTheAppHasAnswered(bool typed)
    {
        var answer = new TaskCompletionSource();
        var navigation = Services.GetRequiredService<NavigationManager>();
        var cut = Render<TbPagination>(parameters => parameters.Add(pagination => pagination.Page, 5)
            .Add(pagination => pagination.TotalCount, 340).Add(pagination => pagination.PageSize, 20)
            .Add(pagination => pagination.PageSizes, [20, 50]).Add(pagination => pagination.Compact, typed)
            .Add(pagination => pagination.PageHref, page => $"photos?page={page}")
            .Add(pagination => pagination.PageSizeChanged, (int _) => answer.Task)
            .Add(pagination => pagination.PageChanged, (int page) => page == 7 ? answer.Task : Task.CompletedTask));

        var slow = typed ? cut.Find("[data-part=page-box] input").TriggerEventAsync("ontbnumberchange",
            new NumberChangeEventArgs { Value = "7" }) : cut.Tb().Select("Items per page").ChooseAsync("50");
        await cut.Find("[data-part=previous]").ClickAsync(new());
        var latest = navigation.Uri;
        answer.SetResult();
        await slow;

        Assert.Equal(latest, navigation.Uri);
    }

    [Fact]
    public async Task PageSize_ShouldNavigateToTheFirstPagesLink_WhenGivenPageHref()
    {
        var cut = RenderTotal(page: 5, size: 20, total: 340);
        cut.Render(parameters => parameters.Add(pagination => pagination.PageHref, page => $"photos?page={page}"));

        await cut.Tb().Select("Items per page").ChooseAsync("50");

        Assert.EndsWith("photos?page=1", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Theory]
    [InlineData(true, "Changing this opens another page.")]
    [InlineData(false, null)]
    public void Render_ShouldSayThatAChangeOpensAPage_WhenItsPagesAreLinks(bool links, string? words)
    {
        var cut = Render<TbPagination>(parameters => parameters.Add(pagination => pagination.TotalCount, 340)
            .Add(pagination => pagination.PageSize, 20).Add(pagination => pagination.PageSizes, [20, 50])
            .Add(pagination => pagination.Compact, true)
            .Add(pagination => pagination.PageHref, links ? page => $"photos?page={page}" : null));

        Assert.Equal([words, words], new[] { "[data-part=page-box] input", "[role=combobox]" }.Select(control =>
            (cut.Find(control).GetAttribute("aria-describedby") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(id => cut.Find($"#{id}")).LastOrDefault(part => part.HasAttribute("hidden"))?.TextContent));
    }

    [Fact]
    public void PageSizes_ShouldTurnOff_WhenThePaginationIsDisabled()
    {
        var cut = RenderTotal(page: 5, size: 20, total: 340);

        cut.Render(parameters => parameters.Add(pagination => pagination.Disabled, true));

        Assert.Equal("true", cut.Find("[role=combobox]").GetAttribute("aria-disabled"));
    }

    [Theory]
    [InlineData(null, "Page 6 of 10")]
    [InlineData(95, "51–60 of 95")]
    public void Click_ShouldReadOutWhereTheUserIs_WhenThePageChanges(int? total, string said)
    {
        var cut = total is null ? RenderPagination(page: 5, count: 10) : RenderTotal(page: 5, size: 10, total.Value);

        cut.Find("[data-part=next]").Click();

        Assert.Equal([said], Polite);
    }

    [Fact]
    public async Task Click_ShouldReadOutOnlyTheLatestPage_WhenTheUserMovesOnBeforeTheAppHasAnswered()
    {
        var first = new TaskCompletionSource();
        var cut = Render<TbPagination>(parameters => parameters.Add(pagination => pagination.Page, 5)
            .Add(pagination => pagination.PageCount, 10)
            .Add(pagination => pagination.PageChanged, (int page) => page == 6 ? first.Task : Task.CompletedTask));

        var slow = cut.Find("[data-part=next]").ClickAsync(new());
        Assert.Empty(Polite);
        await cut.Find("[data-part=next]").ClickAsync(new());
        first.SetResult();
        await slow;

        Assert.Equal(["Page 7 of 10"], Polite);
    }

    [Theory]
    [InlineData(0, -1, 20, false, "has a TotalCount of -1; it has to be at least 0.")]
    [InlineData(0, 340, 0, false, "has a PageSize of 0; it has to be at least 1.")]
    [InlineData(0, null, 0, true, "has a PageSize of 0; it has to be at least 1.")]
    [InlineData(17, 340, 20, false,
        "works out its page count from its TotalCount of 340, so leave out its PageCount of 17.")]
    public void Render_ShouldThrow_WhenTheTotalOrPageSizeDoesNotFit(int count, int? total, int size, bool sizes,
        string message)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbPagination>(parameters => parameters
            .Add(pagination => pagination.PageCount, count).Add(pagination => pagination.TotalCount, total)
            .Add(pagination => pagination.PageSize, size)
            .Add(pagination => pagination.PageSizes, sizes ? [20, 50] : null).AddUnmatched("id", "trail-pages")));

        Assert.Equal($"TbPagination #trail-pages {message}", error.Message);
    }

    // An app that works out its own page count and goes back to the first page as the size changes.
    private sealed class ReportList : ComponentBase
    {
        private int _page = 5;
        private int _size = 20;

        public List<int> Pages { get; } = [];

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbPagination>(0);
            builder.AddAttribute(1, nameof(TbPagination.Page), _page);
            builder.AddAttribute(2, nameof(TbPagination.PageCount), (400 + _size - 1) / _size);
            builder.AddAttribute(3, nameof(TbPagination.PageSize), _size);
            builder.AddAttribute(4, nameof(TbPagination.PageSizes), new[] { 20, 50 });
            builder.AddAttribute(5, nameof(TbPagination.PageChanged), EventCallback.Factory.Create<int>(this, Pages.Add));
            builder.AddAttribute(6, nameof(TbPagination.PageSizeChanged),
                EventCallback.Factory.Create<int>(this, size => (_page, _size) = (1, size)));
            builder.CloseComponent();
        }
    }

    private IEnumerable<string> Polite => Services.GetRequiredService<FakeAnnouncer>().Polite;

    private IRenderedComponent<TbPagination> RenderTotal(int page, int size, int total, Action<int>? onSize = null,
        Action<int>? onPage = null) =>
        Render<TbPagination>(parameters => parameters.Add(pagination => pagination.Page, page)
            .Add(pagination => pagination.PageSize, size).Add(pagination => pagination.TotalCount, total)
            .Add(pagination => pagination.PageSizes, [20, 50])
            .Add(pagination => pagination.PageSizeChanged, (int next) => onSize?.Invoke(next))
            .Add(pagination => pagination.PageChanged, (int next) => onPage?.Invoke(next)));

    private IRenderedComponent<TbPagination> RenderPagination(int page, int count, bool showFirstLast = false,
        bool compact = false, Action<int>? onChange = null, Func<int, string>? pageHref = null,
        PaginationLabels? labels = null) =>
        Render<TbPagination>(parameters => parameters.Add(pagination => pagination.Page, page)
            .Add(pagination => pagination.PageCount, count).Add(pagination => pagination.ShowFirstLast, showFirstLast)
            .Add(pagination => pagination.Compact, compact).Add(pagination => pagination.PageHref, pageHref)
            .Add(pagination => pagination.Labels, labels ?? new())
            .Add(pagination => pagination.PageChanged, (int next) => onChange?.Invoke(next)));
}
