using Trailblazor.Docs.Examples;

namespace Trailblazor.Tests.Docs;

// The source of each guide and recipe page, which the examples assembly embeds.
internal static class GuidePages
{
    public static IEnumerable<string> Sources()
    {
        var assembly = typeof(Example).Assembly;
        return assembly.GetManifestResourceNames().Where(name => name.StartsWith("Guides/")).Select(name =>
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
            return reader.ReadToEnd();
        });
    }
}
