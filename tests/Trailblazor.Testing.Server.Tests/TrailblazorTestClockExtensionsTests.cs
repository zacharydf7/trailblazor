using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Trailblazor.Testing.Server.Tests;

public class TrailblazorTestClockExtensionsTests
{
    [Fact]
    public void AddTrailblazorTestClock_ShouldThrow_WhenTheAppRunsInProduction()
    {
        var builder = Builder(Environments.Production);

        var error = Assert.Throws<InvalidOperationException>(() => builder.Services.AddTrailblazorTestClock());

        Assert.Contains("Production", error.Message);
    }

    [Fact]
    public void AddTrailblazorTestClock_ShouldThrow_WhenTheServicesHaveNoEnvironment()
    {
        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddTrailblazorTestClock());

        Assert.Contains("environment", error.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AddTrailblazorTestClock_ShouldBeTheAppsTimeProvider_WhenGivenEitherOrderWithAddTrailblazor(
        bool clockFirst)
    {
        var services = Builder(Environments.Development).Services;

        if (clockFirst)
        {
            services.AddTrailblazorTestClock().AddTrailblazor();
        }
        else
        {
            services.AddTrailblazor().AddTrailblazorTestClock();
        }

        using var provider = services.BuildServiceProvider();
        Assert.Same(provider.GetRequiredService<TestClock>(), provider.GetRequiredService<TimeProvider>());
    }

    [Fact]
    public async Task MapTrailblazorTestClock_ShouldThrow_WhenTheAppRunsInProduction()
    {
        await using var app = Builder(Environments.Production).Build();

        var error = Assert.Throws<InvalidOperationException>(() => app.MapTrailblazorTestClock());

        Assert.Contains("Production", error.Message);
    }

    [Fact]
    public async Task MapTrailblazorTestClock_ShouldThrow_WhenTheClockIsNotAdded()
    {
        await using var app = Builder(Environments.Development).Build();

        var error = Assert.Throws<InvalidOperationException>(() => app.MapTrailblazorTestClock());

        Assert.Contains("AddTrailblazorTestClock", error.Message);
    }

    [Fact]
    public async Task MapTrailblazorTestClock_ShouldMoveTheClockAndAnswerWithItsTime_WhenItsEndpointsArePosted()
    {
        var token = TestContext.Current.CancellationToken;
        var builder = Builder("Testing");
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddTrailblazorTestClock();
        await using var app = builder.Build();
        app.MapTrailblazorTestClock("/clock");
        await app.StartAsync(token);
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses
            .Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        var time = app.Services.GetRequiredService<TimeProvider>();
        var set = new DateTimeOffset(2026, 2, 28, 23, 59, 0, TimeSpan.Zero);

        var setAnswer = await client.PostAsync("/clock/set?to=2026-02-28T23:59:00Z", null, token);
        var setText = await setAnswer.Content.ReadAsStringAsync(token);
        var advanced = await client.PostAsync("/clock/advance?by=00:01:00", null, token);
        var advancedText = await advanced.Content.ReadAsStringAsync(token);
        var back = await client.PostAsync("/clock/advance?by=-00:01:00", null, token);

        Assert.Equal((Parse(setText), Parse(advancedText), time.GetUtcNow(), back.StatusCode),
            (set, set.AddMinutes(1), set.AddMinutes(1), HttpStatusCode.BadRequest));
    }

    private static WebApplicationBuilder Builder(string environment) =>
        WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });

    private static DateTimeOffset Parse(string text) =>
        DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
