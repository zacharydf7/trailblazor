using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.Serialization;

namespace Trailblazor;

internal static class FieldNames
{
    // The name a static-SSR form post binds back to, such as Model.Address.City or Model.Stops[0].Name. Any other
    // expression has none.
    public static string? From(LambdaExpression? expression)
    {
        var name = "";
        var node = expression?.Body;
        while (node is not ConstantExpression)
        {
            string? part;
            (part, node) = node switch
            {
                MemberExpression member => (NameOf(member.Member), member.Expression),
                BinaryExpression { NodeType: ExpressionType.ArrayIndex } item => (Index(item.Right), item.Left),
                MethodCallExpression { Method.Name: "get_Item", Arguments: [var key] } item =>
                    (Index(key), item.Object),
                _ => (null, null),
            };
            if (part is null)
            {
                return null;
            }

            name = name is "" or ['[', ..] || part is "" ? part + name : $"{part}.{name}";
        }

        return name is "" ? null : name;
    }

    // The compiler's own fields, which lead to what a lambda captured, such as <>4__this, aren't in the path.
    private static string NameOf(MemberInfo member) => member.Name.Contains('<') ? ""
        : member.GetCustomAttribute<DataMemberAttribute>()?.Name ?? member.Name;

    private static string? Index(Expression index) =>
        Convert.ToString(ValueOf(index), CultureInfo.InvariantCulture) is { Length: > 0 } key ? $"[{key}]" : null;

    // A constant, or a variable or property the lambda captured. Null for anything else.
    private static object? ValueOf(Expression? expression)
    {
        if (expression is not MemberExpression member)
        {
            return (expression as ConstantExpression)?.Value;
        }

        var owner = ValueOf(member.Expression);
        return owner is null && member.Expression is not null ? null
            : member.Member is FieldInfo field ? field.GetValue(owner) : ((PropertyInfo)member.Member).GetValue(owner);
    }
}
