using System.Diagnostics;

namespace Trailblazor.Analyzers.Tests;

// Runs the dotnet CLI on the repository's projects, which are already built with the tests in the same configuration.
internal static class Dotnet
{
#if DEBUG
    public const string Configuration = "Debug";
#else
    public const string Configuration = "Release";
#endif

    public static string RepositoryRoot { get; } = FindRoot();

    public static Task<string> RunAsync(params string[] arguments) =>
        StartAsync([.. arguments, "--configuration", Configuration, "--disable-build-servers"]);

    // Runs a built app, such as a packed tool, with only its own arguments.
    public static Task<string> ExecAsync(string assembly, params string[] arguments) =>
        StartAsync(["exec", assembly, .. arguments]);

    private static async Task<string> StartAsync(string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet", arguments)
        {
            RedirectStandardOutput = true,
        };
        using var process = Process.Start(start)!;
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        return output;
    }

    private static string FindRoot()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Trailblazor.slnx")))
        {
            root = Path.GetDirectoryName(root)!;
        }

        return root;
    }
}
