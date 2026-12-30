using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace Trailblazor.Tests;

public class QueryGroupTests
{
    public enum Difficulty
    {
        Easy,
        Moderate,
        Hard,
    }

    public sealed record Trail(string Name, string? Region, double LengthKm, int Sites, DateOnly Opened,
        DateTime LastVisit, bool Loop, Difficulty Difficulty, Difficulty? Rated = null)
    {
        [Display(Name = "Trail code")]
        public string Code { get; init; } = "";

        public Guid Id { get; init; }
    }

    public sealed record Permit(decimal Fee);

    public sealed record Address(string? City, int Floor);

    public sealed record Office(Address? Post);

    public sealed record Order(string Name, Office? Shipping);

    public readonly record struct Money(decimal Amount);

    public sealed record Sale(string Name, Money? Discount);

    // A model whose attributes say how its fields read, as a property grid's does.
    public sealed class Hike
    {
        [Browsable(false)]
        public string TenantId { get; set; } = "";

        public string Title { get; set; } = "";

        [Display(AutoGenerateField = false)]
        public string Notes { get; set; } = "";

        [DisplayName("Start time")]
        public DateTimeOffset Starts { get; set; }

        public bool? Paid { get; set; }

        [Display(Name = "Level", Order = 1)]
        public Difficulty Difficulty { get; set; }
    }

    private static readonly Trail[] Trails =
    [
        new("Pine Hollow", "North ridge", 6.4, 12, new(2026, 5, 2), new(2026, 6, 1, 8, 30, 0), true, Difficulty.Easy,
            Difficulty.Easy),
        new("Eagle Ridge", "North ridge", 14.2, 4, new(2026, 6, 14), new(2026, 6, 1, 23, 59, 0), false,
            Difficulty.Hard),
        new("Cedar Flats", null, 3.1, 30, new(2026, 4, 20), new(2026, 6, 2, 0, 0, 0), false, Difficulty.Easy),
        new("Ridge Loop", "", 8.5, 0, new(2026, 8, 23), new(2026, 5, 31, 12, 0, 0), true, Difficulty.Moderate),
    ];

    private static IReadOnlyList<string> Matching(QueryGroup query) =>
        [.. Trails.AsQueryable().Where(query.ToExpression<Trail>()).Select(trail => trail.Name)];

    private static QueryGroup Where(params GridFilter[] conditions) => new() { Conditions = conditions };

    [Fact]
    public void ToExpression_ShouldMatchEveryItem_WhenTheQueryIsEmpty()
    {
        Assert.Equal(4, Matching(new QueryGroup()).Count);
    }

    [Theory]
    [InlineData(FilterOperator.Contains, "RIDGE", "Eagle Ridge,Ridge Loop")]
    [InlineData(FilterOperator.DoesNotContain, "ridge", "Pine Hollow,Cedar Flats")]
    [InlineData(FilterOperator.StartsWith, "ridge", "Ridge Loop")]
    [InlineData(FilterOperator.EndsWith, "FLATS", "Cedar Flats")]
    [InlineData(FilterOperator.EqualTo, "pine hollow", "Pine Hollow")]
    [InlineData(FilterOperator.NotEqualTo, "pine hollow", "Eagle Ridge,Cedar Flats,Ridge Loop")]
    public void ToExpression_ShouldCompareTextIgnoringCase_WhenGivenATextCondition(FilterOperator op, string text,
        string expected)
    {
        Assert.Equal(expected.Split(','), Matching(Where(new GridFilter("Name", op, text))));
    }

