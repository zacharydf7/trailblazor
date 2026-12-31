using System.Globalization;

namespace Trailblazor.Tests;

public sealed class TypedTextTests
{
    // Every culture .NET knows here, since each writes its dates and numbers its own way.
    private static readonly CultureInfo[] Cultures = CultureInfo.GetCultures(CultureTypes.SpecificCultures);

    [Theory]
    [InlineData("٢٠٢٦", "2026")]
    [InlineData("۲۰۲۶", "2026")]
    [InlineData("२०२६", "2026")]
    [InlineData("２０２６", "2026")]
    [InlineData("𝟐𝟎𝟐𝟔", "2026")]
    [InlineData("A٣-²½ é", "A3-²½ é")]
    public void AsciiDigits_ShouldChangeOnlyDecimalDigits_WhenGivenOtherScripts(string text, string expected) =>
        Assert.Equal(expected, TypedText.AsciiDigits(text));

    [Fact]
    public void TryReadDate_ShouldReadTheShownDateAndTheSameTypedPlainly_WhenGivenEveryCulture()
    {
        var day = new DateOnly(2026, 11, 23);

        var unread = Cultures.Select(culture => CalendarDates.Gregorian(culture)).SelectMany(culture =>
        {
            var format = culture.DateTimeFormat.ShortDatePattern;
            var shown = day.ToString(format, culture);
            return new[] { shown, WithoutMarks(shown), InArabicDigits(shown) }
                .Where(text => !CalendarDates.TryReadDate(text, format, culture, out var read) || read != day)
                .Select(text => $"{culture.Name}: {text}");
        });

        Assert.Empty(unread);
    }

    [Fact]
    public void TryRead_ShouldReadTheShownTimeAndTheSameTypedPlainly_WhenGivenEveryCulture()
    {
        var time = new TimeOnly(21, 45);

        var unread = Cultures.SelectMany(culture =>
        {
            var shown = time.ToString("t", culture);
            return new[] { shown, WithoutMarks(shown), InArabicDigits(shown) }
                .Where(text => !TimeList.TryRead(text, culture, out var read) || read != time)
                .Select(text => $"{culture.Name}: {text}");
        });

        Assert.Empty(unread);
    }

    [Theory]
    [InlineData("g", null)]
    [InlineData("G", null)]
    [InlineData("g", "yyyy-MM-dd HH:mm")]
    public void TryReadMoment_ShouldReadTheShownMomentAndTheSameTypedPlainly_WhenGivenEveryCulture(string shownAs,
        string? format)
    {
        var moment = new DateTime(2026, 11, 23, 21, 45, 0);
        var (zone, booked) = (TimeZoneInfo.Utc, new DateTimeOffset(moment, TimeSpan.FromHours(-5)));

        var unread = Cultures.SelectMany(culture =>
        {
            var shown = moment.ToString(shownAs, culture);
            return new[] { shown, WithoutMarks(shown), InArabicDigits(shown) }
                .Where(text => !CalendarDates.TryReadMoment(text, format, culture, out DateTime read) || read != moment
                    || !CalendarDates.TryReadMoment($"{text} -05:00", format, culture, zone, out var instant)
                    || !instant.EqualsExact(booked))
                .Select(text => $"{culture.Name}: {text}");
        });

        Assert.Empty(unread);
    }

    [Fact]
    public void TryReadMoment_ShouldReadTheMomentAsAColumnShowsIt_WhenGivenItsLongFormatInEveryCulture()
    {
        var moment = new DateTime(2026, 11, 23, 21, 45, 0);

        var unread = Cultures.Where(culture => !CalendarDates.TryReadMoment(moment.ToString("f", culture), "f", culture,
            out DateTime read) || read != moment).Select(culture => $"{culture.Name}: {moment.ToString("f", culture)}");

        Assert.Empty(unread);
    }

    [Theory]
    [InlineData("lundi 23 novembre 2026 21 h 45")]
    [InlineData("23 nov. 2026 21h45")]
    [InlineData("26-11-23 21 h 45")]
    [InlineData("2026/11/23 21 h 45 min 00 s")]
    public void TryReadMoment_ShouldKeepTheMinutes_WhenCanadianFrenchWritesTheDateAnotherWay(string text)
    {
        var french = CultureInfo.GetCultureInfo("fr-CA");

        Assert.True(CalendarDates.TryReadMoment(text, null, french, out DateTime moment));
        Assert.Equal(new DateTime(2026, 11, 23, 21, 45, 0), moment);
        Assert.True(CalendarDates.TryReadMoment($"{text} -05:00", null, french, TimeZoneInfo.Utc, out var instant));
        Assert.True(instant.EqualsExact(new(moment, TimeSpan.FromHours(-5))));
    }

    [Theory]
    [InlineData("12/31/9999 23:59", -5, false)]
    [InlineData("1/1/0001", 1, false)]
    [InlineData("12/31/9999 23:59", 1, true)]
    [InlineData("12/31/9999 11:59:59 PM +00:00", 1, true)]
    public void TryReadMoment_ShouldRefuseOnlyAMomentOutOfRange_WhenOnTheFirstOrLastDay(string text, int hours,
        bool expected)
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Trail", TimeSpan.FromHours(hours), "Trail", "Trail");

        var read = CalendarDates.TryReadMoment(text, null, CultureInfo.GetCultureInfo("en-US"), zone, out _);

        Assert.Equal(expected, read);
    }

    [Fact]
    public void PlainNumber_ShouldReadTheShownNumberAndTheSameTypedPlainly_WhenGivenEveryCulture()
    {
        const decimal number = -1234.5m;

        // Mongolian in its own script writes a comma for both its signs in .NET, so its numbers can't be told apart.
        var unread = Cultures.Where(culture => culture.Name != "mn-Mong-MN").SelectMany(culture =>
        {
            var shown = number.ToString("N1", culture);
            return new[] { shown, WithoutMarks(shown), InArabicDigits(shown) }
                .Where(text => !decimal.TryParse(TypedText.PlainNumber(text, culture), NumberStyles.Number,
                    TypedText.Plain(culture), out var read) || read != number)
                .Select(text => $"{culture.Name}: {text}");
        });

        Assert.Empty(unread);
    }

    [Theory]
    [InlineData("de-DE", "٣٫٥", "3,5")]
    [InlineData("en-US", "١٬٢٣٤٫٥", "1,234.5")]
    [InlineData("fa-IR", "3.5", "3٫5")]
    [InlineData("ar-EG", "5.25 ج.م.", "5٫25 ج.م.")]
    [InlineData("en-US", "3.5", "3.5")]
    public void PlainNumber_ShouldUseTheCulturesDecimalSign_WhenTheTextHasAnother(string culture, string text,
        string expected) =>
        Assert.Equal(expected, TypedText.PlainNumber(text, CultureInfo.GetCultureInfo(culture)));

    private static string WithoutMarks(string text) =>
        string.Concat(text.Where(character => character is not ('\u200E' or '\u200F' or '\u061C')));

    private static string InArabicDigits(string text) => string.Concat(text.Select(character =>
        char.IsAsciiDigit(character) ? (char)('٠' + (character - '0')) : character));
}
