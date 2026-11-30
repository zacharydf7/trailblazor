using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The test host again, on a port of its own, with the test clock from Trailblazor.Testing.Server mapped. The tests
// reach its clock only over HTTP, as a test of an app running in its own process does.
public sealed class TestClockHost : IAsyncLifetime
{
    private WebApplicationFactory<Program>? _factory;

    public Uri BaseAddress { get; private set; } = null!;

    public ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host => host.UseUrls("http://127.0.0.1:0")
            .UseSetting("TestClock", "true"));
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

public class TestClockTests(BrowserFixture fixture, TestClockHost host) : BrowserTest(fixture),
    IClassFixture<TestClockHost>
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AdvanceTimeAsync_ShouldCloseAToast_WhenItPassesTheToastsDuration(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenAsync(context);

        await page.Tb().Button("Save").ClickAsync();
        var toast = await page.Tb().Toasts.WaitForAsync("Saved");
        await page.Tb().AdvanceTimeAsync(TimeSpan.FromMinutes(1));

        await Expect(toast).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AdvanceTimeAsync_ShouldMoveATimestampOn_WhenCalled(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenAsync(context);
        var posted = page.Locator("time");
        await Expect(posted).ToHaveTextAsync("5 minutes ago");
        var before = await page.Tb().AdvanceTimeAsync(TimeSpan.Zero);

        var after = await page.Tb().AdvanceTimeAsync(TimeSpan.FromMinutes(1));

        await Expect(posted).ToHaveTextAsync("6 minutes ago");
        Assert.Equal(before.AddMinutes(1), after);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SetTimeAsync_ShouldReturnTheSetTimeAndThePageCatchUpOnTheNextAdvance_WhenCalled(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenAsync(context);
        var posted = page.Locator("time");
        await Expect(posted).ToHaveTextAsync("5 minutes ago");
        var now = await page.Tb().AdvanceTimeAsync(TimeSpan.Zero);

        var set = await page.Tb().SetTimeAsync(now.AddHours(2));
        await page.Tb().AdvanceTimeAsync(TimeSpan.FromMinutes(1));

        Assert.Equal(now.AddHours(2), set);
        await Expect(posted).ToHaveTextAsync("2 hours ago");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AdvanceTimeAsync_ShouldSayToMapTheClock_WhenTheAppHasNone(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await context.NewPageAsync();
        await page.GotoAsync(new Uri(Fixture.BaseAddress, "/timers").ToString());

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            page.Tb().AdvanceTimeAsync(TimeSpan.FromMinutes(1)));

        Assert.Contains("MapTrailblazorTestClock", error.Message);
    }

    // An app's fallback page answers with 200 and HTML, and a sign-in check redirects; the redirect here keeps the
    // POST and leads to a date, so only refusing to follow it makes it fail.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AdvanceTimeAsync_ShouldThrow_WhenTheAppAnswersWithSomethingOtherThanTheClock(string browser)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var app = builder.Build();
        app.MapGet("/", () => Results.Content("<p>An app</p>", "text/html"));
        app.MapPost("/page/advance", () => Results.Content("<p>An app</p>", "text/html"));
        app.MapPost("/moved/advance", () => Results.Redirect("/elsewhere/advance", preserveMethod: true));
        app.MapPost("/elsewhere/advance", () => Results.Text("2026-02-28T23:59:00.0000000+00:00"));
        await app.StartAsync(TestContext.Current.CancellationToken);
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses
            .Single();
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await context.NewPageAsync();
        await page.GotoAsync(address);

        var html = await Record.ExceptionAsync(() => page.Tb().AdvanceTimeAsync(TimeSpan.FromMinutes(1), "/page"));
        var moved = await Record.ExceptionAsync(() => page.Tb().AdvanceTimeAsync(TimeSpan.FromMinutes(1), "/moved"));

        Assert.Equal((typeof(InvalidOperationException), typeof(InvalidOperationException)),
            (html?.GetType(), moved?.GetType()));
    }

    private async Task<IPage> OpenAsync(IBrowserContext context)
    {
        var page = await context.NewPageAsync();
        await page.GotoAsync(new Uri(host.BaseAddress, "/timers").ToString());
        await page.Locator("main[data-interactive]").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        return page;
    }
}
