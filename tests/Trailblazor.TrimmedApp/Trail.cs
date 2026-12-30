using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace Trailblazor.TrimmedApp;

public sealed record Trail(int Id, string Name);

[JsonSerializable(typeof(Trail))]
internal sealed partial class TrailJson : JsonSerializerContext;

public sealed class Hike
{
    // The property grid reads a nested object's properties by reflection, so the trimmer must keep them.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties, typeof(Trailhead))]
    public Hike()
    {
    }

    [TypeConverter(typeof(ExpandableObjectConverter))]
    public Trailhead Start { get; set; } = new();

    public bool? Guided { get; set; }

    public TimeSpan Duration { get; set; } = TimeSpan.FromMinutes(150);

    public DateTimeOffset? Leaves { get; set; }

    public byte Hikers { get; set; } = 4;
}

public sealed class Trailhead
{
    public string Town { get; set; } = "Boulder";
}
