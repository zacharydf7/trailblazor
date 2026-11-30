using System.Text.Json.Serialization;

namespace Trailblazor.TrimmedApp;

public sealed record Trail(int Id, string Name);

[JsonSerializable(typeof(Trail))]
internal sealed partial class TrailJson : JsonSerializerContext;