    [Fact]
    public void ToExpression_ShouldTreatMissingTextAsNoMatchButAsADifference_WhenAValueIsNull()
    {
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Matching(Where(new GridFilter("Region", FilterOperator.Contains, "north"))));
        Assert.Equal(["Cedar Flats", "Ridge Loop"],
            Matching(Where(new GridFilter("Region", FilterOperator.DoesNotContain, "north"))));
    }

    [Fact]
    public void ToExpression_ShouldMatchNullAndEmptyText_WhenTheConditionIsIsEmpty()
    {
        Assert.Equal(["Cedar Flats", "Ridge Loop"], Matching(Where(new GridFilter("Region", FilterOperator.IsEmpty))));
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Matching(Where(new GridFilter("Region", FilterOperator.IsNotEmpty))));
    }

    [Theory]
    [InlineData("LengthKm", FilterOperator.GreaterThan, 8.5, "Eagle Ridge")]
    [InlineData("LengthKm", FilterOperator.GreaterThanOrEqualTo, 8.5, "Eagle Ridge,Ridge Loop")]
    [InlineData("Sites", FilterOperator.LessThan, 12, "Eagle Ridge,Ridge Loop")]
    [InlineData("Sites", FilterOperator.LessThanOrEqualTo, 12, "Pine Hollow,Eagle Ridge,Ridge Loop")]
    [InlineData("Sites", FilterOperator.EqualTo, 30, "Cedar Flats")]
    [InlineData("Sites", FilterOperator.NotEqualTo, 30, "Pine Hollow,Eagle Ridge,Ridge Loop")]
    public void ToExpression_ShouldCompareNumbersOfAnyType_WhenGivenADecimal(string field, FilterOperator op,
        double value, string expected)
    {
        Assert.Equal(expected.Split(','), Matching(Where(new GridFilter(field, op, (decimal)value))));
    }

    [Fact]
    public void ToExpression_ShouldFindADecimal_WhenGivenItAsADouble()
    {
        var fees = new[] { new Permit(0.15m), new Permit(0.25m) }.AsQueryable();

        var found = fees.Where(Where(new GridFilter("Fee", FilterOperator.EqualTo, 0.15)).ToExpression<Permit>());

        Assert.Equal(0.15m, Assert.Single(found).Fee);
    }

    [Theory]
    [InlineData(FilterOperator.GreaterThanOrEqualTo, 4.5, "Pine Hollow,Cedar Flats")]
    [InlineData(FilterOperator.LessThan, 4.5, "Eagle Ridge,Ridge Loop")]
    [InlineData(FilterOperator.EqualTo, 4.5, "")]
    [InlineData(FilterOperator.LessThan, 3000000000.0, "Pine Hollow,Eagle Ridge,Cedar Flats,Ridge Loop")]
    public void ToExpression_ShouldCompareAWholeNumberWithoutRounding_WhenGivenAFractionOrALargeNumber(FilterOperator op,
        double value, string expected)
    {
        Assert.Equal(expected.Split(',', StringSplitOptions.RemoveEmptyEntries),
            Matching(Where(new GridFilter("Sites", op, (decimal)value))));
    }

    [Fact]
    public void ToExpression_ShouldLeaveOutARowWithoutANumber_WhenADoubleIsNotANumber()
    {
        var trails = new[] { Trails[0] with { LengthKm = double.NaN }, Trails[1] };

        var matching = trails.AsQueryable().Where(Where(new GridFilter("LengthKm", FilterOperator.GreaterThan, 5m))
            .ToExpression<Trail>());

        Assert.Equal(["Eagle Ridge"], matching.Select(trail => trail.Name));
    }

    [Fact]
    public void ToExpression_ShouldMatchAnyOfSeveralTexts_WhenAChoiceHoldsText()
    {
        Assert.Equal(["Cedar Flats", "Ridge Loop"],
            Matching(Where(new GridFilter("Name", FilterOperator.IsAnyOf, new[] { "cedar flats", "RIDGE LOOP" }))));
    }

    [Fact]
    public void ToExpression_ShouldLowerBothSidesInTheSameCulture_WhenTextIsCompared()
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");
        try
        {
            var trails = new[] { Trails[0] with { Name = "İzmir loop" } };

            var query = Where(new GridFilter("Name", FilterOperator.StartsWith, "İZMİR"));

            Assert.Single(trails.AsQueryable().Where(query.ToExpression<Trail>()));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void ToExpression_ShouldCompareDays_WhenGivenADateForADateOnly()
    {
        Assert.Equal(["Pine Hollow", "Cedar Flats"],
            Matching(Where(new GridFilter("Opened", FilterOperator.LessThan, new DateOnly(2026, 6, 1)))));
    }

    [Theory]
    [InlineData(FilterOperator.EqualTo, "Pine Hollow,Eagle Ridge")]
    [InlineData(FilterOperator.NotEqualTo, "Cedar Flats,Ridge Loop")]
    [InlineData(FilterOperator.LessThan, "Ridge Loop")]
    [InlineData(FilterOperator.LessThanOrEqualTo, "Pine Hollow,Eagle Ridge,Ridge Loop")]
    [InlineData(FilterOperator.GreaterThan, "Cedar Flats")]
    [InlineData(FilterOperator.GreaterThanOrEqualTo, "Pine Hollow,Eagle Ridge,Cedar Flats")]
    public void ToExpression_ShouldMatchADateAndTimeAnywhereOnTheDay_WhenGivenADate(FilterOperator op,
        string expected)
    {
        Assert.Equal(expected.Split(','), Matching(Where(new GridFilter("LastVisit", op, new DateOnly(2026, 6, 1)))));
    }

    [Fact]
    public void ToExpression_ShouldCompareChoicesAndYesOrNo_WhenGivenThem()
    {
        Assert.Equal(["Pine Hollow", "Ridge Loop"], Matching(Where(new GridFilter("Loop", FilterOperator.EqualTo, true))));
        Assert.Equal(["Eagle Ridge", "Ridge Loop"], Matching(Where(new GridFilter("Difficulty", FilterOperator.IsAnyOf,
            new[] { Difficulty.Hard, Difficulty.Moderate }))));
        Assert.Equal(["Pine Hollow"], Matching(Where(new GridFilter("Rated", FilterOperator.EqualTo, Difficulty.Easy))));
        Assert.Equal(["Eagle Ridge", "Cedar Flats", "Ridge Loop"], Matching(Where(new GridFilter("Rated", FilterOperator.IsEmpty))));
    }

    [Fact]
    public void ToExpression_ShouldJoinConditionsAndInnerGroups_WhenTheyHaveTheirOwnJoins()
    {
        var query = new QueryGroup
        {
            Join = QueryJoin.Or,
            Conditions = [new("Name", FilterOperator.StartsWith, "pine")],
            Groups =
            [
                new()
                {
                    Conditions = [new("Loop", FilterOperator.EqualTo, false), new("Sites", FilterOperator.LessThan, 10m)],
                },
            ],
        };

        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Matching(query));
    }

    [Theory]
    [InlineData("Sites", 4.0, 12.0, "Pine Hollow,Eagle Ridge")]
    [InlineData("Sites", null, 4.0, "Eagle Ridge,Ridge Loop")]
    [InlineData("LengthKm", 6.4, null, "Pine Hollow,Eagle Ridge,Ridge Loop")]
    [InlineData("Sites", null, null, "Pine Hollow,Eagle Ridge,Cedar Flats,Ridge Loop")]
    public void ToExpression_ShouldMatchARangeWithBothEndsIncluded_WhenTheConditionIsBetween(string field,
        double? from, double? to, string expected)
    {
        var range = new object?[] { (decimal?)from, (decimal?)to };

        Assert.Equal(expected.Split(','), Matching(Where(new GridFilter(field, FilterOperator.Between, range))));
    }

    public sealed record Visit(DateTimeOffset At);

    [Fact]
    public void ToExpression_ShouldReadNumberTextAsANumber_WhenAWholeOrADoublePropertyIsCompared()
    {
        Assert.Equal(["Cedar Flats"], Matching(Where(new GridFilter("Sites", FilterOperator.EqualTo, "30"))));
        Assert.Equal(["Eagle Ridge", "Ridge Loop"],
            Matching(Where(new GridFilter("LengthKm", FilterOperator.GreaterThan, "8.4"))));
    }

    [Fact]
    public void ToExpression_ShouldMatchTheDayInUtc_WhenADayMeetsATimeWithAnOffset()
    {
        Visit[] visits =
        [
            new(new(2026, 6, 1, 23, 30, 0, TimeSpan.FromHours(-2))),
            new(new(2026, 6, 1, 23, 30, 0, TimeSpan.Zero)),
        ];
        var query = Where(new GridFilter("At", FilterOperator.EqualTo, new DateOnly(2026, 6, 1)));

        Assert.Equal([visits[1]], visits.AsQueryable().Where(query.ToExpression<Visit>()));
    }

    [Fact]
    public void ToExpression_ShouldMatchWholeDaysInARange_WhenADateAndTimeIsBetweenTwoDates()
    {
        var range = new object?[] { new DateOnly(2026, 5, 31), new DateOnly(2026, 6, 1) };

        Assert.Equal(["Pine Hollow", "Eagle Ridge", "Ridge Loop"],
            Matching(Where(new GridFilter("LastVisit", FilterOperator.Between, range))));
    }

    [Fact]
    public void ToExpression_ShouldMatchItemsWithNoneOfTheValues_WhenTheConditionIsIsNoneOf()
    {
        Assert.Equal(["Ridge Loop"], Matching(Where(new GridFilter("Difficulty", FilterOperator.IsNoneOf,
            new[] { Difficulty.Easy, Difficulty.Hard }))));
        Assert.Equal(["Eagle Ridge", "Cedar Flats", "Ridge Loop"], Matching(Where(new GridFilter("Rated",
            FilterOperator.IsNoneOf, new[] { Difficulty.Easy }))));
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Matching(Where(new GridFilter("Name", FilterOperator.IsNoneOf,
            new[] { "CEDAR FLATS", "ridge loop" }))));
        Assert.Equal(4, Matching(Where(new GridFilter("Difficulty", FilterOperator.IsNoneOf,
            Array.Empty<Difficulty>()))).Count);
    }

    [Fact]
    public void ToExpression_ShouldMatchTheItemsAGroupLeavesOut_WhenTheGroupHasNot()
    {
        QueryGroup Query(bool not) => new()
        {
            Not = not,
            Conditions = [new("Name", FilterOperator.DoesNotContain, "hollow")],
            Groups =
            [
                new()
                {
                    Not = true, Join = QueryJoin.Or,
                    Conditions =
                        [new("Loop", FilterOperator.EqualTo, true), new("Sites", FilterOperator.GreaterThan, 20m)],
                },
                new() { Not = true },
            ],
        };

        Assert.Equal(["Eagle Ridge"], Matching(Query(not: false)));
        Assert.Equal(["Pine Hollow", "Cedar Flats", "Ridge Loop"], Matching(Query(not: true)));
    }

    [Fact]
    public void ToExpression_ShouldLeaveOutACondition_WhenItIsWaitingForItsValue()
    {
        Assert.Equal(["Eagle Ridge"], Matching(Where(new GridFilter("Name", FilterOperator.Contains), new GridFilter("Name",
            FilterOperator.EqualTo, ""), new GridFilter("Difficulty", FilterOperator.IsAnyOf, Array.Empty<Difficulty>()),
            new GridFilter("Sites", FilterOperator.EqualTo, 4m))));
    }

    [Fact]
    public void ToExpression_ShouldMatchAsBefore_WhenTheQueryIsReadBackFromJson()
    {
        QueryGroup Query(bool not) => new()
        {
            Join = QueryJoin.Or,
            Not = not,
            Conditions =
            [
                new("Difficulty", FilterOperator.IsAnyOf, new[] { Difficulty.Moderate }),
                new("LastVisit", FilterOperator.EqualTo, new DateOnly(2026, 6, 2)),
                new("Sites", FilterOperator.EqualTo, 4m),
            ],
        };

        var json = JsonSerializer.Serialize(Query(not: false));
        var read = JsonSerializer.Deserialize<QueryGroup>(json)!;
        var notRead = JsonSerializer.Deserialize<QueryGroup>(JsonSerializer.Serialize(Query(not: true)))!;
        var ranges = JsonSerializer.Deserialize<QueryGroup>(JsonSerializer.Serialize(Where(
            new GridFilter("LastVisit", FilterOperator.Between, new object?[] { new DateOnly(2026, 6, 1), null }),
            new GridFilter("Difficulty", FilterOperator.IsNoneOf, new[] { Difficulty.Hard }))))!;

        Assert.Contains("\"Join\":\"Or\"", json);
        Assert.Equal(["Eagle Ridge", "Cedar Flats", "Ridge Loop"], Matching(read));
        Assert.Equal(["Pine Hollow"], Matching(notRead));
        Assert.Equal(["Pine Hollow", "Cedar Flats"], Matching(ranges));
    }

    [Fact]
    public void ToExpression_ShouldThrow_WhenAConditionNamesNoPropertyOfTheType()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Where(new GridFilter("Shipping", FilterOperator.IsEmpty))
            .ToExpression<Trail>());

        Assert.Contains("Shipping", error.Message);
    }

    [Theory]
    [InlineData("Name", FilterOperator.Contains, "O'Hara", "(Name ne null and contains(tolower(Name),'o''hara'))")]
    [InlineData("Name", FilterOperator.DoesNotContain, "Ridge", "(Name eq null or not contains(tolower(Name),'ridge'))")]
    [InlineData("Name", FilterOperator.StartsWith, "Pine", "(Name ne null and startswith(tolower(Name),'pine'))")]
    [InlineData("Name", FilterOperator.EndsWith, "Flats", "(Name ne null and endswith(tolower(Name),'flats'))")]
    [InlineData("Name", FilterOperator.EqualTo, "Pine Hollow", "tolower(Name) eq 'pine hollow'")]
    [InlineData("Name", FilterOperator.NotEqualTo, "Pine Hollow", "tolower(Name) ne 'pine hollow'")]
    [InlineData("Region", FilterOperator.IsEmpty, null, "(Region eq null or Region eq '')")]
    [InlineData("Region", FilterOperator.IsNotEmpty, null, "(Region ne null and Region ne '')")]
    [InlineData("Rated", FilterOperator.IsEmpty, null, "Rated eq null")]
    [InlineData("Rated", FilterOperator.IsNotEmpty, null, "Rated ne null")]
    [InlineData("Sites", FilterOperator.IsEmpty, null, "false")]
    [InlineData("Sites", FilterOperator.IsNotEmpty, null, "true")]
    public void ToODataFilter_ShouldWriteEachTextAndEmptyComparison_WhenGivenOne(string field, FilterOperator op,
        string? value, string expected)
    {
        Assert.Equal(expected, Where(new GridFilter(field, op, value)).ToODataFilter<Trail>());
    }

    [Theory]
    [InlineData(FilterOperator.EqualTo, "Sites eq 8.5")]
    [InlineData(FilterOperator.NotEqualTo, "Sites ne 8.5")]
    [InlineData(FilterOperator.LessThan, "Sites lt 8.5")]
    [InlineData(FilterOperator.LessThanOrEqualTo, "Sites le 8.5")]
    [InlineData(FilterOperator.GreaterThan, "Sites gt 8.5")]
    [InlineData(FilterOperator.GreaterThanOrEqualTo, "Sites ge 8.5")]
    public void ToODataFilter_ShouldWriteEachNumberComparison_WhenGivenOne(FilterOperator op, string expected)
    {
        Assert.Equal(expected, Where(new GridFilter("Sites", op, 8.5m)).ToODataFilter<Trail>());
    }

    [Fact]
    public void ToODataFilter_ShouldWriteRangesAndNoneOf_WhenGivenThem()
    {
        var query = Where(new GridFilter("Sites", FilterOperator.Between, new object?[] { 4m, 12m }),
            new GridFilter("LengthKm", FilterOperator.Between, new object?[] { null, 9m }),
            new GridFilter("LastVisit", FilterOperator.Between, new object?[] { new DateOnly(2026, 5, 31), null }),
            new GridFilter("Difficulty", FilterOperator.IsNoneOf, new[] { Difficulty.Hard, Difficulty.Moderate }),
            new GridFilter("Name", FilterOperator.IsNoneOf, new[] { "O'Hara" }));

        Assert.Equal("(Sites ge 4 and Sites le 12) and LengthKm le 9 and date(LastVisit) ge 2026-05-31 and "
            + "(Difficulty ne 'Hard' and Difficulty ne 'Moderate') and tolower(Name) ne 'o''hara'",
            query.ToODataFilter<Trail>());
    }

    [Fact]
    public void ToODataFilter_ShouldWriteDatesChoicesAndYesOrNo_WhenGivenThem()
    {
        var query = Where(new GridFilter("Opened", FilterOperator.LessThan, new DateOnly(2026, 6, 1)),
            new GridFilter("LastVisit", FilterOperator.EqualTo, new DateOnly(2026, 6, 1)),
            new GridFilter("Loop", FilterOperator.EqualTo, true),
            new GridFilter("Difficulty", FilterOperator.IsAnyOf, new[] { Difficulty.Hard, Difficulty.Moderate }),
            new GridFilter("Name", FilterOperator.IsAnyOf, new[] { "Pine Hollow" }));

        Assert.Equal("Opened lt 2026-06-01 and date(LastVisit) eq 2026-06-01 and Loop eq true and "
            + "(Difficulty eq 'Hard' or Difficulty eq 'Moderate') and tolower(Name) eq 'pine hollow'",
            query.ToODataFilter<Trail>());
    }

    [Fact]
    public void ToODataFilter_ShouldWrapInnerGroupsAndLeaveOutWaitingConditions_WhenTheQueryNests()
    {
        var query = new QueryGroup
        {
            Conditions = [new("Name", FilterOperator.StartsWith, "pine"), new("Region", FilterOperator.Contains)],
            Groups =
            [
                new() { Join = QueryJoin.Or, Conditions = [new("Loop", FilterOperator.EqualTo, false),
                    new("Sites", FilterOperator.LessThan, 10m)] },
                new() { Conditions = [new("Sites", FilterOperator.GreaterThan, 2m)] },
                new() { Conditions = [new("Region", FilterOperator.EqualTo, "")] },
            ],
        };

        Assert.Equal("(Name ne null and startswith(tolower(Name),'pine')) and (Loop eq false or Sites lt 10) and "
            + "Sites gt 2",
            query.ToODataFilter<Trail>());
        Assert.Equal("", new QueryGroup().ToODataFilter<Trail>());
    }

    [Fact]
    public void ToODataFilter_ShouldWrapAGroupInNot_WhenTheGroupHasNot()
    {
        var query = new QueryGroup
        {
            Not = true,
            Conditions = [new("Region", FilterOperator.Contains, "ridge")],
            Groups = [new() { Not = true, Conditions = [new("Loop", FilterOperator.EqualTo, true)] }],
        };

        Assert.Equal("not ((Region ne null and contains(tolower(Region),'ridge')) and not (Loop eq true))",
            query.ToODataFilter<Trail>());
    }

    [Fact]
    public void ToODataFilter_ShouldLowerTextTheInvariantWay_WhenTheAppsCultureLowersItOtherwise()
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");
        try
        {
            Assert.Equal("tolower(Name) eq 'istanbul'",
                Where(new GridFilter("Name", FilterOperator.EqualTo, "ISTANBUL")).ToODataFilter<Trail>());
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void ToODataFilter_ShouldWriteAsBefore_WhenTheQueryIsReadBackFromJson()
    {
        var query = Where(new GridFilter("Difficulty", FilterOperator.EqualTo, Difficulty.Hard),
            new GridFilter("Opened", FilterOperator.GreaterThanOrEqualTo, new DateOnly(2026, 6, 1)));

        var read = JsonSerializer.Deserialize<QueryGroup>(JsonSerializer.Serialize(query))!;

        Assert.Equal("Difficulty eq 'Hard' and Opened ge 2026-06-01", read.ToODataFilter<Trail>());
    }

    [Fact]
    public void ToODataFilter_ShouldThrow_WhenAValueHasNoODataForm()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Where(new GridFilter("Id", FilterOperator.EqualTo,
            Guid.Empty)).ToODataFilter<Trail>());

        Assert.Contains("Guid", error.Message);
    }

    [Theory]
    [InlineData("Shipping.Post.City", FilterOperator.EqualTo, "york", "Tents")]
    [InlineData("Shipping.Post.City", FilterOperator.NotEqualTo, "york", "Maps,Ropes,Stoves,Boots")]
    [InlineData("Shipping.Post.City", FilterOperator.DoesNotContain, "yo", "Maps,Ropes,Stoves,Boots")]
    [InlineData("Shipping.Post.City", FilterOperator.IsEmpty, null, "Ropes,Stoves,Boots")]
    [InlineData("Shipping.Post.City", FilterOperator.IsNotEmpty, null, "Tents,Maps")]
    [InlineData("Shipping.Post.Floor", FilterOperator.LessThan, 5, "Tents,Ropes")]
    [InlineData("Shipping.Post.Floor", FilterOperator.IsEmpty, null, "Stoves,Boots")]
    [InlineData("Shipping.Post.Floor", FilterOperator.IsNotEmpty, null, "Tents,Maps,Ropes")]
    public void ToExpression_ShouldFollowAPathAndTakeANullOnItAsAMissingValue_WhenAColumnIsNested(string column,
        FilterOperator op, object? value, string expected)
    {
        Order[] orders =
        [
            new("Tents", new(new("York", 2))), new("Maps", new(new("Leeds", 9))), new("Ropes", new(new(null, 1))),
            new("Stoves", new(null)), new("Boots", null),
        ];

        var matches = orders.AsQueryable().Where(Where(new GridFilter(column, op, value)).ToExpression<Order>());

        Assert.Equal(expected.Split(','), matches.Select(order => order.Name));
    }

    [Theory]
    [InlineData(FilterOperator.LessThan, "Tents")]
    [InlineData(FilterOperator.NotEqualTo, "Tents,Maps")]
    [InlineData(FilterOperator.IsEmpty, "Maps")]
    public void ToExpression_ShouldTakeANullAsAMissingValue_WhenAStructOnThePathIsNullable(FilterOperator op,
        string expected)
    {
        Sale[] sales = [new("Tents", new(5)), new("Maps", null)];
        var query = Where(new GridFilter("Discount.Value.Amount", op, op == FilterOperator.IsEmpty ? null : 8m));

        var matches = sales.AsQueryable().Where(query.ToExpression<Sale>());

        Assert.Equal(expected.Split(','), matches.Select(sale => sale.Name));
        Assert.StartsWith("Discount/Amount ", query.ToODataFilter<Sale>());
    }

    [Fact]
    public void ToExpression_ShouldFindTheItemsWithoutTheStruct_WhenAskedWhetherItHasAValue()
    {
        Sale[] sales = [new("Tents", new(5)), new("Maps", null)];
        var query = Where(new GridFilter("Discount.HasValue", FilterOperator.EqualTo, false));

        Assert.Equal(["Maps"], sales.AsQueryable().Where(query.ToExpression<Sale>()).Select(sale => sale.Name));
    }

    [Fact]
    public void ToExpression_ShouldNameTheWholePath_WhenAPartOfItIsNotThere()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            Where(new GridFilter("Shipping.Town", FilterOperator.IsEmpty)).ToExpression<Order>());

        Assert.Contains("Order has no public property \"Shipping.Town\"", exception.Message);
    }

    [Fact]
    public void ToODataFilter_ShouldWriteAPathWithSlashes_WhenAColumnIsNested()
    {
        var query = Where(new GridFilter("Shipping.Post.City", FilterOperator.EqualTo, "York"),
            new GridFilter("Shipping.Post.Floor", FilterOperator.IsEmpty));

        Assert.Equal("tolower(Shipping/Post/City) eq 'york' and Shipping/Post/Floor eq null",
            query.ToODataFilter<Order>());
    }

    [Fact]
    public void For_ShouldReadTheModelAsAPropertyGridDoes_WhenItsPropertiesHaveAttributes()
    {
        var fields = QueryField.For<Hike>();

        Assert.Equal([("Difficulty", "Level"), ("Title", "Title"), ("Starts", "Start time"), ("Paid", "Paid")],
            fields.Select(field => (field.Key, field.Label)));
        Assert.Equal(QueryFieldKind.Date, fields[2].Kind);
        Assert.Equal([false, true, false, true], fields.Select(field => field.CanBeEmpty));
    }

    [Fact]
    public void For_ShouldListAFieldForEachPropertyAQueryCanCompare_WhenGivenAType()
    {
        var fields = QueryField.For<Trail>();

        Assert.Equal(["Name", "Region", "LengthKm", "Sites", "Opened", "LastVisit", "Loop", "Difficulty", "Rated", "Code"],
            fields.Select(field => field.Key));
        Assert.Equal([QueryFieldKind.Text, QueryFieldKind.Text, QueryFieldKind.Number, QueryFieldKind.Number,
            QueryFieldKind.Date, QueryFieldKind.Date, QueryFieldKind.YesNo, QueryFieldKind.Choice, QueryFieldKind.Choice,
            QueryFieldKind.Text], fields.Select(field => field.Kind));
        Assert.Equal(["Length km", "Last visit", "Trail code"],
            fields.Where(field => field.Key is "LengthKm" or "LastVisit" or "Code").Select(field => field.Label));
        Assert.Equal([(Difficulty.Easy, "Easy"), (Difficulty.Moderate, "Moderate"), (Difficulty.Hard, "Hard")],
            fields.Single(field => field.Key == "Rated").Choices.Select(choice => ((Difficulty)choice.Value, choice.Label)));
    }
}
