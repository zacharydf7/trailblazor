using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The test host again, on a port of its own, with its TimeProvider a fake clock the tests move. The shared host keeps
// the real clock, which the other tests' timers need.
public sealed class FakeClockHost : IAsyncLifetime
{
    private WebApplicationFactory<Program>? _factory;

    public FakeTimeProvider Time { get; } = new(DateTimeOffset.UtcNow);

    public Uri BaseAddress { get; private set; } = null!;

    public ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host => host.UseUrls("http://127.0.0.1:0")
            .ConfigureServices(services => services.AddSingleton<TimeProvider>(Time)));
        _factory.UseKestrel();
        _factory.StartServer();
        BaseAddress = _factory.ClientOptions.BaseAddress;
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }
}

public class TimerControlTests(BrowserFixture fixture, FakeClockHost host) : BrowserTest(fixture),
    IClassFixture<FakeClockHost>
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldClose_WhenTheServersClockPassesItsDuration(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenOnTheFakeClockAsync(context);

        await page.Tb().Button("Save").ClickAsync();
        var toast = await page.Tb().Toasts.WaitForAsync("Saved");
        host.Time.Advance(TimeSpan.FromMinutes(1));

        await Expect(toast).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TbCountdown_ShouldAct_WhenTheServersClockReachesZero(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenOnTheFakeClockAsync(context);
        // It starts once its first render reaches the browser, and says so.
        await page.Tb().Announcements.ExpectAnnouncedAsync("Going to sign in in 30 seconds.");

        host.Time.Advance(TimeSpan.FromSeconds(30));

        await Expect(page.Locator(".tb-countdown")).ToHaveAttributeAsync("data-state", "done");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Relative_ShouldShowItsNextWords_WhenTheServersClockMoves(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenOnTheFakeClockAsync(context);
        var posted = page.Locator("time");
        await Expect(posted).ToHaveTextAsync("5 minutes ago");

        host.Time.Advance(TimeSpan.FromMinutes(1));

        await Expect(posted).ToHaveTextAsync("6 minutes ago");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Timers_ShouldFollowThePagesClock_WhenTheyRunInWebAssembly(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await context.NewPageAsync();
        await page.Clock.InstallAsync();
        await page.GotoAsync(new Uri(Fixture.BaseAddress, "/timers?mode=webassembly").ToString());
        await page.Locator("main[data-interactive]").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        var posted = page.Locator("time");
        await Expect(posted).ToHaveTextAsync("5 minutes ago");
        await page.Tb().Button("Save").ClickAsync();
        var toast = await page.Tb().Toasts.WaitForAsync("Saved");

        await page.Clock.RunForAsync((long)TimeSpan.FromMinutes(1).TotalMilliseconds);

        await Expect(toast).ToBeHiddenAsync();
        await Expect(posted).ToHaveTextAsync("6 minutes ago");
    }

    private async Task<IPage> OpenOnTheFakeClockAsync(IBrowserContext context)
    {
        var page = await context.NewPageAsync();
        await page.GotoAsync(new Uri(host.BaseAddress, "/timers").ToString());
        await page.Locator("main[data-interactive]").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        return page;
    }
}
