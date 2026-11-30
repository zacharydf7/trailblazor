using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Playwright;
using TrailblazorApp.Components;

namespace TrailblazorApp.Tests;

// Runs the app on a free port and keeps one Chromium open for a test class. Install the browser once, after a build:
// pwsh bin/Debug/net10.0/playwright.ps1 install chromium
public sealed class AppFixture : IAsyncLifetime
{
    private readonly WebApplicationFactory<App> _app =
        new WebApplicationFactory<App>().WithWebHostBuilder(host => host.UseUrls("http://127.0.0.1:0"));
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public async ValueTask InitializeAsync()
    {
        _app.UseKestrel();
        _app.StartServer();
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync();
    }

    public async Task<IPage> OpenAsync(string path)
    {
        var page = await _browser!.NewPageAsync();
        await page.GotoAsync(new Uri(_app.ClientOptions.BaseAddress, path).ToString());
        return page;
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.CloseAsync();
        }

        _playwright?.Dispose();
        await _app.DisposeAsync();
    }
}
