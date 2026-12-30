using System.Text.Json;
using System.Text.Json.Serialization;

namespace Trailblazor.Tests;

public sealed partial class RecurrenceJsonTests
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private static readonly DateTimeOffset Start = new(2027, 3, 1, 9, 0, 0, TimeSpan.FromHours(-5));

    [Theory]
    [InlineData("FREQ=DAILY;INTERVAL=2;COUNT=5")]
    [InlineData("FREQ=WEEKLY;UNTIL=20270331T130000Z;BYDAY=MO,WE;WKST=SU")]
    [InlineData("FREQ=YEARLY;UNTIL=20300401;BYMONTH=4;BYDAY=1MO,-1FR;BYSETPOS=1")]
    public void Recurrence_ShouldBeItsRuleInJsonAndReadBack_WhenSerialized(string rule)
    {
        var json = JsonSerializer.Serialize(new Walk("Birds", Recurrence.Parse(rule)));

        Assert.Equal($$"""{"Title":"Birds","Rule":"{{rule}}"}""", json);
        Assert.Equal(rule, JsonSerializer.Deserialize<Walk>(json)!.Rule?.ToString());
        Assert.Null(JsonSerializer.Deserialize<Walk>("""{"Title":"Birds","Rule":null}""")!.Rule);
    }

    [Theory]
    [InlineData("\"FREQ=HOURLY\"", "FREQ must be")]
    [InlineData("\"every day\"", "isn't an RRULE part")]
    [InlineData("{\"Frequency\":1}", "RRULE")]
    [InlineData("7", "RRULE")]
    public void Recurrence_ShouldFailWithAMessageThatNamesTheProblem_WhenTheJsonIsNoRule(string json, string named)
    {
        var failure = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Recurrence>(json));

        Assert.Contains(named, failure.Message);
    }

    // By reflection, and with the metadata a trimmed app generates.
    [Theory, InlineData(false), InlineData(true)]
    public void Series_ShouldComeBackAsItWas_WhenItHasExceptionsAndAZone(bool generated)
    {
        var options = generated ? SeriesJson.Default.Options : JsonSerializerOptions.Web;
        var series = new RecurrenceSeries(Recurrence.Parse("FREQ=DAILY;COUNT=5"), Start, TimeSpan.FromMinutes(90), NewYork)
        {
            Exceptions = new()
            {
                Excluded = [Start.AddDays(1)],
                Changed = new Dictionary<DateTimeOffset, DateTimeOffset> { [Start.AddDays(2)] = Start.AddDays(2.5) },
            },
        };

        var json = JsonSerializer.Serialize(series, options);
        var read = JsonSerializer.Deserialize<RecurrenceSeries>(json, options)!;

        Assert.Contains("\"rule\":\"FREQ=DAILY;COUNT=5\"", json);
        Assert.Contains("\"timeZone\":\"America/New_York\"", json);
        Assert.Equal((Start, TimeSpan.FromMinutes(90), NewYork), (read.Start, read.Length, read.TimeZone));
        Assert.Equal([Start, Start.AddDays(2.5), Start.AddDays(3), Start.AddDays(4)],
            read.Occurrences(Start, Start.AddDays(30)).Select(occurrence => occurrence.Start));
    }

    [Fact]
    public void Series_ShouldKeepItsZeroLength_WhenTheOptionsLeaveDefaultsOut()
    {
        var options = new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault };
        var reminder = new RecurrenceSeries(Recurrence.Parse("FREQ=DAILY"), Start, TimeSpan.Zero, NewYork);

        var read = JsonSerializer.Deserialize<RecurrenceSeries>(JsonSerializer.Serialize(reminder, options), options)!;

        Assert.Equal(TimeSpan.Zero, read.Length);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Series_ShouldHaveNoExceptions_WhenTheJsonLeavesThemOut(bool generated)
    {
        var options = generated ? SeriesJson.Default.Options : JsonSerializerOptions.Web;
        const string Bare = """
            {"rule":"FREQ=DAILY;COUNT=2","start":"2027-03-01T09:00:00-05:00","length":"01:00:00","timeZone":"UTC"
            """;

        foreach (var exceptions in new[] { "", ",\"exceptions\":null", ",\"exceptions\":{}" })
        {
            var read = JsonSerializer.Deserialize<RecurrenceSeries>(Bare + exceptions + "}", options)!;

            Assert.Equal(2, read.Occurrences(Start, Start.AddDays(9)).Count);
            Assert.Same(TimeZoneInfo.Utc, read.TimeZone);
        }
    }

    [Theory]
    [InlineData("""{"start":"2027-03-01T09:00:00Z","length":"01:00:00","timeZone":"UTC"}""", "rule")]
    [InlineData("""{"rule":"FREQ=DAILY","start":"2027-03-01T09:00:00Z","length":"01:00:00"}""", "timeZone")]
    [InlineData("""{"rule":null,"start":"2027-03-01T09:00:00Z","length":"01:00:00","timeZone":"UTC"}""", "a Rule")]
    [InlineData("""{"rule":"FREQ=DAILY","start":"2027-03-01T09:00:00Z","length":"01:00:00","timeZone":null}""",
        "a TimeZone")]
    [InlineData("""{"rule":"FREQ=DAILY","start":"2027-03-01T09:00:00Z","length":"01:00:00","timeZone":"Mars/Base"}""",
        "Mars/Base")]
    [InlineData("""{"rule":"FREQ=DAILY","start":"2027-03-01T09:00:00Z","length":"01:00:00","timeZone":5}""", "time zone")]
    public void Series_ShouldFailWithAMessageThatNamesTheProblem_WhenAPartIsMissingOrUnknown(string json, string named)
    {
        var failure = Assert.Throws<JsonException>(
            () => JsonSerializer.Deserialize<RecurrenceSeries>(json, JsonSerializerOptions.Web));

        Assert.Contains(named, failure.Message);
    }

    [Fact]
    public void TimeZone_ShouldBeWrittenAsItsIanaId_WhenItHasAWindowsId()
    {
        var eastern = TimeZoneInfo.CreateCustomTimeZone("Eastern Standard Time", TimeSpan.FromHours(-5), "", "");

        var json = JsonSerializer.Serialize(new RecurrenceSeries(Recurrence.Parse("FREQ=DAILY"), Start, TimeSpan.Zero,
            eastern));

        Assert.Contains("\"TimeZone\":\"America/New_York\"", json);
    }

    private sealed record Walk(string Title, Recurrence? Rule);

    [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
    [JsonSerializable(typeof(RecurrenceSeries))]
    private sealed partial class SeriesJson : JsonSerializerContext;
}
