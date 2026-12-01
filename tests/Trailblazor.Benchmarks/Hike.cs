namespace Trailblazor.Benchmarks;

public sealed record Hike(int Id, string Trail, string Region, double Miles, DateOnly Date)
{
    private static readonly string[] Words =
        ["Ridge", "Lake", "Cedar", "Falls", "Canyon", "Meadow", "Summit", "River", "Pine", "Granite", "Aspen", "Hollow"];

    private static readonly string[] Regions =
        ["Cascades", "Sierra", "Rockies", "Ozarks", "Smokies", "Adirondacks", "Badlands", "Big Sur", "Catskills",
            "Front Range", "Olympics", "Wasatch"];

    // The same seed in every benchmark process, so each run measures the same rows.
    public static List<Hike> Generate(int count)
    {
        var random = new Random(799);
        var start = new DateOnly(2020, 1, 1);
        return
        [
            .. Enumerable.Range(1, count).Select(id => new Hike(id,
                $"{Words[random.Next(Words.Length)]} {Words[random.Next(Words.Length)].ToLowerInvariant()} "
                    + random.Next(1, 100),
                Regions[random.Next(Regions.Length)], Math.Round(random.NextDouble() * 20, 1),
                start.AddDays(random.Next(2_000)))),
        ];
    }
}
