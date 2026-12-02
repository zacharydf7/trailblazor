using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Playwright;

namespace Trailblazor.PdfViewer.BrowserTests;

/// <summary>Runs the test host as a real server, and shares one browser of each engine across the tests.</summary>
public sealed class TestHostFixture : IAsyncLifetime
{
    private readonly ConcurrentQueue<string> _serverOutput = new();
    private Process? _server;
    private readonly Dictionary<string, Lazy<Task<IBrowser>>> _browsers = [];
    private IPlaywright? _playwright;

    public string BaseUrl { get; private set; } = "";

    /// <summary>Whether the page runs on the server, as it does unless TRAILBLAZOR_RENDER_MODE says otherwise.</summary>
    public static bool OnServer { get; } =
        Environment.GetEnvironmentVariable("TRAILBLAZOR_RENDER_MODE") is not ("webassembly" or "auto");

    /// <summary>
    /// One of the browsers <see cref="AllBrowsers"/> names, launched the first time a test asks for it.
    /// </summary>
    public Task<IBrowser> BrowserAsync(string name) => _browsers[name].Value;

    public async ValueTask InitializeAsync()
    {
        var port = FindFreePort();
        BaseUrl = $"http://127.0.0.1:{port}";
        _server = StartServer(BaseUrl);
        await WaitForServerAsync();

        _playwright = await Playwright.CreateAsync();
        foreach (var name in AllBrowsers.Names)
        {
            _browsers[name] = new Lazy<Task<IBrowser>>(() => _playwright[name].LaunchAsync());
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            foreach (var browser in _browsers.Values.Where(browser => browser.IsValueCreated))
            {
                await (await browser.Value).DisposeAsync();
            }
            _playwright?.Dispose();
        }
        finally
        {
            await StopServerAsync();
        }
    }

    private async Task StopServerAsync()
    {
        if (_server is not null)
        {
            _server.Kill(entireProcessTree: true);
            await _server.WaitForExitAsync();
            _server.Dispose();
            // CI uploads this log when a test fails, since a server error rarely shows up in the test's own failure
            // message.
            await File.WriteAllLinesAsync(Path.Combine(AppContext.BaseDirectory, "test-host.log"), _serverOutput);
        }
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private Process StartServer(string url)
    {
        var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        var repositoryRoot = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..");
        var project = Path.GetFullPath(Path.Combine(repositoryRoot, "tests", "Trailblazor.PdfViewer.TestHost"));
        string[] arguments = ["run", "--no-build", "--no-launch-profile", "-c", configuration];
        var startInfo = new ProcessStartInfo("dotnet", arguments)
        {
            WorkingDirectory = project,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.Environment["ASPNETCORE_URLS"] = url;
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";

        var process = Process.Start(startInfo)!;
        process.OutputDataReceived += (_, line) => _serverOutput.Enqueue(line.Data ?? "");
        process.ErrorDataReceived += (_, line) => _serverOutput.Enqueue(line.Data ?? "");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private async Task WaitForServerAsync()
    {
        using var client = new HttpClient();
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                using var response = await client.GetAsync($"{BaseUrl}/documents/letter.pdf");
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
                // The server isn't listening yet.
            }
            await Task.Delay(200);
        }
        var output = string.Join('\n', _serverOutput);
        throw new TimeoutException($"The test host didn't start at {BaseUrl}. Its output:\n{output}");
    }
}

[CollectionDefinition(Name)]
public sealed class TestHostCollection : ICollectionFixture<TestHostFixture>
{
    public const string Name = "Test host";
}
