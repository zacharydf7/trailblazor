using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Trailblazor.Testing.Server;

/// <summary>A test clock for the app's server. A Playwright test of an app running in its own process moves it with
/// <c>page.Tb().AdvanceTimeAsync</c> and <c>SetTimeAsync</c> from Trailblazor.Testing.Playwright. Call both methods
/// only in a test build or a test environment; each throws in Production.</summary>
public static class TrailblazorTestClockExtensions
{
    /// <summary>Makes the app's <see cref="TimeProvider"/>, which Trailblazor's timers run on, a test clock. It starts
    /// at the real time and then moves only through the endpoints <see cref="MapTrailblazorTestClock"/> maps. Its
    /// local time zone is the machine's. It replaces the app's whole <see cref="TimeProvider"/>, so whatever else in
    /// the app reads it moves too.</summary>
    /// <exception cref="InvalidOperationException">The app runs in Production, or <paramref name="services"/> doesn't
    /// hold the host's environment, as a <c>WebApplicationBuilder</c>'s services do.</exception>
    public static IServiceCollection AddTrailblazorTestClock(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        var environment = services.LastOrDefault(service => service.ServiceType == typeof(IHostEnvironment))
            ?.ImplementationInstance as IHostEnvironment ?? throw new InvalidOperationException(
                "AddTrailblazorTestClock needs the host's environment, to make sure the app isn't running in "
                + "Production. Call it on the Services of a WebApplicationBuilder or another host builder.");
        ThrowIfProduction(environment, nameof(AddTrailblazorTestClock));

        var clock = new TestClock(DateTimeOffset.UtcNow);
        services.AddSingleton(clock);
        services.RemoveAll<TimeProvider>();
        services.AddSingleton<TimeProvider>(clock);
        return services;
    }

    /// <summary>Maps two POST endpoints under <paramref name="pattern"/> that move the test clock and answer with its
    /// new time, in ISO 8601: <c>advance?by=00:01:00</c> moves it on by a duration, firing each timer that comes due
    /// on the way, and <c>set?to=2026-02-28T23:59:00Z</c> sets the date and time, as changing the system's clock does,
    /// so timers keep the time they have left. Call <see cref="AddTrailblazorTestClock"/> first. A fallback
    /// authorization policy applies to the endpoints as to any other; call <c>AllowAnonymous()</c> on the builder
    /// this returns to let a test in without signing in.</summary>
    /// <exception cref="InvalidOperationException">The app runs in Production, or
    /// <see cref="AddTrailblazorTestClock"/> wasn't called.</exception>
    public static IEndpointConventionBuilder MapTrailblazorTestClock(this IEndpointRouteBuilder endpoints,
        string pattern = "/_trailblazor/test-clock")
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ThrowIfProduction(endpoints.ServiceProvider.GetRequiredService<IHostEnvironment>(),
            nameof(MapTrailblazorTestClock));
        var clock = endpoints.ServiceProvider.GetService<TestClock>() ?? throw new InvalidOperationException(
            "Call builder.Services.AddTrailblazorTestClock() before MapTrailblazorTestClock.");

        var group = endpoints.MapGroup(pattern);
        group.MapPost("advance", (TimeSpan by) => by < TimeSpan.Zero
            ? Results.Text("The clock only moves forward; set the time to go back.", statusCode: 400)
            : Results.Text(Written(clock.Advance(by))));
        group.MapPost("set", (DateTimeOffset to) =>
        {
            clock.SetUtcNow(to);
            return Results.Text(Written(clock.GetUtcNow()));
        });
        return group;
    }

    private static void ThrowIfProduction(IHostEnvironment environment, string method)
    {
        if (environment.IsProduction())
        {
            throw new InvalidOperationException($"{method} lets anyone move the app's clock, so it refuses to run in "
                + "Production. Call it only in a test build or a test environment.");
        }
    }

    private static string Written(DateTimeOffset time) => time.ToString("O", CultureInfo.InvariantCulture);
}
