using System.Globalization;

namespace Trailblazor;

// What the number field, the sliders and the data grid's totals need to know about the number types they hold.
internal static class NumberTypes
{
    public static bool IsNumber(Type type) =>
        !type.IsEnum && Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Decimal;

    // Convert.ToDecimal throws for NaN, the infinities and doubles past decimal's range, so those return false.
    public static bool TryToDecimal(object? value, out decimal number)
    {
        number = 0;
        if (value is null || !IsNumber(value.GetType())
            || !(Math.Abs(Convert.ToDouble(value, CultureInfo.InvariantCulture)) < (double)decimal.MaxValue))
        {
            return false;
        }

        number = ToDecimal(value);
        return true;
    }

    // .NET 11's own conversion turns the double 0.15 into 0.1499999999999999944; this rounds it, as .NET 10's does.
    public static decimal ToDecimal(object value) => value switch
    {
        double number => decimal.Parse(number.ToString("G15", CultureInfo.InvariantCulture), NumberStyles.Float,
            CultureInfo.InvariantCulture),
        float number => decimal.Parse(number.ToString("G7", CultureInfo.InvariantCulture), NumberStyles.Float,
            CultureInfo.InvariantCulture),
        _ => Convert.ToDecimal(value, CultureInfo.InvariantCulture),
    };

    public static bool IsWhole(Type type) => Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.UInt64;

    // The range the type itself can hold; float and double are stepped within decimal's range.
    public static (decimal Min, decimal Max) Limits(Type type) => Type.GetTypeCode(type) switch
    {
        TypeCode.SByte => (sbyte.MinValue, sbyte.MaxValue),
        TypeCode.Byte => (byte.MinValue, byte.MaxValue),
        TypeCode.Int16 => (short.MinValue, short.MaxValue),
        TypeCode.UInt16 => (ushort.MinValue, ushort.MaxValue),
        TypeCode.Int32 => (int.MinValue, int.MaxValue),
        TypeCode.UInt32 => (uint.MinValue, uint.MaxValue),
        TypeCode.Int64 => (long.MinValue, long.MaxValue),
        TypeCode.UInt64 => (ulong.MinValue, ulong.MaxValue),
        _ => (decimal.MinValue, decimal.MaxValue),
    };
}
