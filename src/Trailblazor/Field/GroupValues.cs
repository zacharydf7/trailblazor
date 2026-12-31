using System.Globalization;

namespace Trailblazor;

// Razor types a group item by its literal, so Value="2" is an int even in a group of int? or decimal. The group takes a
// value of its type, even when that type is nullable, and any number its type holds exactly.
internal static class GroupValues
{
    public static bool TryFit<T>(object? value, out T fitted)
    {
        switch (ToType(value, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T)))
        {
            case T same:
                fitted = same;
                return true;
            case null when default(T) is null:
                fitted = default!;
                return true;
            default:
                fitted = default!;
                return false;
        }
    }

    // The value as that type, when it's a number the type holds exactly, or else the value as it is.
    public static object? ToType(object? value, Type type)
    {
        if (value is null || type.IsInstanceOfType(value) || !NumberTypes.IsNumber(value.GetType())
            || !NumberTypes.IsNumber(type))
        {
            return value;
        }

        try
        {
            var number = Converted(value, type);
            return number is not null && value.Equals(Converted(number, value.GetType())) ? number : value;
        }
        catch (OverflowException)
        {
            return value;
        }
    }

    private static object? Converted(object value, Type type) =>
        type != typeof(decimal) ? Convert.ChangeType(value, type, CultureInfo.InvariantCulture)
        : NumberTypes.TryToDecimal(value, out var number) ? number : null;

    public static T Fit<T>(object? value) => TryFit<T>(value, out var fitted)
        ? fitted
        : throw new InvalidCastException($"{value} doesn't fit a group of {typeof(T).Name}.");
}
